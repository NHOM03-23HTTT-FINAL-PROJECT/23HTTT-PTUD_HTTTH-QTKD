using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.ContractExits;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractExitBasisRepository(QtkdDbContext db, AppendixEffectivity effectivity, TimeProvider clock) : IContractExitBasis
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct)
    {
        if (stage == "legal") return await Legal(request, ct);
        if (stage == "operations" && request.Kind == "cancellation")
        {
            var signedAt = await db.Set<SigningSession>().AsNoTracking()
                .Where(s => s.ContractId == request.ContractId && s.Status == SigningStatus.Succeeded)
                .MaxAsync(s => s.ResultAt ?? s.CompanySignedAt, ct);
            return Basis(new { signedOn = signedAt is DateTime date ? BusinessDate(date) : (DateOnly?)null, through = request.EffectiveOn },
                signedAt is null ? ["Chưa xác định được ngày hoàn tất ký hợp đồng."] : []);
        }
        if (stage == "accounting" && request.Kind == "cancellation")
            return Basis(new { confirmations = Confirmations(request) }, []);

        var volume = await FinalPeriod(request, ct);
        var hasPriceList = await db.Set<PriceList>().AsNoTracking().AnyAsync(p => p.ContractId == request.ContractId, ct);
        if (stage == "operations")
        {
            var contract = await db.Contracts.AsNoTracking().Where(c => c.ContractId == request.ContractId)
                .Select(c => new { c.ContractId, c.Version, c.StartDate, c.EndDate }).SingleAsync(ct);
            // Source identity is the agreed service scope. Future volume remains informational
            // and does not invalidate a signed-off supplemental settlement plan.
            var identity = Basis(new { contract, request.EffectiveOn }, []);
            var cutoff = StopDate(request);
            var volumeActivityDates = (await (from line in db.Set<VolumeLine>().AsNoTracking()
                                           join period in db.Set<VolumePeriod>().AsNoTracking() on line.VolumePeriodId equals period.VolumePeriodId
                                           where period.ContractId == request.ContractId
                                           select line.PerformedAt).ToListAsync(ct))
                .Select(date => date is DateTime value ? (DateOnly?)BusinessDate(value) : null).ToList();
            var volumePeriods = await db.Set<VolumePeriod>().AsNoTracking()
                .Where(p => p.ContractId == request.ContractId)
                .OrderBy(p => p.BillingPeriod)
                .Select(p => new { p.VolumePeriodId, p.BillingPeriod, p.Status, p.Revision,
                    lineCount = db.Set<VolumeLine>().Count(l => l.VolumePeriodId == p.VolumePeriodId) })
                .ToListAsync(ct);
            var lockedPeriods = await (from period in db.Set<VolumePeriod>().AsNoTracking()
                                       join snapshot in db.Set<VolumePeriodVersion>().AsNoTracking()
                                           on new { Id = period.VolumePeriodId, period.Revision } equals new { Id = snapshot.VolumePeriodId, snapshot.Revision }
                                       where period.ContractId == request.ContractId && period.Status == VolumeStatus.Locked
                                       orderby period.BillingPeriod, period.VolumePeriodId
                                       select new { period.VolumePeriodId, period.BillingPeriod, period.Revision, snapshot.Snapshot })
                .ToListAsync(ct);
            foreach (var locked in lockedPeriods)
            {
                using var snapshot = JsonDocument.Parse(locked.Snapshot);
                // Retained snapshots remain evidence even if live lines have been removed.
                if (!snapshot.RootElement.TryGetProperty("lines", out var savedLines) || savedLines.ValueKind != JsonValueKind.Array)
                    volumeActivityDates.Add(null);
                else foreach (var line in savedLines.EnumerateArray())
                    volumeActivityDates.Add(line.TryGetProperty("performedAt", out var performed) &&
                        performed.ValueKind == JsonValueKind.String && performed.TryGetDateTime(out var date)
                        ? BusinessDate(date) : null);
            }
            var hasVolumeActivity = volumeActivityDates.Any(date => date is null || date <= cutoff);
            var officialPeriods = lockedPeriods.Select(period => new
            {
                period.VolumePeriodId, period.BillingPeriod, period.Revision,
                fingerprint = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(period.Snapshot)))
            }).ToArray();
            return identity with { Data = new
            {
                volume.Data.BillingPeriod, volume.Data.PeriodId, volume.Data.LockedRevision,
                volume.Data.Through, volume.Data.Lines,
                officialVolumeAvailable = volume.Issues.Count == 0, warnings = volume.Issues,
                contract.StartDate, contract.EndDate, effectiveOn = request.EffectiveOn, officialPeriods,
                hasVolumeActivity, volumeActivityDates,
                volumePeriods = volumePeriods.Select(p => new { p.VolumePeriodId, p.BillingPeriod, status = p.Status.ToString(), p.Revision, p.lineCount }).ToArray(),
                hasPriceList,
                today = ContractCalendar.Today(clock)
            } };
        }
        if (stage != "accounting") throw new BusinessException("VALIDATION", 422);
        var operations = request.Tasks.SingleOrDefault(t => t.Stage == "operations");
        if (operations?.Result is string operationsResult &&
            JsonSerializer.Deserialize<JsonElement>(operationsResult).TryGetProperty("volumeDisposition", out _))
        {
            var statements = await db.Set<PaymentStatement>().AsNoTracking()
                .Where(p => p.ContractId == request.ContractId && p.Status != PaymentStatus.Cancelled && p.Status != PaymentStatus.Rejected)
                .OrderBy(p => p.StatementId)
                .Select(p => new { p.StatementId, p.BillingPeriod, p.Status, p.TotalAmount, p.OriginalStatementId,
                    canSelect = p.Status == PaymentStatus.Approved || p.Status == PaymentStatus.Signed || p.Status == PaymentStatus.Issued })
                .ToListAsync(ct);
            var stopMonth = StopDate(request).ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var periods = await db.Set<VolumePeriod>().AsNoTracking()
                .Where(p => p.ContractId == request.ContractId && string.Compare(p.BillingPeriod, stopMonth) <= 0)
                .OrderBy(p => p.BillingPeriod)
                .Select(p => new { p.VolumePeriodId, p.BillingPeriod, p.Status, p.Revision })
                .ToListAsync(ct);
            var financial = await Financial(request, volume, ct);
            var data = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(financial.Data, Json))!.AsObject();
            data["statements"] = JsonSerializer.SerializeToNode(statements.Select(p => new
            {
                p.StatementId, p.BillingPeriod, status = p.Status.ToString(), p.TotalAmount, p.OriginalStatementId, p.canSelect
            }).ToArray(), Json);
            data["periods"] = JsonSerializer.SerializeToNode(periods.Select(p => new
            {
                p.VolumePeriodId, p.BillingPeriod, status = p.Status.ToString(), p.Revision
            }).ToArray(), Json);
            data["hasPriceList"] = JsonSerializer.SerializeToNode(hasPriceList, Json);
            data["selectionRequired"] = true;
            data["warnings"] = JsonSerializer.SerializeToNode(financial.Issues, Json);
            return Basis(data, []);
        }
        return await Financial(request, volume, ct);
    }

    private async Task<ContractExitBasis> Legal(ContractExitCase request, CancellationToken ct)
    {
        var contract = await db.Contracts.AsNoTracking().Where(c => c.ContractId == request.ContractId)
            .Select(c => new { c.ContractCode, c.Title, c.Version, c.StartDate, c.EndDate, c.Content, c.PaymentTerms })
            .SingleAsync(ct);
        var appendices = (await effectivity.Effects(request.ContractId, ct)).Where(a => a.IsSigned)
            .OrderBy(a => a.From).ThenBy(a => a.Id).ToArray();
        var attachments = await db.Set<Attachment>().AsNoTracking().Where(a => a.ContractId == request.ContractId)
            .OrderBy(a => a.AttachmentId).Select(a => new { id = a.AttachmentId, a.FileName }).ToListAsync(ct);
        var legalResult = request.Tasks.SingleOrDefault(task => task.Stage == "legal")?.Result;
        var linkedPreparations = legalResult is not null && ContractExitDocumentText.LegalItems(System.Text.Json.Nodes.JsonNode.Parse(legalResult)?.AsObject())
            .Any(item => item["preparationItemIds"] is System.Text.Json.Nodes.JsonArray ids && ids.Count > 0);
        // A linked legal conclusion pins the operational inventory it reviewed.
        var operationsResult = linkedPreparations ? request.Tasks.SingleOrDefault(task => task.Stage == "operations")?.Result : null;
        var operational = operationsResult is null ? null : System.Text.Json.Nodes.JsonNode.Parse(operationsResult);
        var preparations = operational is null ? null : new {
            reviewed = operational["preparationReviewed"]?.DeepClone(),
            items = operational["preparationItems"]?.DeepClone()
        };
        return Basis(new { contract, appendices, attachments, preparations }, []);
    }

    private async Task<(PeriodBasis Data, List<string> Issues)> FinalPeriod(ContractExitCase request, CancellationToken ct)
    {
        var cutoff = StopDate(request);
        var month = cutoff.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var today = ContractCalendar.Today(clock);
        var through = today < cutoff ? today : cutoff;
        var issues = new List<string>();
        if (today < cutoff) issues.Add("Sản lượng đến ngày ngừng dịch vụ chưa được chốt.");
        var period = await db.Set<VolumePeriod>().AsNoTracking()
            .SingleOrDefaultAsync(p => p.ContractId == request.ContractId && p.BillingPeriod == month, ct);
        if (period is null)
        {
            issues.Add("Chưa có kỳ sản lượng cuối.");
            return (new(month, null, null, through, []), issues);
        }

        var locked = period.Status == VolumeStatus.Locked
            ? await db.Set<VolumePeriodVersion>().AsNoTracking()
                .Where(v => v.VolumePeriodId == period.VolumePeriodId && v.Revision == period.Revision)
                .Select(v => v.Snapshot).SingleOrDefaultAsync(ct)
            : null;
        List<VolumeBasisLine> lines;
        if (locked is not null)
        {
            using var snapshot = JsonDocument.Parse(locked);
            var snapshotLines = snapshot.RootElement.GetProperty("lines").Deserialize<OutputListItem[]>(Json)
                ?? throw new BusinessException("EXIT_VOLUME_SNAPSHOT_UNAVAILABLE", 409);
            lines = snapshotLines.Select(line => new VolumeBasisLine(line.Id, line.ServiceId, line.Service, line.AreaId,
                line.AreaName, line.Quantity, line.Unit, line.PerformedAt)).ToList();
            if (lines.Any(line => line.PerformedAt is null))
                issues.Add("Phiên bản sản lượng đã khóa thiếu ngày phát sinh.");
        }
        else
        {
            issues.Add("Kỳ sản lượng cuối chưa có phiên bản đã khóa hợp lệ.");
            lines = await (from line in db.Set<VolumeLine>().AsNoTracking()
                           join service in db.Set<Service>().AsNoTracking() on line.ServiceId equals service.ServiceId
                           where line.VolumePeriodId == period.VolumePeriodId
                           select new VolumeBasisLine(line.VolumeLineId, line.ServiceId, service.ServiceName, line.AreaId,
                               line.AreaNameSnapshot, line.Quantity, line.Unit, line.PerformedAt)).ToListAsync(ct);
        }
        var applicable = lines.Where(line => line.PerformedAt is DateTime date && BusinessDate(date) <= through)
            .OrderBy(line => line.Id).ToArray();
        return (new(month, period.VolumePeriodId, locked is null ? null : period.Revision, through, applicable), issues);
    }

    private async Task<ContractExitBasis> Financial(ContractExitCase request,
        (PeriodBasis Data, List<string> Issues) volume, CancellationToken ct)
    {
        var (period, _) = volume;
        var cutoff = StopDate(request);
        var month = cutoff.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var issues = new List<string>();
        if (ContractCalendar.Today(clock) < cutoff) issues.Add("Sản lượng đến ngày ngừng dịch vụ chưa được chốt.");
        var allPeriods = await db.Set<VolumePeriod>().AsNoTracking()
            .Where(p => p.ContractId == request.ContractId && string.Compare(p.BillingPeriod, month) <= 0)
            .OrderBy(p => p.BillingPeriod).ToListAsync(ct);
        var allLines = new List<VolumeBasisLine>();
        var linePeriods = new Dictionary<Guid, Guid>();
        foreach (var item in allPeriods)
        {
            var savedSnapshot = item.Status == VolumeStatus.Locked
                ? await db.Set<VolumePeriodVersion>().AsNoTracking()
                    .Where(v => v.VolumePeriodId == item.VolumePeriodId && v.Revision == item.Revision)
                    .Select(v => v.Snapshot).SingleOrDefaultAsync(ct) : null;
            if (savedSnapshot is null)
            {
                if (!await db.Set<VolumeLine>().AnyAsync(l => l.VolumePeriodId == item.VolumePeriodId, ct)) continue;
                issues.Add($"Kỳ {item.BillingPeriod} chưa có bản khóa hợp lệ; chưa thể tính đủ tiền.");
                continue;
            }
            using var snapshot = JsonDocument.Parse(savedSnapshot);
            var saved = snapshot.RootElement.GetProperty("lines").Deserialize<OutputListItem[]>(Json) ?? [];
            foreach (var line in saved)
            {
                if (line.PerformedAt is not DateTime performed)
                {
                    issues.Add($"Kỳ {item.BillingPeriod} có dòng thiếu ngày phát sinh.");
                    continue;
                }
                if (BusinessDate(performed) > cutoff) continue;
                if (!linePeriods.TryAdd(line.Id, item.VolumePeriodId))
                {
                    issues.Add($"Sản lượng {line.Id} xuất hiện ở nhiều bản khóa; cần đối soát trước khi tính tiền.");
                    continue;
                }
                allLines.Add(new(line.Id, line.ServiceId, line.Service, line.AreaId, line.AreaName, line.Quantity, line.Unit, line.PerformedAt));
            }
        }
        if (allPeriods.Count == 0) issues.Add("Chưa có kỳ sản lượng để tính tiền tự động.");
        var statements = await db.Set<PaymentStatement>().AsNoTracking()
            .Where(p => p.ContractId == request.ContractId && p.Status != PaymentStatus.Cancelled && p.Status != PaymentStatus.Rejected)
            .OrderBy(p => p.StatementId).Select(p => new { p.StatementId, p.BillingPeriod, p.Status, p.TotalAmount, p.OriginalStatementId })
            .ToListAsync(ct);
        var lineIds = allLines.Select(l => l.Id).ToArray();
        // Lines on a statement still in progress are not auto-charged; the statement itself is classified instead.
        var statementIds = statements.Select(s => s.StatementId).ToArray();
        var billed = await db.Set<PaymentStatementLine>().AsNoTracking()
            .Where(l => lineIds.Contains(l.VolumeLineId) && statementIds.Contains(l.StatementId))
            .OrderBy(l => l.LineId).Select(l => new { l.VolumeLineId, l.StatementId, l.Quantity, l.UnitPrice, l.Amount }).ToListAsync(ct);
        var prices = await (from line in db.Set<PriceListLine>().AsNoTracking()
                            join price in db.Set<PriceList>().AsNoTracking() on line.PriceListId equals price.PriceListId
                            where line.ContractId == request.ContractId && line.AppliedFrom != null &&
                                (price.Status == PriceListStatus.Effective || price.Status == PriceListStatus.Superseded || price.Status == PriceListStatus.Expired)
                            select new { line.LineId, line.ServiceId, line.AreaId, line.Unit, line.UnitPrice,
                                line.TaxRate, From = line.AppliedFrom!.Value, To = line.AppliedTo ?? price.EffectiveTo })
            .ToListAsync(ct);
        var lines = new List<FinancialLine>();
        foreach (var line in allLines)
        {
            var date = BusinessDate(line.PerformedAt!.Value);
            // A line for the exact area wins over the line that prices the service everywhere.
            var matches = prices.Where(p => p.ServiceId == line.ServiceId && (p.AreaId == null || p.AreaId == line.AreaId) && p.Unit == line.Unit &&
                p.From <= date && date <= p.To).GroupBy(p => p.AreaId == line.AreaId).OrderByDescending(g => g.Key).FirstOrDefault()?.Take(2).ToArray() ?? [];
            var billedLines = billed.Where(b => b.VolumeLineId == line.Id).ToArray();
            var alreadyBilled = billedLines.Length > 0;
            if (billedLines.Length > 1 || billedLines.Any(b => b.Quantity != line.Quantity))
                issues.Add($"Cần đối soát bảng thanh toán cho sản lượng {line.Id}.");
            var price = matches.Length == 1 ? matches[0] : null;
            if (price is null && !alreadyBilled) issues.Add($"Chưa xác định được một đơn giá áp dụng cho {line.Service} ngày {date:dd/MM/yyyy}.");
            decimal? subtotal = price is null ? null : Round(line.Quantity * price.UnitPrice);
            decimal? tax = price is null ? null : Round(subtotal!.Value * price.TaxRate / 100);
            lines.Add(new(line, price?.LineId, price?.UnitPrice, price?.TaxRate, subtotal, tax, subtotal + tax, alreadyBilled));
        }
        var complete = issues.Count == 0;
        var unbilled = lines.Where(l => !l.AlreadyBilled).ToArray();
        return Basis(new
        {
            period.BillingPeriod, period.LockedRevision, lines,
            statements = statements.Select(p => new { p.StatementId, p.BillingPeriod, status = p.Status.ToString(), p.TotalAmount, p.OriginalStatementId }).ToArray(),
            billed,
            unbilledPeriodIds = unbilled.Select(line => linePeriods[line.Volume.Id]).Distinct().ToArray(),
            unbilledSubtotal = complete ? unbilled.Sum(l => l.Subtotal) : null,
            unbilledTax = complete ? unbilled.Sum(l => l.Tax) : null,
            unbilledTotal = complete ? unbilled.Sum(l => l.Total) : null,
            debtAvailable = false,
            confirmations = Confirmations(request)
        }, issues);
    }

    private static DateOnly StopDate(ContractExitCase request)
    {
        var result = request.Tasks.SingleOrDefault(task => task.Stage == "operations")?.Result;
        if (result is not null)
        {
            using var document = JsonDocument.Parse(result);
            if (document.RootElement.TryGetProperty("stopServiceOn", out var stop) &&
                DateOnly.TryParse(stop.GetString(), out var date) && date <= request.EffectiveOn) return date;
        }
        return request.EffectiveOn;
    }

    private static object Confirmations(ContractExitCase request) => request.Tasks
        .Where(t => t.Stage is "legal" or "operations").OrderBy(t => t.Stage)
        .Select(t => new
        {
            t.Stage, t.Status, t.Note, t.ConfirmedAt, t.SourceVersion,
            Result = t.Result is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(t.Result, Json)
        }).ToArray();

    private static ContractExitBasis Basis(object data, IReadOnlyList<string> issues)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { data, issues }, Json)));
        return new(fingerprint, issues.Count == 0, issues, data);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static DateOnly BusinessDate(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(7));

    private sealed record PeriodBasis(string BillingPeriod, Guid? PeriodId, int? LockedRevision, DateOnly Through, IReadOnlyList<VolumeBasisLine> Lines);
    private sealed record VolumeBasisLine(Guid Id, Guid ServiceId, string Service, Guid? AreaId, string? AreaName, decimal Quantity, string? Unit, DateTime? PerformedAt);
    private sealed record FinancialLine(VolumeBasisLine Volume, Guid? PriceLineId, decimal? UnitPrice, decimal? TaxRate,
        decimal? Subtotal, decimal? Tax, decimal? Total, bool AlreadyBilled);
}
