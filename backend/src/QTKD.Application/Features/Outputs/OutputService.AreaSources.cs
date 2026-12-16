using System.Globalization;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Outputs;

public sealed partial class OutputService
{
    public async Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var options = await repository.AreaHandoverOptions(actor, areaId, Now, ct);
        var (estimates, sources) = await repository.AreaHandoverBasis(areaId, ct);
        var offered = options.Contracts.Select(c => c.Id).ToHashSet();
        return options with { Progress = HandoverProgress(estimates, sources).Where(p => offered.Contains(p.ContractId)).ToList() };
    }

    public async Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, CancellationToken ct)
    {
        if (areaId.HasValue) RequireHandoverViewer(actor);
        else Staff(actor);
        var items = await repository.AreaSources(actor, areaId, Now, ct);
        if (areaId is not { } area) return items;
        var (estimates, sources) = await repository.AreaHandoverBasis(area, ct);
        var progress = HandoverProgress(estimates, sources).ToDictionary(p => (p.ContractId, p.ServiceId));
        return items.Select(i => progress.TryGetValue((i.ContractId, i.ServiceId), out var p)
            ? i with { ExpectedQuantity = p.Expected, HandedOverQuantity = p.HandedOver } : i).ToList();
    }

    /// <summary>Expected and handed over quantity per contract and service; only the latest revision of each document counts.</summary>
    public static IReadOnlyList<AreaHandoverProgress> HandoverProgress(IEnumerable<AreaHandoverEstimate> estimates,
        IEnumerable<AreaOutputSource> sources)
    {
        var handed = sources.GroupBy(s => s.SourceId).Select(g => g.MaxBy(s => s.Revision)!)
            .GroupBy(s => (s.ContractId, s.ServiceId)).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
        var expected = estimates.GroupBy(e => (e.ContractId, e.ServiceId))
            .ToDictionary(g => g.Key, g => g.Any(e => e.Quantity.HasValue) ? g.Sum(e => e.Quantity ?? 0m) : (decimal?)null);
        return expected.Keys.Union(handed.Keys)
            .Select(k => new AreaHandoverProgress(k.ContractId, k.ServiceId, expected.GetValueOrDefault(k), handed.GetValueOrDefault(k)))
            .ToList();
    }

    public async Task<(string Name, Stream Content)> AreaSourceFile(Actor actor, Guid id, int revision, Guid? areaId, CancellationToken ct)
    {
        if (areaId.HasValue) RequireHandoverViewer(actor);
        else Staff(actor);
        var source = await repository.AreaSourceEvidence(actor, id, revision, areaId, Now, ct);
        return (source.EvidenceName, storage.Open(new(id, source.EvidenceName, source.EvidenceSize, "application/octet-stream", source.EvidenceKey)));
    }

    public async Task<AreaSourceItem> HandOverAreaSource(Actor actor, Guid areaId, Guid? sourceId, AreaOutputHandover request,
        OutputUpload? upload, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var reference = SourceKey(request.Reference);
        var areaCode = request.AreaCode?.Trim();
        var areaName = request.AreaName?.Trim();
        if (sourceId.HasValue ? request.Revision is not > 0 : request.Revision.HasValue)
            throw new BusinessException("OUTPUT_INVALID", 422);
        var errors = new Dictionary<string, string>();
        if (request.ContractId == Guid.Empty) errors["contractId"] = "Chọn hợp đồng.";
        if (request.ServiceId == Guid.Empty) errors["serviceId"] = "Chọn dịch vụ.";
        if (request.Quantity is not { } quantity || quantity is < 0 or > 999999999999999.9999m || decimal.Round(quantity, 4) != quantity)
            errors["quantity"] = "Số lượng phải là số không âm, tối đa 4 chữ số thập phân.";
        if (request.Unit?.Trim() is not { Length: > 0 and <= 50 }) errors["unit"] = "Chọn đơn vị tính.";
        if (request.PerformedAt.UtcDateTime.Year is < 1900 or > 9998) errors["performedAt"] = "Nhập ngày thực hiện.";
        if (reference.Length is < 1 or > 120 || reference.Any(char.IsControl)) errors["reference"] = "Nhập số chứng từ, tối đa 120 ký tự.";
        if (areaCode is not { Length: > 0 and <= 50 } || areaCode.Any(char.IsControl)) errors["areaCode"] = "Nhập mã khu vực, tối đa 50 ký tự.";
        if (areaName is not { Length: > 0 and <= 200 } || areaName.Any(char.IsControl)) errors["areaName"] = "Nhập tên khu vực, tối đa 200 ký tự.";
        if (sourceId.HasValue && request.Reason?.Trim() is not { Length: > 0 and <= 1000 }) errors["reason"] = "Nhập lý do xác nhận lại.";
        if (!ValidFile(upload)) errors["file"] = "Đính kèm chứng từ đã ký: PDF, Office hoặc ảnh, tối đa 20 MB.";
        if (!request.Confirmed) errors["confirmed"] = "Xác nhận đã đối chiếu với nhật ký khai thác và chứng từ gốc.";
        if (errors.Count > 0) throw new BusinessException("OUTPUT_INVALID", 422, new { fieldErrors = errors });
        var reason = sourceId.HasValue ? Reason(request.Reason) : null;
        var id = sourceId ?? Guid.NewGuid();
        var input = new OutputDraft(request.ServiceId, areaId, request.Quantity, request.Unit, request.PerformedAt, reference);
        var billing = SourceBilling(request.PerformedAt);
        StagedContractFile? staged = null;
        var keep = false;
        try
        {
            var result = await repository.Write(async () =>
            {
                var now = Now;
                var previous = sourceId.HasValue ? await repository.LockAreaSource(actor, id, areaId, now, ct) : null;
                if (previous != null && previous.Revision != request.Revision) throw new BusinessException("OUTPUT_STALE");
                if (previous != null && (previous.ContractId != request.ContractId || previous.BillingPeriod != billing ||
                    previous.Reference != reference))
                    throw new BusinessException("OUTPUT_SOURCE_IDENTITY", 422);
                var contract = await repository.AreaHandoverContract(actor, areaId, request.ContractId, now, ct);
                var period = await repository.LockExistingPeriod(contract.ContractId, billing, ct);
                var received = previous == null ? null : await repository.ReceivedAreaSource(id, ct);
                if (period is { Status: VolumeStatus.Locked } && (period.ActiveUnlockId is null || previous is null))
                    throw new BusinessException("OUTPUT_LOCKED", 409, new
                    {
                        period = billing,
                        periodId = period.VolumePeriodId,
                        fieldErrors = new Dictionary<string, string> { ["performedAt"] = $"Kỳ {PeriodText(billing)} đã khóa." },
                    });
                if (period != null) await RequireOutputWrite(period, received?.VolumeLineId, ct);
                if (previous == null && await repository.AreaSourceWithReference(contract.ContractId, billing, reference, ct) is { } existing)
                    throw new BusinessException("OUTPUT_SOURCE_REFERENCE_EXISTS", 409, new
                    {
                        sourceId = existing.SourceId,
                        areaId = existing.AreaId,
                        areaCode = existing.AreaCode,
                        period = existing.BillingPeriod,
                        fieldErrors = new Dictionary<string, string>
                        {
                            ["reference"] = $"Số chứng từ đã được bàn giao cho hợp đồng trong kỳ {PeriodText(billing)}.",
                        },
                    });
                now = Now;
                await ValidateAreaSource(actor, contract, billing, input, now, ct);
                staged = await Stage(upload!, ct);
                var source = new AreaOutputSource
                {
                    SourceId = id, Revision = (previous?.Revision ?? 0) + 1, Reference = reference,
                    ContractId = contract.ContractId, BillingPeriod = billing, AreaId = areaId, AreaCode = areaCode!, AreaName = areaName!,
                    ServiceId = input.ServiceId, Quantity = input.Quantity!.Value, Unit = input.Unit!.Trim(),
                    PerformedAt = input.PerformedAt.UtcDateTime, ConfirmedBy = actor.Id, ConfirmedAt = now,
                    EvidenceName = staged.Name, EvidenceKey = staged.StorageKey, EvidenceSize = staged.Size, Reason = reason,
                };
                repository.AddAreaSource(source);
                if (period != null && (previous == null || received != null))
                    InvalidateReview(period);
                await repository.Save(ct);
                await RecordAreaSource(actor, "AREA_OUTPUT_HANDED_OVER", source, null, ct);
                return (await repository.AreaSources(actor, areaId, now, ct)).Single(x => x.Id == id);
            }, ct);
            keep = true;
            return result;
        }
        finally { if (!keep && staged != null) storage.Discard(staged); }
    }

    public Task<OutputListItem> ReceiveAreaSource(Actor actor, Guid id, AreaSourceReceipt request, bool adjust, CancellationToken ct)
    {
        Staff(actor);
        if (request.Revision <= 0 || (adjust ? request.OutputVersion is not > 0 : request.OutputVersion.HasValue))
            throw new BusinessException("OUTPUT_INVALID", 422);
        return repository.Write(async () =>
        {
            var now = Now;
            var source = await repository.LockAreaSource(actor, id, null, now, ct);
            if (source.Revision != request.Revision) throw new BusinessException("OUTPUT_STALE");
            var previous = await repository.ReceivedAreaSource(id, ct);
            if (previous != null && !adjust) throw new BusinessException("OUTPUT_DUPLICATE");
            if (adjust && (previous == null || previous.Version != request.OutputVersion || previous.AreaSourceRevision >= source.Revision))
                throw new BusinessException("OUTPUT_STALE");
            var period = previous == null
                ? await repository.LockForEntry(source.ContractId, source.BillingPeriod, ct)
                : await repository.LockPeriod(previous.VolumePeriodId, ct);
            await RequireOutputWrite(period, previous?.VolumeLineId, ct);
            now = Now;
            var contract = await repository.InputContract(actor, source.ContractId, now, ct);
            var input = new OutputDraft(source.ServiceId, source.AreaId, source.Quantity, source.Unit,
                new DateTimeOffset(source.PerformedAt), source.Reference);
            var facts = await ValidateAreaSource(actor, contract, source.BillingPeriod, input, now, ct);
            var evidence = new StagedContractFile { Name = source.EvidenceName, StorageKey = source.EvidenceKey, Size = source.EvidenceSize };
            // Keep the original signed evidence, and ensure it is available before creating a reference.
            await using var proof = storage.Open(new(source.SourceId, evidence.Name, evidence.Size, "application/octet-stream", evidence.StorageKey));
            var line = previous == null ? NewAreaLine(actor, source, period, now) : await repository.Edit(actor, previous.VolumeLineId, now, ct);
            if (previous != null && line.Version != request.OutputVersion) throw new BusinessException("OUTPUT_STALE");
            var before = previous == null ? null : Snapshot(line);
            Apply(line, input, facts.Area, actor, now);
            line.AreaCodeSnapshot = source.AreaCode;
            line.AreaNameSnapshot = source.AreaName;
            line.ConfirmedAt = source.ConfirmedAt;
            line.ConfirmedBy = source.ConfirmedBy;
            line.AreaSourceRevision = source.Revision;
            line.Version = (line.Version ?? 0) + 1;
            var file = File(line.VolumeLineId, actor, evidence, now);
            if (previous == null) repository.AddLine(new(line, file, Version(line, file, actor, now)));
            else repository.AddAdjustment(file, Version(line, file, actor, now, before, source.Reason!, period.ActiveUnlockId));
            InvalidateReview(period);
            await repository.Save(ct);
            await RecordAreaSource(actor, previous == null ? "OUTPUT_AREA_RECEIVED" : "OUTPUT_AREA_REVISED", source, line.VolumeLineId, ct);
            return await repository.Get(actor, line.VolumeLineId, now, ct);
        }, ct);
    }

    private async Task<OutputValidation> ValidateAreaSource(Actor actor, Contract contract, string billing, OutputDraft input,
        DateTime now, CancellationToken ct)
    {
        var signedAt = await repository.SigningCompletedAt(contract, ct);
        var (check, facts) = await Validate(actor, contract, billing, input, signedAt, now, 0, ct);
        if (check.Error != null)
            throw new BusinessException(check.Error, 422, SourceFieldErrors.TryGetValue(check.Error, out var field)
                ? new { fieldErrors = new Dictionary<string, string> { [field.Field] = field.Message } } : null);
        return facts!;
    }

    private static readonly Dictionary<string, (string Field, string Message)> SourceFieldErrors = new()
    {
        ["OUTPUT_INVALID"] = ("serviceId", "Dịch vụ hoặc đơn vị tính không hợp lệ."),
        ["OUTPUT_CONTRACT_NOT_SIGNED"] = ("contractId", "Hợp đồng chưa hoàn tất ký đủ hai bên."),
        ["OUTPUT_SIGNING_EVIDENCE_MISSING"] = ("contractId", "Chưa đủ căn cứ xác minh thời điểm hợp đồng ký đủ hai bên."),
        ["OUTPUT_BEFORE_CONTRACT_SIGNING"] = ("performedAt", "Ngày thực hiện sớm hơn thời điểm hợp đồng ký đủ hai bên."),
        ["OUTPUT_OUTSIDE_TERM"] = ("performedAt", "Ngày thực hiện ngoài thời hạn hợp đồng."),
        ["OUTPUT_AREA_UNAVAILABLE"] = ("serviceId", "Dịch vụ không được phép tại khu vực."),
        ["OUTPUT_OUTSIDE_SERVICE"] = ("serviceId", "Dịch vụ không có trong hợp đồng tại khu vực."),
    };

    private static string PeriodText(string billing) => $"{billing[5..]}/{billing[..4]}";

    private Task RecordAreaSource(Actor actor, string action, AreaOutputSource source, Guid? outputId, CancellationToken ct) =>
        audit.AppendAsync(new AuditEntry(actor.Id, action, "AreaOutputSource", source.SourceId,
            new { source.Revision, source.AreaId, source.ContractId, source.Reference, source.ConfirmedAt, source.Reason, outputId }, null), ct);

    private static string SourceBilling(DateTimeOffset performedAt)
    {
        if (performedAt.UtcDateTime.Year is < 1900 or > 9998) throw new BusinessException("OUTPUT_INVALID", 422);
        return performedAt.UtcDateTime.AddHours(7).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    private static VolumeLine NewAreaLine(Actor actor, AreaOutputSource source, VolumePeriod period, DateTime now)
    {
        var id = Guid.NewGuid();
        return new()
        {
            VolumeLineId = id, VolumePeriodId = period.VolumePeriodId, RecordCode = $"SL-{source.BillingPeriod[..4]}-{id:N}",
            SourceKind = AreaSource, SourceKey = source.SourceId.ToString("D").ToUpperInvariant(), AreaSourceId = source.SourceId,
            RecordedBy = actor.Id, RecordedAt = now,
        };
    }

    private static void RequireHandoverViewer(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.OperationsManager) or nameof(UserRole.OperationsStaff) or nameof(UserRole.Accountant)
            or nameof(UserRole.AccountingManager) or nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair)))
            throw new BusinessException("FORBIDDEN", 403);
    }

    private static void RequireAreaManager(Actor actor)
    {
        if (actor.Role != nameof(UserRole.OperationsManager) || actor.ManagedDepartmentId != actor.DepartmentId)
            throw new BusinessException("FORBIDDEN", 403);
    }
}
