using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.ContractExits;

public sealed class ContractExitService(IContractExitRepository repository, IContractExitBasis basis,
    IContractFileStorage files, TimeProvider clock, IContractExitContext? context = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] Stages = ["legal", "operations", "accounting"];
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string? ManagedStage(Actor actor) => actor.ManagedDepartmentId is null ? null : actor.Role switch
    {
        "LegalManager" => "legal", "OperationsManager" => "operations", "AccountingManager" => "accounting", _ => null
    };

    public static string? StaffStage(Actor actor) => actor.Role switch
    {
        "LegalStaff" => "legal", "OperationsStaff" => "operations", "Accountant" => "accounting", _ => null
    };

    /// <summary>The stage the actor may work on once assigned; managers may take their own stage.</summary>
    public static string? WorkStage(Actor actor) => StaffStage(actor) ?? ManagedStage(actor);

    public async Task<object> Options(Actor actor, string parentCode, CancellationToken ct)
    {
        var parent = await repository.Parent(parentCode, false, ct);
        ContractRules.RequireOwner(actor, parent.OwnerId);
        var existing = await repository.Open(parent.Id, ct);
        return new
        {
            parent.Id, parent.Code, parent.Title, parent.CustomerName, parent.Status, parent.Version, parent.StartDate,
            parent.EndDate, parent.SignedOn, parent.NoticeRequiredDays,
            existing = existing is null ? null : new { existing.Code, existing.Kind, existing.Status }
        };
    }

    public async Task<object> Detail(Actor actor, string code, CancellationToken ct)
    {
        var request = await repository.Find(code, false, ct);
        View(actor, request);
        return await Read(actor, request, ct);
    }

    public async Task<IReadOnlyList<object>> List(Actor actor, CancellationToken ct)
    {
        var rows = (await repository.List(actor, ct)).Where(row => CanView(actor, row)).ToList();
        var parents = await repository.ParentNames(rows.Select(row => row.ContractId).Distinct().ToList(), ct);
        return rows.Select(row => (object)new
        {
            row.Code, contractCode = parents[row.ContractId].Code, contractTitle = parents[row.ContractId].Title,
            customerName = parents[row.ContractId].CustomerName, row.Kind, row.Title, row.RequestingParty, row.RequestedOn,
            row.EffectiveOn, row.Status, row.Version, row.OwnerId,
            tasks = row.Tasks.OrderBy(t => Array.IndexOf(Stages, t.Stage)).Select(t => new { t.Stage, t.Status, t.AssigneeId, t.ConfirmedAt })
        }).ToList();
    }

    public Task<object> Create(Actor actor, ContractExitInput input, CancellationToken ct) =>
        repository.Transaction<object>(async () =>
        {
            var parent = await repository.Parent(input.ContractCode, true, ct);
            ContractRules.RequireOwner(actor, parent.OwnerId);
            ContractRules.RequireVersion(parent.Version, input.Version);
            var existing = await repository.Open(parent.Id, ct);
            if (existing is not null)
                throw new BusinessException("CONTRACT_EXIT_EXISTS", 409, new { existing.Code, existing.Kind, existing.Status });
            var id = Guid.NewGuid();
            var request = new ContractExitCase
            {
                Id = id, ContractId = parent.Id, OwnerId = actor.Id,
                Kind = input.Kind
            };
            SetInput(request, input);
            Validate(parent, request);
            var prefix = request.Kind == "cancellation" ? "HN" : "CD";
            request.Code = await repository.NextCode($"{prefix}-{Now.AddHours(7).Year:D4}-", ct);
            repository.Add(request);
            repository.Audit(request, actor, "CONTRACT_EXIT_CREATED");
            await repository.Save(ct);
            return ToView(actor, request, parent, null);
        }, ct);

    public Task<object> Update(Actor actor, string code, ContractExitInput input, CancellationToken ct) =>
        Change(actor, code, input.Version, (request, parent) =>
        {
            ContractRules.RequireOwner(actor, request.OwnerId);
            if (request.Status != "draft" && request.DocumentId is null && !request.Tasks.Any(t => t.Status is "revision-requested" or "negotiating"))
                throw new BusinessException("CONTRACT_EXIT_STATUS");
            if (input.Kind != request.Kind || input.ContractCode != parent.Code) throw new BusinessException("VALIDATION", 422);
            var basisChanged = request.RequestedOn != input.RequestedOn || request.EffectiveOn != input.EffectiveOn ||
                request.RequestingParty != input.RequestingParty || request.Reason != input.Reason?.Trim();
            SetInput(request, input);
            if (request.Status == "draft" || basisChanged) Validate(parent, request);
            if (request.Status != "draft" && basisChanged)
                foreach (var task in request.Tasks.Where(t => t.Status == "confirmed"))
                {
                    Preserve(task);
                    task.Status = "in-progress";
                    task.Note = "Kinh doanh đã đổi ngày hoặc lý do đề nghị, cần xác nhận lại.";
                    task.ConfirmedAt = null;
                    task.SourceVersion = null;
                    if (task.AssigneeId is Guid recipient)
                        repository.Notify(request, recipient, $"Hồ sơ {request.Code} đã thay đổi thông tin đề nghị, cần xác nhận lại.");
                }
            return Task.CompletedTask;
        }, "CONTRACT_EXIT_UPDATED", ct);

    public Task<object> Submit(Actor actor, string code, int version, CancellationToken ct) =>
        Change(actor, code, version, async (request, parent) =>
        {
            ContractRules.RequireOwner(actor, request.OwnerId);
            if (request.Status == "draft")
            {
                Validate(parent, request);
                request.Status = "review";
                request.Tasks.Add(new() { CaseId = request.Id, Stage = "legal" });
                request.Tasks.Add(new() { CaseId = request.Id, Stage = "operations" });
                await repository.NotifyStage(request, "legal", ct);
                await repository.NotifyStage(request, "operations", ct);
                return;
            }
            var revisions = request.Tasks.Where(t => t.Status == "revision-requested").ToArray();
            if (revisions.Length == 0) throw new BusinessException("CONTRACT_EXIT_ALREADY_SENT");
            if (OpenRounds(request).Any(r => r["type"]?.ToString() == "supplement"))
                throw new BusinessException("CONTRACT_EXIT_RESPONSE_REQUIRED");
            foreach (var task in revisions)
            {
                task.Status = "in-progress";
                if (task.AssigneeId is Guid recipient) repository.Notify(request, recipient, $"Hồ sơ {request.Code} đã được bổ sung.");
            }
        }, "CONTRACT_EXIT_SUBMITTED", ct);

    public async Task<ContractExitBasis> Basis(Actor actor, string code, string stage, CancellationToken ct)
    {
        var request = await repository.Find(code, false, ct);
        var task = FindTask(request, stage);
        if (task.AssigneeId != actor.Id || WorkStage(actor) != stage) throw new BusinessException("FORBIDDEN", 403);
        await RequirePrerequisites(request, stage, ct);
        return await basis.GetAsync(request, stage, ct);
    }

    public async Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string code, string stage, CancellationToken ct)
    {
        if (ManagedStage(actor) != stage) throw new BusinessException("FORBIDDEN", 403);
        FindTask(await repository.Find(code, false, ct), stage);
        return await repository.Candidates(actor, stage, ct);
    }

    public Task<object> Act(Actor actor, string code, string stage, ContractExitAction input, CancellationToken ct) =>
        Change(actor, code, input.Version, async (request, parent) =>
        {
            var task = FindTask(request, stage);
            if (input.Action == "assign")
            {
                if (ManagedStage(actor) != stage) throw new BusinessException("FORBIDDEN", 403);
                if (task.Status != "unassigned" || input.AssigneeId is not Guid recipient ||
                    !(await repository.Candidates(actor, stage, ct)).Any(u => u.Id == recipient))
                    throw new BusinessException("CONTRACT_EXIT_INVALID_ASSIGNMENT");
                task.AssigneeId = recipient;
                task.Status = "in-progress";
                repository.Notify(request, recipient, $"Bạn được phân công xử lý hồ sơ {request.Code}.");
                return;
            }
            if (task.AssigneeId != actor.Id || WorkStage(actor) != stage) throw new BusinessException("FORBIDDEN", 403);
            if (task.Status != "in-progress" || input.Action is not ("save" or "confirm" or "supplement" or "negotiate" or "reopen"))
                throw new BusinessException("CONTRACT_EXIT_TASK_STATUS");
            var note = input.Note?.Trim();
            var items = (input.Items ?? []).Select(item => item?.Trim() ?? "").ToArray();
            var isRequest = input.Action is "supplement" or "negotiate";
            if (items.Length > 20 || items.Any(item => item.Length is 0 or > 200) || !isRequest && items.Length > 0)
                throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { items = "Chọn tối đa 20 nội dung hợp lệ." } });
            if (note?.Length > 4000 || input.Action != "save" && string.IsNullOrWhiteSpace(note) && !(isRequest && items.Length > 0))
                throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { note = "Nhập nhận xét hoặc lý do, tối đa 4000 ký tự." } });
            var summary = string.Join("; ", items.Append(note ?? "").Where(text => !string.IsNullOrWhiteSpace(text)));
            if (input.Action == "reopen")
            {
                if (stage != "accounting" || input.TargetStage is not ("legal" or "operations") ||
                    FindTask(request, input.TargetStage) is not { Status: "confirmed" } previous)
                    throw new BusinessException("CONTRACT_EXIT_TASK_STATUS");
                Preserve(previous);
                previous.Status = "in-progress";
                previous.Note = note;
                previous.ConfirmedAt = null;
                previous.SourceVersion = null;
                if (previous.AssigneeId is Guid recipient)
                    repository.Notify(request, recipient, $"Kế toán yêu cầu xác nhận lại hồ sơ {request.Code}. {note}");
                return;
            }
            await RequirePrerequisites(request, stage, ct);
            if (input.Action == "supplement")
            {
                task.Status = "revision-requested";
                task.Note = summary;
                OpenRound(request, actor, stage, "supplement", items, note);
                repository.Notify(request, request.OwnerId, $"{StageName(stage)} yêu cầu bổ sung hồ sơ {request.Code}. {summary}");
                return;
            }
            if (input.Action == "negotiate")
            {
                if (input.Result is JsonElement draft && draft.ValueKind == JsonValueKind.Object) task.Result = draft.GetRawText();
                task.Status = "negotiating";
                task.Note = summary;
                OpenRound(request, actor, stage, "negotiation", items, note);
                repository.Notify(request, request.OwnerId, $"{StageName(stage)} đề nghị đàm phán với khách hàng cho hồ sơ {request.Code}. {summary}");
                return;
            }
            if (input.Result is JsonElement result && (result.ValueKind != JsonValueKind.Object || result.GetRawText().Length > 80000))
                throw new BusinessException("VALIDATION", 422);
            task.Result = input.Result?.GetRawText() ?? task.Result;
            task.Note = note;
            if (input.Action == "save")
            {
                task.Status = "in-progress";
                return;
            }
            var current = await basis.GetAsync(request, stage, ct);
            if (input.SourceVersion != current.Version)
                throw new BusinessException("CONTRACT_EXIT_BASIS_CHANGED");
            if (!current.CanConfirm)
                throw new BusinessException("CONTRACT_EXIT_BASIS_UNAVAILABLE", 409, new { current.Issues });
            ValidateResult(request, parent, task, true);
            if (stage == "operations" && request.Kind == "termination")
                ValidateOperationalScope(request, parent, task, current);
            if (stage == "accounting")
                ValidateSelectedStatements(request, task, current);
            if (stage == "accounting") SaveTotals(request, task, current);
            task.SourceVersion = current.Version;
            task.Status = "confirmed";
            task.ConfirmedAt = Now;
            repository.Notify(request, request.OwnerId, $"{StageName(stage)} đã xác nhận hồ sơ {request.Code}.");
            if (stage != "accounting" && request.Tasks.SingleOrDefault(t =>
                t.Stage is "legal" or "operations" && t.Stage != stage && t.Status == "confirmed") is { } other)
            {
                var otherBasis = await basis.GetAsync(request, other.Stage, ct);
                if (!otherBasis.CanConfirm || otherBasis.Version != other.SourceVersion)
                {
                    Preserve(other);
                    other.Status = "in-progress";
                    other.ConfirmedAt = null;
                    other.SourceVersion = null;
                    other.Note = "Dữ liệu làm căn cứ đã thay đổi, cần xác nhận lại.";
                    if (other.AssigneeId is Guid recipient)
                        repository.Notify(request, recipient, $"Hồ sơ {request.Code} cần xác nhận lại do căn cứ đã thay đổi.");
                }
                else if (request.Tasks.SingleOrDefault(t => t.Stage == "accounting") is { } accounting)
                {
                    if (accounting.AssigneeId is Guid accountant)
                        repository.Notify(request, accountant, $"Hồ sơ {request.Code} đã được xác nhận lại, Kế toán có thể tiếp tục xử lý.");
                }
                else
                {
                    request.Tasks.Add(new() { CaseId = request.Id, Stage = "accounting" });
                    await repository.NotifyStage(request, "accounting", ct);
                }
            }
        }, "CONTRACT_EXIT_TASK_CHANGED", ct);

    /// <summary>Sales records the outcome of a negotiation round; the requesting step resumes its review.</summary>
    public Task<object> RecordNegotiation(Actor actor, string code, Guid roundId, ContractExitNegotiation input, CancellationToken ct) =>
        Change(actor, code, input.Version, (request, _) =>
        {
            ContractRules.RequireOwner(actor, request.OwnerId);
            var rounds = JsonNode.Parse(request.Negotiations)!.AsArray();
            var round = rounds.OfType<JsonObject>().SingleOrDefault(r => r["id"]?.ToString() == roundId.ToString() && r["status"]?.ToString() == "open")
                ?? throw new BusinessException("CONTRACT_EXIT_TASK_STATUS");
            var attachments = input.AttachmentIds ?? [];
            var supplement = round["type"]?.ToString() == "supplement";
            if ((supplement ? input.Outcome != "supplemented" : input.Outcome is not ("agreed" or "not-agreed")) || string.IsNullOrWhiteSpace(input.Agreement) || input.Agreement.Trim().Length > 4000 ||
                input.CustomerPosition?.Length > 4000 || attachments.Any(id => request.Files.All(f => f.Id != id)))
                throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { agreement = "Nhập kết quả đàm phán và chọn tài liệu thuộc hồ sơ." } });
            var task = FindTask(request, round["stage"]!.ToString());
            if (task.Status != (supplement ? "revision-requested" : "negotiating")) throw new BusinessException("CONTRACT_EXIT_TASK_STATUS");
            round["status"] = "closed";
            round["outcome"] = input.Outcome;
            round["agreement"] = input.Agreement.Trim();
            round["customerPosition"] = input.CustomerPosition?.Trim();
            round["attachmentIds"] = JsonSerializer.SerializeToNode(attachments);
            round["recordedBy"] = actor.Id;
            round["recordedAt"] = Now;
            request.Negotiations = rounds.ToJsonString();
            task.Status = "in-progress";
            if (task.AssigneeId is Guid recipient)
                repository.Notify(request, recipient, supplement ? $"Kinh doanh đã bổ sung hồ sơ {request.Code}: {input.Agreement.Trim()}"
                    : $"Kinh doanh đã ghi kết quả đàm phán hồ sơ {request.Code}: " + (input.Outcome == "agreed" ? "đã thống nhất." : "chưa thống nhất."));
            return Task.CompletedTask;
        }, "CONTRACT_EXIT_NEGOTIATION_RECORDED", ct);

    public async Task<object> Upload(Actor actor, string code, int version, Stream stream, string name, long length, CancellationToken ct)
    {
        name = Path.GetFileName(name.Replace('\\', '/'));
        string[] extensions = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png"];
        if (length is <= 0 or > 20 * 1024 * 1024 || name.Length is < 1 or > 255 ||
            !extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase))
            throw new BusinessException("INVALID_FILE", 422);
        var staged = await files.StageAsync(stream, name, length, ct);
        try
        {
            return await Change(actor, code, version, (request, _) =>
            {
                var ownerMayUpload = request.OwnerId == actor.Id && (request.Status == "draft" || request.DocumentId is not null ||
                    request.Tasks.Any(t => t.Status is "revision-requested" or "negotiating"));
                var reviewerMayUpload = request.Tasks.Any(t => t.AssigneeId == actor.Id && t.Stage == WorkStage(actor) && t.Status == "in-progress");
                if (!ownerMayUpload && !reviewerMayUpload) throw new BusinessException("FORBIDDEN", 403);
                request.Files.Add(new() { Id = Guid.NewGuid(), CaseId = request.Id, Name = staged.Name,
                    Size = staged.Size, StorageKey = staged.StorageKey, UploadedBy = actor.Id });
                return Task.CompletedTask;
            }, "CONTRACT_EXIT_FILE_ADDED", ct);
        }
        catch { files.Discard(staged); throw; }
    }

    public Task<object> SubmitApproval(Actor actor, string code, int version, CancellationToken ct) =>
        Change(actor, code, version, async (request, parent) =>
        {
            ContractRules.RequireOwner(actor, request.OwnerId);
            if (request.Status != "ready") throw new BusinessException("CONTRACT_EXIT_NOT_READY");
            if (request.EffectiveOn < ContractCalendar.Today(clock))
                throw new BusinessException("CONTRACT_EXIT_EFFECTIVE_DATE_PASSED", 409);
            Validate(parent, request);
            foreach (var task in request.Tasks)
            {
                var latest = await basis.GetAsync(request, task.Stage, ct);
                if (task.Status != "confirmed" || !latest.CanConfirm || latest.Version != task.SourceVersion)
                    throw new BusinessException("CONTRACT_EXIT_BASIS_CHANGED");
                ValidateResult(request, parent, task, true);
                if (task.Stage == "operations" && request.Kind == "termination")
                    ValidateOperationalScope(request, parent, task, latest);
                if (task.Stage == "accounting") ValidateSelectedStatements(request, task, latest);
            }
            await RequirePrerequisites(request, "accounting", ct);
            var reference = context is null ? null
                : JsonSerializer.SerializeToNode(await context.GetAsync(request, ["legal", "operations", "accounting"], ct), Json);
            await repository.SubmitDocument(request, actor, ContractExitDocumentText.Title(request, parent),
                ContractExitDocumentText.Compose(request, parent, reference), ContractExitDocumentText.Receivable(request), ct);
        }, "CONTRACT_EXIT_SUBMITTED_FOR_APPROVAL", ct);

    public async Task<object> Context(Actor actor, string code, CancellationToken ct)
    {
        var request = await repository.Find(code, false, ct);
        View(actor, request);
        string[] stages = request.OwnerId == actor.Id || actor.Role is "BoardMember" or "BoardChair" ? Stages
            : new[] { StaffStage(actor), ManagedStage(actor) }.OfType<string>().Distinct().ToArray();
        return await context!.GetAsync(request, stages, ct);
    }

    public async Task<(FileMetadata File, Stream Stream)> ContractFile(Actor actor, string code, Guid id, CancellationToken ct)
    {
        var request = await repository.Find(code, false, ct);
        View(actor, request);
        var metadata = await context!.FileAsync(request, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return (metadata, files.Open(metadata));
    }

    public async Task<(FileMetadata File, Stream Stream)> Download(Actor actor, string code, Guid id, CancellationToken ct)
    {
        var request = await repository.Find(code, false, ct);
        View(actor, request);
        var file = request.Files.SingleOrDefault(f => f.Id == id) ?? throw new BusinessException("NOT_FOUND", 404);
        var metadata = new FileMetadata(file.Id, file.Name, file.Size, "application/octet-stream", file.StorageKey);
        return (metadata, files.Open(metadata));
    }

    private Task<object> Change(Actor actor, string code, int version, Func<ContractExitCase, ContractExitParent, Task> action,
        string audit, CancellationToken ct) =>
        repository.Transaction<object>(async () =>
        {
            var request = await repository.Find(code, true, ct);
            View(actor, request);
            ContractRules.RequireVersion(request.Version, version);
            if (await repository.Document(request.DocumentId, ct) is { Status: not "RevisionRequested" })
                throw new BusinessException("CONTRACT_EXIT_IN_APPROVAL");
            var parent = await repository.Parent(request.ContractId, audit is "CONTRACT_EXIT_UPDATED" or "CONTRACT_EXIT_SUBMITTED", ct);
            await action(request, parent);
            var accounting = request.Tasks.SingleOrDefault(t => t.Stage == "accounting" && t.Status == "confirmed");
            if (accounting is not null)
            {
                var valid = request.Tasks.Count(t => t.Stage is "legal" or "operations" && t.Status == "confirmed") == 2;
                foreach (var task in request.Tasks.Where(t => t.Status == "confirmed"))
                {
                    var latest = await basis.GetAsync(request, task.Stage, ct);
                    valid &= latest.CanConfirm && latest.Version == task.SourceVersion;
                }
                if (!valid)
                {
                    Preserve(accounting);
                    accounting.Status = "in-progress";
                    accounting.SourceVersion = null;
                    accounting.ConfirmedAt = null;
                    accounting.Note = "Căn cứ đã thay đổi; cần đối soát và xác nhận lại nghĩa vụ tài chính.";
                    if (accounting.AssigneeId is Guid recipient)
                        repository.Notify(request, recipient, $"Hồ sơ {request.Code} cần Kế toán đối soát lại do căn cứ thay đổi.");
                }
            }
            request.Status = CaseStatus(request);
            request.Version++;
            repository.Audit(request, actor, audit);
            await repository.Save(ct);
            return ToView(actor, request, parent, await repository.Document(request.DocumentId, ct));
        }, ct);

    private async Task RequirePrerequisites(ContractExitCase request, string stage, CancellationToken ct)
    {
        if (stage != "accounting") return;
        foreach (var stageName in new[] { "legal", "operations" })
        {
            var source = request.Tasks.SingleOrDefault(t => t.Stage == stageName);
            if (source?.Status != "confirmed") throw new BusinessException("CONTRACT_EXIT_WAITING_FOR_CONFIRMATION");
            var latest = await basis.GetAsync(request, source.Stage, ct);
            if (!latest.CanConfirm || latest.Version != source.SourceVersion)
                throw new BusinessException("CONTRACT_EXIT_BASIS_CHANGED");
            if (source.Stage == "operations" && source.Result is string noActivity &&
                JsonNode.Parse(noActivity)?["volumeDisposition"]?.ToString() == "none")
                RequireNoVolumeActivity(latest);
            if (source.Stage == "operations" && source.Result is string saved &&
                JsonNode.Parse(saved)?["volumeDisposition"]?.ToString() == "settled")
            {
                var data = JsonSerializer.SerializeToElement(latest.Data, Json);
                var savedResult = JsonNode.Parse(saved)!;
                if (DateOnly.TryParse(savedResult["stopServiceOn"]?.ToString(), out var savedStop))
                    RequireEarlierPeriodsLocked(data, savedStop);
                var fingerprint = savedResult["settledPeriodFingerprint"]?.ToString();
                if (!string.IsNullOrEmpty(fingerprint) && (!data.TryGetProperty("officialPeriods", out var periods) ||
                    !periods.EnumerateArray().Any(period => period.GetProperty("fingerprint").GetString() == fingerprint)))
                    throw new BusinessException("CONTRACT_EXIT_VOLUME_NOT_SETTLED");
            }
        }
    }

    private void Validate(ContractExitParent parent, ContractExitCase request)
    {
        var today = ContractCalendar.Today(clock);
        var eligible = request.Kind switch
        {
            "cancellation" => parent.Status == "signed" && parent.SignedOn.HasValue && today < parent.StartDate,
            "termination" => parent.Status == "active" && parent.StartDate <= today && today < parent.EndDate,
            _ => false
        };
        if (!eligible) throw new BusinessException("CONTRACT_EXIT_INELIGIBLE", 409, new { parent.Status, parent.StartDate, parent.EndDate });
        var valid = request.RequestedOn != default && request.RequestedOn <= today && request.EffectiveOn >= request.RequestedOn &&
            (request.Kind == "cancellation" ? request.EffectiveOn < parent.StartDate && request.RequestedOn >= parent.SignedOn :
                request.EffectiveOn >= parent.StartDate && request.EffectiveOn < parent.EndDate);
        if (!valid) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { effectiveOn = "Ngày dự kiến không phù hợp với thời hạn hợp đồng." } });
    }

    private static void SetInput(ContractExitCase request, ContractExitInput input)
    {
        if (input.Kind is not ("cancellation" or "termination") ||
            input.RequestingParty is not ("company" or "customer" or "both") ||
            string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 500 ||
            string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 4000)
            throw new BusinessException("VALIDATION", 422);
        request.Title = input.Title.Trim();
        request.RequestingParty = input.RequestingParty;
        request.RequestedOn = input.RequestedOn;
        request.EffectiveOn = input.EffectiveOn;
        request.Reason = input.Reason.Trim();
    }

    private void ValidateResult(ContractExitCase request, ContractExitParent parent, ContractExitTask task, bool official)
    {
        var result = task.Result is null ? null : JsonNode.Parse(task.Result)?.AsObject();
        if (task.Stage == "operations" && official) ValidatePreparationReview(request, result);
        if (task.Stage == "legal")
        {
            var items = ContractExitDocumentText.LegalItems(result).ToArray();
            if (items.Length is 0 or > 50) throw new BusinessException("CONTRACT_EXIT_LEGAL_RESULT_REQUIRED", 422);
            foreach (var item in items)
            {
                var obligations = item["obligation"] is JsonArray codes
                    ? codes.Select(code => code?.ToString()).Where(code => !string.IsNullOrWhiteSpace(code)).ToArray()
                    : HasText(item["obligation"]) ? [item["obligation"]!.ToString()] : [];
                if (obligations.Length == 0 ||
                    new[] { "clause", "responsibleParty", "calculationBasis" }.Any(key => !HasText(item[key])) ||
                    obligations.Contains("exemption") && !HasText(item["exemption"]))
                    throw new BusinessException("CONTRACT_EXIT_LEGAL_RESULT_REQUIRED", 422);
                if (HasText(item["exemptionAttachmentId"]) && (!Guid.TryParse(item["exemptionAttachmentId"]?.ToString(), out var proofId) ||
                    request.Files.All(f => f.Id != proofId)))
                    throw new BusinessException("CONTRACT_EXIT_EXEMPTION_EVIDENCE_REQUIRED", 422);
                if (item["preparationItemIds"] is JsonArray references)
                {
                    var available = PreparationItems(request).Select(row => row["id"]!.ToString()).ToHashSet();
                    var ids = references.Select(reference => reference?.ToString() ?? "").ToArray();
                    if (ids.Distinct().Count() != ids.Length || ids.Any(id => !available.Contains(id)))
                        throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
                    foreach (var special in obligations.Where(code => code is "minimum-commitment" or "preparation-cost"))
                    {
                        var category = special == "minimum-commitment" ? "committed-volume" : "preparation-cost";
                        var matching = PreparationItems(request).Where(row => row["category"]?.ToString() == category)
                            .Select(row => row["id"]!.ToString()).ToHashSet();
                        if (ids.Length == 0 || ids.Any(id => !matching.Contains(id)))
                            throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
                    }
                }
                else if (obligations.Any(code => code is "minimum-commitment" or "preparation-cost"))
                    throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
            }
            return;
        }
        if (task.Stage == "operations" && request.Kind == "cancellation")
        {
            // Keep hidden draft rows so the operator can restore them, but the
            // explicit no-cost declaration is the active result.
            if (Flag(result?["noCosts"])) return;
            var costs = result?["costs"] as JsonArray;
            if (costs is null || costs.Count == 0)
            {
                throw new BusinessException("CONTRACT_EXIT_COSTS_REQUIRED", 422);
            }
            foreach (var item in costs)
            {
                if (item is not JsonObject row || !HasText(row["description"]) || !Amount(row["amount"], out _) ||
                    !DateOnly.TryParse(row["date"]?.ToString(), out var date) || date < parent.SignedOn || date > request.EffectiveOn ||
                    official && date > ContractCalendar.Today(clock) ||
                    official && (!Guid.TryParse(row["attachmentId"]?.ToString(), out var attachmentId) || request.Files.All(f => f.Id != attachmentId)))
                    throw new BusinessException("CONTRACT_EXIT_INVALID_COST", 422);
            }
        }
        if (task.Stage == "accounting")
        {
            var noCharges = Flag(result?["noCharges"]);
            if (noCharges && !HasText(result?["noChargesBasis"]))
                throw new BusinessException("CONTRACT_EXIT_NO_CHARGES_BASIS_REQUIRED", 422);
            var charges = noCharges ? new JsonArray() : result?["charges"] as JsonArray;
            if (!noCharges && (charges is null || charges.Count == 0)) throw new BusinessException("CONTRACT_EXIT_CHARGES_REQUIRED", 422);
            if (request.Kind == "termination" && (!Amount(result?["outstandingDebt"], out var debtAmount) ||
                debtAmount > 0 && result?["debtSide"]?.ToString() is not ("receivable" or "payable") ||
                (debtAmount > 0 || HasText(result?["debtAttachmentId"])) &&
                (!Guid.TryParse(result?["debtAttachmentId"]?.ToString(), out var debtAttachmentId) ||
                request.Files.All(f => f.Id != debtAttachmentId))))
                throw new BusinessException("CONTRACT_EXIT_DEBT_EVIDENCE_REQUIRED", 422);
            var keys = new HashSet<(string Kind, string Side, string Basis)>();
            var chargedPreparations = new HashSet<string>();
            foreach (var item in charges!)
            {
                if (item is not JsonObject row || !Amount(row["amount"], out var amount) ||
                    row["kind"]?.ToString() is not ("penalty" or "compensation" or "deposit" or "refund" or "other" or "minimum-commitment" or "preparation-cost") &&
                        row["kind"]?.ToString() != (request.Kind == "cancellation" ? "cancellation-fee" : "termination-fee") ||
                    row["side"]?.ToString() is not ("receivable" or "payable") ||
                    row["kind"]?.ToString() is "deposit" or "refund" && row["side"]?.ToString() != "payable" || !HasText(row["basis"]) ||
                    amount > 0 && !DateOnly.TryParse(row["dueOn"]?.ToString(), out _))
                    throw new BusinessException("CONTRACT_EXIT_INVALID_CHARGE", 422);
                var key = (row["kind"]!.ToString().Trim(), row["side"]!.ToString(), row["basis"]!.ToString().Trim());
                if (key.Item1 is "debt" or "volume") throw new BusinessException("CONTRACT_EXIT_DUPLICATE_CHARGE", 422);
                if (!keys.Add(key)) throw new BusinessException("CONTRACT_EXIT_DUPLICATE_CHARGE", 422);
                if (key.Item1 is "minimum-commitment" or "preparation-cost")
                {
                    var legalTask = request.Tasks.SingleOrDefault(t => t.Stage == "legal" && t.Status == "confirmed");
                    var legalItems = ContractExitDocumentText.LegalItems(legalTask?.Result is string saved ? JsonNode.Parse(saved)?.AsObject() : null).ToArray();
                    if (row["legalItemIndex"] is not JsonValue indexValue || !indexValue.TryGetValue<int>(out var index) ||
                        index < 0 || index >= legalItems.Length)
                        throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
                    var legal = legalItems[index];
                    var obligations = legal["obligation"] is JsonArray codes ? codes.Select(code => code?.ToString()).ToArray() : [legal["obligation"]?.ToString()];
                    if (!obligations.Contains(key.Item1) || !HasText(legal["calculationBasis"]) ||
                        legal["preparationItemIds"] is not JsonArray sources || sources.Count == 0)
                        throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
                    var available = PreparationItems(request).Where(preparation => preparation["category"]?.ToString() ==
                        (key.Item1 == "minimum-commitment" ? "committed-volume" : "preparation-cost"))
                        .Select(preparation => preparation["id"]!.ToString()).ToHashSet();
                    foreach (var source in sources)
                    {
                        var id = source?.ToString() ?? "";
                        if (!available.Contains(id)) throw new BusinessException("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", 422);
                        if (!chargedPreparations.Add(id)) throw new BusinessException("CONTRACT_EXIT_DUPLICATE_CHARGE", 422);
                    }
                }
            }
        }
    }

    private static IEnumerable<JsonObject> PreparationItems(ContractExitCase request)
    {
        var result = request.Tasks.SingleOrDefault(task => task.Stage == "operations")?.Result;
        return result is null ? [] : (JsonNode.Parse(result)?["preparationItems"] as JsonArray ?? []).OfType<JsonObject>();
    }

    private static void ValidatePreparationReview(ContractExitCase request, JsonObject? result)
    {
        if (!Flag(result?["preparationReviewed"]) || result?["preparationItems"] is not JsonArray items)
            throw new BusinessException("CONTRACT_EXIT_PREPARATION_REVIEW_REQUIRED", 422);
        if (items.Count > 100) throw new BusinessException("CONTRACT_EXIT_PREPARATION_INVALID", 422);
        var ids = new HashSet<string>();
        foreach (var item in items)
        {
            if (item is not JsonObject row || !HasText(row["id"]) || row["id"]!.ToString().Length > 100 ||
                !ids.Add(row["id"]!.ToString()) || !HasText(row["description"]) || row["description"]!.ToString().Length > 4000 ||
                row["category"]?.ToString() is not ("committed-volume" or "preparation-cost") ||
                !DateOnly.TryParse(row["scheduledOn"]?.ToString(), out _) ||
                (row["grossAmount"] is not null || row["recoverableAmount"] is not null) &&
                    (!Amount(row["grossAmount"], out var gross) || !Amount(row["recoverableAmount"], out var recoverable) || recoverable > gross) ||
                row["category"]?.ToString() == "committed-volume" && (!Amount(row["quantity"], out _) || !HasText(row["unit"])) ||
                HasText(row["attachmentId"]) && (!Guid.TryParse(row["attachmentId"]!.ToString(), out var attachment) || request.Files.All(file => file.Id != attachment)))
                throw new BusinessException("CONTRACT_EXIT_PREPARATION_INVALID", 422);
        }
    }

    /// <summary>The single case status, derived from the review steps.</summary>
    public static string CaseStatus(ContractExitCase request) =>
        request.Status == "draft" ? "draft"
        : Stages.All(stage => request.Tasks.Any(t => t.Stage == stage && t.Status == "confirmed")) ? "ready"
        : request.Tasks.Any(t => t.Status == "negotiating") ? "negotiating"
        : request.Tasks.Any(t => t.Status == "revision-requested") ? "revision-requested"
        : request.Tasks.Any(t => t.Stage == "accounting") && request.Tasks.Where(t => t.Stage != "accounting").All(t => t.Status == "confirmed") ? "accounting"
        : "review";

    private static string StageName(string stage) => stage switch { "legal" => "Pháp chế", "operations" => "Khai thác", _ => "Kế toán" };

    private static void SaveTotals(ContractExitCase request, ContractExitTask task, ContractExitBasis source)
    {
        var result = JsonNode.Parse(task.Result!)!.AsObject();
        var charges = Flag(result["noCharges"]) ? new JsonArray() : result["charges"]!.AsArray();
        var receivable = charges.Where(row => row!["side"]!.ToString() == "receivable").Sum(row => row!["amount"]!.GetValue<decimal>());
        var payable = charges.Where(row => row!["side"]!.ToString() == "payable").Sum(row => row!["amount"]!.GetValue<decimal>());
        if (request.Kind == "termination")
        {
            var data = JsonSerializer.SerializeToElement(source.Data, Json);
            var selected = result["selectedStatements"] as JsonArray ?? (data.TryGetProperty("selectionRequired", out _) ? [] : null);
            decimal unbilled = 0;
            if (selected is null && (!data.TryGetProperty("unbilledTotal", out var total) || !total.TryGetDecimal(out unbilled)))
                throw new BusinessException("CONTRACT_EXIT_BASIS_UNAVAILABLE");
            if (selected is not null)
            {
                if (Flag(result["settleUnbilled"]) &&
                    (!data.TryGetProperty("unbilledTotal", out var optionalTotal) || !optionalTotal.TryGetDecimal(out unbilled)))
                    throw new BusinessException("CONTRACT_EXIT_BASIS_UNAVAILABLE");
                var selectedTotal = selected.Sum(row => row!["amount"]!.GetValue<decimal>());
                result["selectedStatementsTotal"] = selectedTotal;
                receivable += selectedTotal;
                result["hasSupplementalSettlement"] = request.Tasks.SingleOrDefault(t => t.Stage == "operations")?.Result is string operations &&
                    JsonNode.Parse(operations)?["volumeDisposition"]?.ToString() == "supplemental" ||
                    new[] { "statementResolutions", "periodResolutions" }.Any(key => result[key] is JsonArray resolutions &&
                        resolutions.Any(row => row?["disposition"]?.ToString() == "supplemental"));
            }
            result["unbilledTotal"] = unbilled;
            var debt = result["outstandingDebt"]!.GetValue<decimal>();
            receivable += unbilled;
            if (result["debtSide"]?.ToString() == "payable") payable += debt;
            else receivable += debt;
        }
        result["totalReceivable"] = receivable;
        result["totalPayable"] = payable;
        task.Result = result.ToJsonString();
    }

    private static void ValidateOperationalScope(ContractExitCase request, ContractExitParent parent,
        ContractExitTask task, ContractExitBasis source)
    {
        var result = JsonNode.Parse(task.Result ?? "{}")!.AsObject();
        if (!DateOnly.TryParse(result["stopServiceOn"]?.ToString(), out var stop) ||
            stop < parent.StartDate || stop != request.EffectiveOn ||
            result["volumeDisposition"]?.ToString() is not ("settled" or "supplemental" or "none") ||
            !HasText(result["settlementBasis"]))
            throw new BusinessException("CONTRACT_EXIT_SCOPE_REQUIRED", 422);
        if (result["volumeDisposition"]!.ToString() == "none")
        {
            RequireNoVolumeActivity(source);
            result["noQuantity"] = true;
            result.Remove("settledPeriodFingerprint");
            result.Remove("settledPeriodId");
            result.Remove("settledPeriodRevision");
            result.Remove("supplementalDeadline");
            result.Remove("supplementalResponsible");
            task.Result = result.ToJsonString();
        }
        else if (result["volumeDisposition"]!.ToString() == "supplemental")
        {
            result["noQuantity"] = false;
            if (!DateOnly.TryParse(result["supplementalDeadline"]?.ToString(), out var deadline) ||
                deadline < stop || result["supplementalResponsible"]?.ToString() is not ("company" or "customer"))
                throw new BusinessException("CONTRACT_EXIT_SUPPLEMENTAL_REQUIRED", 422);
            // A previously saved actual-settlement selection is no longer evidence
            // once the operator explicitly confirms a supplemental plan.
            result.Remove("settledPeriodFingerprint");
            result.Remove("settledPeriodId");
            result.Remove("settledPeriodRevision");
            task.Result = result.ToJsonString();
        }
        else
        {
            result["noQuantity"] = false;
            var data = JsonSerializer.SerializeToElement(source.Data, Json);
            if (!data.TryGetProperty("officialPeriods", out var periods))
                throw new BusinessException("CONTRACT_EXIT_VOLUME_NOT_SETTLED", 409);
            RequireEarlierPeriodsLocked(data, stop);
            if (stop > Today(data))
            {
                // Volume from the current month up to the stop date is billed from the price list at settlement.
                result.Remove("settledPeriodFingerprint");
                result.Remove("settledPeriodId");
                result.Remove("settledPeriodRevision");
                task.Result = result.ToJsonString();
                return;
            }
            var matching = periods.EnumerateArray().Where(period => period.GetProperty("billingPeriod").GetString() ==
                stop.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (matching.Length > 1) throw new BusinessException("CONTRACT_EXIT_VOLUME_NOT_SETTLED", 409);
            if (matching.Length == 0)
            {
                // No volume was recorded in the stop month; earlier periods were checked above.
                result.Remove("settledPeriodFingerprint");
                result.Remove("settledPeriodId");
                result.Remove("settledPeriodRevision");
                task.Result = result.ToJsonString();
                return;
            }
            result["settledPeriodFingerprint"] = matching[0].GetProperty("fingerprint").GetString();
            result["settledPeriodId"] = matching[0].GetProperty("volumePeriodId").GetGuid();
            result["settledPeriodRevision"] = matching[0].GetProperty("revision").GetInt32();
            task.Result = result.ToJsonString();
        }
    }

    /// <summary>"Settled" covers every period up to the stop month, not only the last one.</summary>
    private static DateOnly Today(JsonElement data) =>
        data.TryGetProperty("today", out var today) ? today.Deserialize<DateOnly>() : DateOnly.MaxValue;

    // Periods up to the stop month must be locked; before the stop date only months already closed (before today's month).
    private static void RequireEarlierPeriodsLocked(JsonElement data, DateOnly stop)
    {
        var today = Today(data);
        var cutoff = stop <= today ? stop : today.AddDays(1 - today.Day).AddDays(-1);
        var month = cutoff.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        if (!data.TryGetProperty("volumePeriods", out var periods)) return;
        if (periods.EnumerateArray().Any(period => string.CompareOrdinal(period.GetProperty("billingPeriod").GetString(), month) <= 0 &&
            period.GetProperty("status").GetString() != "Locked" &&
            (!period.TryGetProperty("lineCount", out var count) || count.GetInt32() > 0)))
            throw new BusinessException("CONTRACT_EXIT_VOLUME_NOT_SETTLED", 409);
    }

    private static void RequireNoVolumeActivity(ContractExitBasis source)
    {
        var data = JsonSerializer.SerializeToElement(source.Data, Json);
        if (!data.TryGetProperty("hasVolumeActivity", out var activity) || activity.ValueKind != JsonValueKind.False)
            throw new BusinessException("CONTRACT_EXIT_VOLUME_ACTIVITY_EXISTS", 409);
    }

    private static void ValidateSelectedStatements(ContractExitCase request, ContractExitTask task, ContractExitBasis source)
    {
        if (request.Kind != "termination") return;
        var result = JsonNode.Parse(task.Result ?? "{}")!.AsObject();
        var data = JsonSerializer.SerializeToElement(source.Data, Json);
        if (!data.TryGetProperty("selectionRequired", out var selection) || !selection.GetBoolean()) return;
        // Every statement already carries its own classification and basis in statementResolutions.
        var selected = result["selectedStatements"] as JsonArray ?? [];
        var available = data.GetProperty("statements").EnumerateArray()
            .Where(row => !row.TryGetProperty("canSelect", out var allowed) || allowed.GetBoolean())
            .ToDictionary(row => row.GetProperty("statementId").GetGuid(), row => row.GetProperty("totalAmount").GetDecimal());
        var seen = new HashSet<Guid>();
        foreach (var item in selected)
        {
            if (item is not JsonObject row || !Guid.TryParse(row["statementId"]?.ToString(), out var id) ||
                !seen.Add(id) || !available.TryGetValue(id, out var total) ||
                !Amount(row["amount"], out var amount) || amount > total ||
                !HasText(row["basis"]) || !Guid.TryParse(row["attachmentId"]?.ToString(), out var attachment) ||
                request.Files.All(file => file.Id != attachment))
                throw new BusinessException("CONTRACT_EXIT_STATEMENT_INVALID", 422);
        }
        // A revision and its original represent the same obligation family.
        var statementRows = data.GetProperty("statements").EnumerateArray()
            .ToDictionary(row => row.GetProperty("statementId").GetGuid());
        Guid Family(Guid id)
        {
            var visited = new HashSet<Guid>();
            while (statementRows.TryGetValue(id, out var row) && row.TryGetProperty("originalStatementId", out var original) &&
                original.ValueKind == JsonValueKind.String && original.TryGetGuid(out var parent))
            {
                if (!visited.Add(id)) throw new BusinessException("CONTRACT_EXIT_DUPLICATE_STATEMENT_FAMILY", 422);
                id = parent;
            }
            return id;
        }
        if (seen.Select(Family).Distinct().Count() != seen.Count)
            throw new BusinessException("CONTRACT_EXIT_DUPLICATE_STATEMENT_FAMILY", 422);
        ValidateResolutions(result, data, "statements", "statementResolutions", "statementId", request, seen);
        ValidateResolutions(result, data, "periods", "periodResolutions", "volumePeriodId", request, null);
        if (Flag(result["settleUnbilled"]) &&
            (!data.TryGetProperty("unbilledTotal", out var unbilled) || unbilled.ValueKind != JsonValueKind.Number))
            throw new BusinessException("CONTRACT_EXIT_BASIS_UNAVAILABLE");
        if (Flag(result["settleUnbilled"]) && data.TryGetProperty("unbilledPeriodIds", out var unbilledPeriods))
        {
            var resolutions = result["periodResolutions"] as JsonArray;
            if (unbilledPeriods.EnumerateArray().Any(period => resolutions is null || !resolutions.Any(row =>
                row?["volumePeriodId"]?.ToString() == period.GetGuid().ToString() && row?["disposition"]?.ToString() == "payable")))
                throw new BusinessException("CONTRACT_EXIT_UNBILLED_RESOLUTION_CONFLICT", 422);
        }
        if (result["periodResolutions"] is JsonArray periodRows && periodRows.Any(row => row?["disposition"]?.ToString() == "payable" &&
            (!Flag(result["settleUnbilled"]) || !data.TryGetProperty("unbilledPeriodIds", out var ids) ||
                !ids.EnumerateArray().Any(id => id.GetGuid().ToString() == row?["volumePeriodId"]?.ToString()))))
            throw new BusinessException("CONTRACT_EXIT_UNBILLED_RESOLUTION_CONFLICT", 422);
        // An additional debt entry must identify a different obligation from selected periods.
        if (result["outstandingDebt"] is JsonValue debt && debt.TryGetValue<decimal>(out var additional) &&
            additional > 0 && !HasText(result["additionalDebtBasis"]))
            throw new BusinessException("CONTRACT_EXIT_ADDITIONAL_DEBT_BASIS_REQUIRED", 422);
    }

    private static void ValidateResolutions(JsonObject result, JsonElement data, string sourceKey, string resultKey,
        string idKey, ContractExitCase request, HashSet<Guid>? payableIds)
    {
        if (!data.TryGetProperty(sourceKey, out var source)) return;
        var required = source.EnumerateArray().Select(row => row.GetProperty(idKey).GetGuid()).ToHashSet();
        var rows = result[resultKey] as JsonArray;
        if (required.Count == 0 && (rows is null || rows.Count == 0)) return;
        if (rows is null || rows.Count != required.Count)
            throw new BusinessException("CONTRACT_EXIT_RESOLUTION_REQUIRED", 422);
        var seen = new HashSet<Guid>();
        foreach (var item in rows)
        {
            if (item is not JsonObject row || !Guid.TryParse(row[idKey]?.ToString(), out var id) ||
                !required.Contains(id) || !seen.Add(id) || !HasText(row["basis"]))
                throw new BusinessException("CONTRACT_EXIT_RESOLUTION_INVALID", 422);
            var disposition = row["disposition"]?.ToString();
            if (disposition is not ("completed" or "supplemental" or "excluded" or "payable") ||
                payableIds is not null && payableIds.Contains(id) != (disposition == "payable"))
                throw new BusinessException("CONTRACT_EXIT_RESOLUTION_INVALID", 422);
            if (disposition == "supplemental" &&
                (!DateOnly.TryParse(row["deadline"]?.ToString(), out var deadline) || deadline < request.EffectiveOn ||
                    row["responsible"]?.ToString() is not ("company" or "customer")))
                throw new BusinessException("CONTRACT_EXIT_RESOLUTION_INVALID", 422);
        }
    }

    private void OpenRound(ContractExitCase request, Actor actor, string stage, string type, string[] items, string? note)
    {
        var rounds = JsonNode.Parse(request.Negotiations)!.AsArray();
        rounds.Add(new JsonObject
        {
            ["id"] = Guid.NewGuid(), ["type"] = type, ["stage"] = stage, ["status"] = "open", ["items"] = JsonSerializer.SerializeToNode(items),
            ["topic"] = string.IsNullOrWhiteSpace(note) ? null : note, ["requestedBy"] = actor.Id, ["requestedAt"] = Now
        });
        request.Negotiations = rounds.ToJsonString();
    }

    private static IEnumerable<JsonObject> OpenRounds(ContractExitCase request) =>
        JsonNode.Parse(request.Negotiations)!.AsArray().OfType<JsonObject>().Where(r => r["status"]?.ToString() == "open");

    private static bool Flag(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
    private static bool HasText(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text);
    private static bool Amount(JsonNode? node, out decimal amount)
    {
        amount = 0;
        return node is JsonValue value && value.TryGetValue(out amount) && amount >= 0 && amount <= 999999999999999m && amount == decimal.Truncate(amount);
    }

    private static void Preserve(ContractExitTask task)
    {
        var history = JsonNode.Parse(task.History)!.AsArray();
        history.Add(JsonSerializer.SerializeToNode(new { task.Result, task.Note, task.ConfirmedAt, task.AssigneeId, task.SourceVersion, task.Status }, Json));
        task.History = history.ToJsonString();
    }

    private static ContractExitTask FindTask(ContractExitCase request, string stage)
    {
        if (!Stages.Contains(stage)) throw new BusinessException("NOT_FOUND", 404);
        return request.Tasks.SingleOrDefault(t => t.Stage == stage) ?? throw new BusinessException("NOT_FOUND", 404);
    }

    private static bool CanView(Actor actor, ContractExitCase request) => request.OwnerId == actor.Id ||
        request.DocumentId is not null && actor.Role is "BoardMember" or "BoardChair" ||
        request.Tasks.Any(t => t.AssigneeId == actor.Id && StaffStage(actor) == t.Stage || ManagedStage(actor) == t.Stage);
    private static void View(Actor actor, ContractExitCase request)
    {
        if (!CanView(actor, request)) throw new BusinessException("NOT_FOUND", 404);
    }

    private async Task<object> Read(Actor actor, ContractExitCase request, CancellationToken ct) =>
        ToView(actor, request, await repository.Parent(request.ContractId, false, ct), await repository.Document(request.DocumentId, ct));

    private static object ToView(Actor actor, ContractExitCase request, ContractExitParent parent, ContractExitDocument? document) => new
    {
        document = document is null ? null : new
        {
            document.Id, document.Code, status = ContractRules.ToClientStatus(document.Status), document.Version,
            rounds = new JsonArray(document.Rounds.Select((r, i) => (JsonNode)ContractService.Round(r, i > 0 ? document.Rounds[i - 1].Result : null, actor)).ToArray())
        },
        parentStatus = parent.Status,
        request.Code, contractCode = parent.Code, contractTitle = parent.Title, parent.CustomerName, request.Kind, request.Title,
        request.RequestingParty, request.RequestedOn, request.EffectiveOn, request.Reason, request.Status, request.Version,
        request.OwnerId, negotiations = JsonNode.Parse(request.Negotiations), parent.SignedOn, parent.StartDate, parent.EndDate, parent.NoticeRequiredDays,
        mayAssignStage = ManagedStage(actor),
        noticeDays = request.EffectiveOn.DayNumber - request.RequestedOn.DayNumber,
        tasks = request.Tasks.OrderBy(t => Array.IndexOf(Stages, t.Stage)).Select(t => new
        {
            t.Stage, t.Status, t.AssigneeId, result = t.Result is null ? null : JsonNode.Parse(t.Result), t.Note,
            t.ConfirmedAt, t.SourceVersion, history = JsonNode.Parse(t.History)
        }),
        attachments = request.Files.Select(f => new { f.Id, f.Name, f.Size })
    };
}
