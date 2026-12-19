using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

public sealed class AppendixService(IAppendixRepository repository, IContractRepository contracts,
    IAppendixEffectivity effectivity, IContractManagementRepository management, IContractFileStorage files, TimeProvider time,
    IDocumentDraftRepository? drafts = null)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static JsonObject Object(object data) => JsonSerializer.SerializeToNode(data, Web)!.AsObject();
    private static void View(Actor actor) { if (!actor.CanViewContracts) throw new BusinessException("FORBIDDEN", 403); }
    private async Task<AppendixDocument> Find(Actor actor, string code, bool locked, CancellationToken ct)
    {
        View(actor);
        return await repository.GetAsync(actor, code, locked, ct) ?? throw new BusinessException("NOT_FOUND", 404);
    }
    public async Task<JsonObject> Get(Actor actor, string code, CancellationToken ct)
    {
        var current = await Find(actor, code, false, ct);
        var live = (current.Parent.Status is "Approved" or "Signing" or "Signed" or "Active") &&
            await effectivity.EffectiveEndAsync(current.Parent.Id, ContractCalendar.Today(time), ct) >= ContractCalendar.Today(time) &&
            !await contracts.HasPendingCancellationAsync(current.Parent.Id, ct);
        var resolved = await Resolve(current, ct);
        if (current.Document.Status == "Approved" && resolved.Document.EndDate < ContractCalendar.Today(time)) live = false;
        var detail = Detail(resolved, actor, live);
        if (detail["serviceChanges"] is JsonArray changes && changes.Count > 0)
        {
            var codes = changes.OfType<JsonObject>().SelectMany(c => new[] { c["serviceCode"]?.ToString(), c["areaCode"]?.ToString() })
                .OfType<string>().Distinct().ToArray();
            var names = await repository.CatalogNamesAsync(codes, ct);
            foreach (var change in changes.OfType<JsonObject>())
            {
                if (change["serviceCode"]?.ToString() is string service && names.TryGetValue("service:" + service, out var serviceName)) change["serviceName"] = serviceName;
                if (change["areaCode"]?.ToString() is string area && names.TryGetValue("area:" + area, out var areaName)) change["areaName"] = areaName;
            }
        }
        return detail;
    }
    public async Task<JsonObject> List(Actor actor, AppendixQuery query, CancellationToken ct)
    {
        View(actor);
        string[] statuses = ["draft", "submitted", "under-review", "revision-requested", "rejected", "approved", "signing", "signed", "active", "expired", "cancelled"];
        if (query.Page is < 1 or > 100000 || query.Size is < 1 or > 100 || query.Keyword?.Length > 200 || !string.IsNullOrEmpty(query.Status) && !statuses.Contains(query.Status) || query.EffectiveFrom > query.EffectiveTo || query.AreaCode?.Length > 80)
            throw new BusinessException("VALIDATION", 422);
        var rows = await repository.ListAsync(actor, query, ct);
        var ends = await effectivity.ResolveAppendixEndsAsync(rows.Select(row =>
            (row.Parent.Id, row.Document.Status, row.Details.EffectiveFrom, row.Details.ApplicableUntil)).ToList(), ct);
        var resolved = rows.Select((row, i) => row with { Document = row.Document with { EndDate = ends[i] } }).ToList();
        return Object(new { total = await repository.CountAsync(actor, query, ct), query.Page, query.Size, items = resolved.Select(a => Summary(a)) });
    }
    public async Task<JsonObject> Options(Actor actor, string parentCode, CancellationToken ct)
    {
        View(actor);
        if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403);
        var parent = await repository.ParentAsync(actor, parentCode, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        RequireParentStatus(parent.Status);
        await effectivity.RequireLiveParentAsync(parent.Id, ct);
        var result = await repository.OptionsAsync(ct);
        result["parent"] = Object(new { parent.Id, parent.Code, parent.Title, parent.CustomerName, parent.ContractType, parent.StartDate, parent.EndDate, parent.Status, parent.Version });
        result["currentEffectiveEndDate"] = JsonValue.Create(await effectivity.EffectiveEndAsync(parent.Id, ContractCalendar.Today(time), ct));
        var related = await repository.ListAsync(actor, new AppendixQuery { ParentCode = parentCode, Size = int.MaxValue }, ct);
        result["relatedAppendices"] = JsonSerializer.SerializeToNode(related.Select(Summary), Web);
        result["serviceReservations"] = JsonSerializer.SerializeToNode(related
            .Where(a => a.Document.Status is not ("Cancelled" or "Rejected" or "Expired"))
            .Select(a => new { a.Document.Code, a.Document.Status, a.Details.EffectiveFrom, a.Details.ApplicableUntil,
                serviceChanges = JsonNode.Parse(a.Details.ServiceChanges) }), Web);
        result["extensionReservations"] = JsonSerializer.SerializeToNode(related.Where(a => a.Details.NewContractEndDate != null && a.Document.Status is not ("Cancelled" or "Rejected")).Select(a => new { a.Document.Code, a.Details.OriginalEndDate, a.Details.NewContractEndDate, a.Document.Status }), Web);
        return result;
    }
    public async Task<JsonObject> Create(Actor actor, string parentCode, CreateAppendix request, string key, CancellationToken ct)
    {
        if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403);
        AppendixValidator.Validate(request.Draft);
        if (request.BaseVersion < 1) throw new BusinessException("VALIDATION", 422);
        return await Write(actor, $"appendices:{parentCode}:create", key, request, async () =>
        {
            var parent = await repository.ParentAsync(actor, parentCode, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            RequireParentStatus(parent.Status);
            ContractRules.RequireVersion(parent.Version, request.BaseVersion);
            await NoCancellation(parent.Id, ct);
            RequireAssignedAreas(request.Draft, []);
            var end = await effectivity.ValidateDraftAsync(parent.Id, null, request.Draft, ct);
            var code = await repository.SaveAsync(actor, parent, null, request.Draft, end, ct);
            if (drafts is not null) await drafts.DeleteAsync(actor.Id, DraftKeys.NewAppendix(parentCode), ct);
            return await Changed(actor, code, null, "APPENDIX_CREATED", null, ct);
        }, ct);
    }
    public async Task<JsonObject> Update(Actor actor, string code, UpdateAppendix request, string key, CancellationToken ct)
    {
        AppendixValidator.Validate(request.Draft);
        return await Write(actor, $"appendices:{code}:update", key, request, async () =>
        {
            var current = await Editable(actor, code, request.Version, ct);
            RequireAssignedAreas(request.Draft, JsonSerializer.Deserialize<AppendixServiceChange[]>(current.Details.ServiceChanges, Web) ?? []);
            var parent = await repository.ParentAsync(actor, current.Parent.Code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var end = await effectivity.ValidateDraftAsync(parent.Id, current.Document.Id, request.Draft, ct);
            await repository.SaveAsync(actor, parent, current, request.Draft, end, ct);
            if (drafts is not null) await drafts.DeleteAsync(actor.Id, DraftKeys.EditAppendix(code), ct);
            return await Changed(actor, code, current, "APPENDIX_UPDATED", null, ct);
        }, ct);
    }
    public async Task<JsonObject> Cancel(Actor actor, string code, CancelAppendix request, string key, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 4000) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { reason = "Nhập lý do hủy, tối đa 4000 ký tự." } });
        return await Write(actor, $"appendices:{code}:cancel", key, request, async () =>
        {
            var current = await Editable(actor, code, request.Version, ct);
            if (current.Document.Status != "Draft") throw new BusinessException("STATUS");
            await effectivity.ValidateRemovalAsync(current.Document.Id, ct);
            await repository.CancelAsync(current.Document.Id, actor, request.Reason, ct);
            return await Changed(actor, code, current, "APPENDIX_CANCELLED", request.Reason.Trim(), ct);
        }, ct);
    }
    private async Task<AppendixDocument> Editable(Actor actor, string code, int version, CancellationToken ct)
    {
        var current = await Find(actor, code, true, ct);
        ContractRules.RequireOwner(actor, current.Document.OwnerId);
        ContractRules.RequireEditable(current.Document.Status);
        ContractRules.RequireVersion(current.Document.Version, version);
        RequireParentStatus(current.Parent.Status);
        await effectivity.RequireLiveParentAsync(current.Parent.Id, ct);
        await NoCancellation(current.Parent.Id, ct);
        return current;
    }
    public async Task<JsonObject> SubmitCheck(Actor actor, string code, CancellationToken ct)
    {
        View(actor);
        var current = await Find(actor, code, false, ct);
        ContractRules.RequireOwner(actor, current.Document.OwnerId);
        ContractRules.RequireEditable(current.Document.Status);
        RequireParentStatus(current.Parent.Status);
        await effectivity.RequireLiveParentAsync(current.Parent.Id, ct);
        await NoCancellation(current.Parent.Id, ct);
        await NoCancellation(current.Document.Id, ct);
        var reviewer = await CheckSubmit(current, ct);
        return new JsonObject { ["salesReviewer"] = reviewer.Name, ["resubmit"] = current.Document.Rounds.Count > 0 };
    }

    public Task<JsonObject> Submit(Actor actor, string code, int baseVersion, string key, CancellationToken ct) =>
        Write(actor, $"appendices:{code}:submit", key, new { baseVersion }, () => SubmitIn(actor, code, baseVersion, false, ct), ct);

    public Task<JsonObject> ResubmitWithdrawn(Actor actor, string code, int baseVersion, string key, CancellationToken ct) =>
        Write(actor, $"appendices:{code}:resubmit-withdrawn", key, new { baseVersion }, () => SubmitIn(actor, code, baseVersion, true, ct), ct);

    private async Task<JsonObject> SubmitIn(Actor actor, string code, int baseVersion, bool afterWithdrawal, CancellationToken ct)
    {
        _ = await management.LockLifecycleAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (!await management.CanCancelAsync(actor, false, ct)) throw new BusinessException("FORBIDDEN", 403);
        var current = await Editable(actor, code, baseVersion, ct);
        await NoCancellation(current.Document.Id, ct);
        var last = current.Document.Rounds.LastOrDefault();
        if (afterWithdrawal && (current.Document.Status != "Draft" || last?.Result != "Withdrawn" || last.EndReason != "RequesterWithdrawal"))
            throw new BusinessException("RESUBMISSION_NOT_AVAILABLE");
        var reviewer = await CheckSubmit(current, ct);
        if (!await contracts.TryMarkSubmittedAsync(current.Document.Id, current.Document.Status, baseVersion, ct)) throw new BusinessException("CONFLICT");
        var no = await contracts.StartRoundAsync(current.Document.Id, actor.Id, reviewer.Id, ct);
        if (afterWithdrawal)
        {
            await contracts.NotifyAsync(reviewer.Id, current.Document.Id, $"Phụ lục {code} được trình lại, lượt {no}.", ct);
            return await Changed(actor, code, current, "APPENDIX_RESUBMITTED", $"Trình lại sau khi rút, lượt {no}", ct);
        }
        await contracts.NotifyAsync(reviewer.Id, current.Document.Id, $"Phụ lục {code} – {current.Document.Title} cần Rà soát kinh doanh.", ct);
        return await Changed(actor, code, current, "APPENDIX_SUBMITTED", last is null ? $"Lượt {no}" : $"Trình lại, lượt {no}", ct);
    }

    private async Task<SalesReviewer> CheckSubmit(AppendixDocument current, CancellationToken ct)
    {
        AppendixDraft draft;
        try { draft = JsonSerializer.Deserialize<AppendixDraft>(current.Document.Content, Web) ?? throw new JsonException(); }
        catch (JsonException) { throw new BusinessException("APPENDIX_DETAILS_UNAVAILABLE"); }
        AppendixValidator.Validate(draft);
        await repository.CheckResubmissionAsync(current.Document.Id, draft, ct);
        await effectivity.ValidateDraftAsync(current.Parent.Id, current.Document.Id, draft, ct);
        if (current.Document.Attachments.Count == 0) throw new BusinessException("MISSING", 409, new { items = new[] { "Tệp phụ lục hoặc tài liệu căn cứ (ít nhất 1 tệp)" } });
        var missing = (await repository.UnpricedAdditionsAsync(current.Document.Id, draft, ct)).Select(s => $"Bảng giá cho dịch vụ {s}")
            .Concat((await contracts.UnconfirmedPriceListsAsync(current.Document.Id, ct)).Select(c => $"Khách hàng đồng ý bảng giá {c}")).ToList();
        if (missing.Count > 0) throw new BusinessException("MISSING", 409, new { items = missing });
        return await contracts.FindSalesReviewerAsync(current.Document.Id, ct) ?? throw new BusinessException("NO_APPROVER");
    }

    /// <summary>The Operations manager assigns the area of an added service; a draft may only keep the ones already assigned.</summary>
    private static void RequireAssignedAreas(AppendixDraft draft, IReadOnlyList<AppendixServiceChange> saved)
    {
        if (draft.ServiceChanges.Any(c => c.Operation == "add" && !string.IsNullOrEmpty(c.AreaCode) &&
                !saved.Any(s => s.Operation == "add" && s.ServiceCode == c.ServiceCode && s.AreaCode == c.AreaCode)))
            throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { serviceChanges = "Khu vực của dịch vụ bổ sung do Trưởng phòng Khai thác gán." } });
    }

    private async Task NoCancellation(Guid id, CancellationToken ct)
    {
        if (await contracts.HasPendingCancellationAsync(id, ct)) throw new BusinessException("CANCELLATION_PENDING");
    }
    private static void RequireParentStatus(string status)
    {
        if (status is not ("Approved" or "Signing" or "Signed" or "Active")) throw new BusinessException("PARENT_STATUS", 409);
    }
    private async Task<AppendixDocument> Resolve(AppendixDocument current, CancellationToken ct)
    {
        var end = await effectivity.ResolveAppendixEndAsync(current.Parent.Id, current.Document.Status,
            current.Details.EffectiveFrom, current.Details.ApplicableUntil, ct);
        return current with { Document = current.Document with { EndDate = end } };
    }
    private async Task<JsonObject> Write(Actor actor, string operation, string key, object payload, Func<Task<JsonObject>> action, CancellationToken ct)
    {
        View(actor);
        var result = await contracts.IdempotentAsync(actor, operation, ContractService.Key(key), payload, action, ct);
        if (result["replayed"]?.GetValue<bool>() == true && result["appendix"]?["code"] is JsonValue code) await Find(actor, code.GetValue<string>(), false, ct);
        return result;
    }
    private async Task<JsonObject> Changed(Actor actor, string code, AppendixDocument? before, string action, string? reason, CancellationToken ct)
    {
        var next = await Find(actor, code, false, ct);
        var detail = Detail(await Resolve(next, ct), actor);
        var audit = detail.DeepClone().AsObject();
        audit["auditActor"] = Object(new { actor.Id, actor.Name, actor.Role, actor.DepartmentId });
        await contracts.AuditAsync(next.Document.Id, action, actor.Id, before?.Document.Status, next.Document.Status, before == null ? null : Detail(before, actor), audit, reason, ct);
        return new JsonObject { ["appendix"] = detail, ["replayed"] = false };
    }
    private static object Summary(AppendixDocument a) => new
    {
        a.Document.Id, a.Document.Code, a.Document.Title, documentType = "appendix", a.Document.CustomerCode, a.Document.CustomerName,
        parentCode = a.Parent.Code, status = ContractRules.ToClientStatus(a.Document.Status), a.Document.OwnerId, a.Document.OwnerName,
        a.Details.EffectiveFrom, a.Details.ApplicableUntil, a.Document.EndDate, adjustmentTypes = JsonNode.Parse(a.Details.AdjustmentTypes), a.Document.Version, a.Document.UpdatedAt
    };
    private static JsonObject Detail(AppendixDocument a, Actor actor, bool parentLive = true) => Object(new
    {
        a.Document.Id, a.Document.Code, a.Document.Title, documentType = "appendix", status = ContractRules.ToClientStatus(a.Document.Status), a.Document.Version,
        a.Document.OwnerId, a.Document.OwnerName, a.Details.CreatedBy, a.CreatorName, a.Document.CreatedAt, a.Document.UpdatedAt,
        parent = a.Parent, a.Document.CustomerCode, a.Document.CustomerName, adjustmentTypes = JsonNode.Parse(a.Details.AdjustmentTypes),
        a.Details.EffectiveFrom, a.Details.ApplicableUntil, resolvedApplicableUntil = a.Document.EndDate, a.Details.OriginalEndDate, a.Details.NewContractEndDate,
        a.Details.Reason, serviceChanges = JsonNode.Parse(a.Details.ServiceChanges), a.Details.TermsBefore, a.Details.TermsAfter, a.Details.OtherName, a.Details.OtherBefore, a.Details.OtherAfter,
        attachments = a.Document.Attachments, approvalProgress = a.Document.Rounds.Count == 0 ? null : a.Document.Rounds.Select(r => new { r.No, r.Result, r.SubmittedAt, r.EndedAt, currentStep = r.Steps.Where(s => s.Status is "Pending" or "Reviewing").Select(s => new { s.Label, s.AssigneeName, s.AssignedAt }).FirstOrDefault() }),
        rounds = new JsonArray(a.Document.Rounds.Select((r, i) => (JsonNode)ContractService.Round(r, i > 0 ? a.Document.Rounds[i - 1].Result : null, actor)).ToArray()),
        revisionRequest = a.Document.Status == "RevisionRequested" && a.Document.LastDecision is { } decision ?
            new { decision.StepLabel, decision.ByName, decision.At, reason = decision.Comment } : null,
        cancellation = a.Document.Cancellation,
        availableActions = new { edit = parentLive && actor.IsSalesStaff && actor.Id == a.Document.OwnerId && a.Document.Status is "Draft" or "RevisionRequested", cancel = parentLive && actor.IsSalesStaff && actor.Id == a.Document.OwnerId && a.Document.Status == "Draft", sendSigning = parentLive && actor.IsSalesStaff && actor.Id == a.Document.OwnerId && a.Document.Status == "Approved",
            submit = parentLive && actor.IsSalesStaff && actor.Id == a.Document.OwnerId && a.Document.Status is "Draft" or "RevisionRequested",
            resubmitWithdrawn = parentLive && actor.IsSalesStaff && actor.Id == a.Document.OwnerId && a.Document.Status == "Draft" && a.Document.Rounds.LastOrDefault() is { Result: "Withdrawn", EndReason: "RequesterWithdrawal" } }
    });

    public async Task<JsonObject> Upload(Actor actor, string code, int version, string key, Stream content, string filename, long length, CancellationToken ct)
    {
        filename = Path.GetFileName(filename.Replace('\\', '/'));
        string[] extensions = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png"];
        if (length is <= 0 or > 20 * 1024 * 1024 || filename.Length is < 1 or > 255 || !extensions.Contains(Path.GetExtension(filename).ToLowerInvariant())) throw new BusinessException("INVALID_FILE", 422);
        key = ContractService.Key(key);
        var file = await files.StageAsync(content, filename, length, ct);
        var keep = false;
        try
        {
            var result = await Write(actor, $"appendices:{code}:upload", key, new { version, filename, length, file.Fingerprint }, async () =>
            {
                var current = await Editable(actor, code, version, ct);
                await management.AddFileAsync(current.Document.Id, actor, file, ct);
                var changed = await Changed(actor, code, current, "APPENDIX_FILE_ADDED", filename, ct);
                keep = true;
                return changed;
            }, ct);
            keep = result["replayed"]?.GetValue<bool>() != true;
            return result;
        }
        finally { if (!keep) files.Discard(file); }
    }
    public Task<JsonObject> RemoveFile(Actor actor, string code, Guid id, int version, string key, CancellationToken ct) =>
        Write(actor, $"appendices:{code}:file:{id}:delete", key, new { version }, async () =>
        {
            var current = await Editable(actor, code, version, ct);
            var file = await management.FileAsync(current.Document.Id, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            await management.RemoveFileAsync(current.Document.Id, id, ct);
            return await Changed(actor, code, current, "APPENDIX_FILE_REMOVED", file.Name, ct);
        }, ct);
    public async Task<(FileMetadata File, Stream Content)> Download(Actor actor, string code, Guid id, CancellationToken ct)
    {
        var current = await Find(actor, code, false, ct);
        var file = await management.FileAsync(current.Document.Id, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return (file, files.Open(file));
    }
}
