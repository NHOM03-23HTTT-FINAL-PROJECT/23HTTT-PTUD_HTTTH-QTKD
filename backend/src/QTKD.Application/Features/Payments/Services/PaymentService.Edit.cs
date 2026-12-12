using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

public sealed partial class PaymentService
{
    private static readonly PaymentStatus[] Editable = [PaymentStatus.Draft, PaymentStatus.Calculated, PaymentStatus.Reconciled, PaymentStatus.Revision];

    public async Task<PaymentEditView> EditView(Actor actor, string code, CancellationToken ct)
    {
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        Creator(actor, record.Statement);
        var source = await Load(record.Statement.ContractId, record.Statement.BillingPeriod, false, ct);
        var view = Edit(record, source, await repository.ReconciliationAsync(record.Statement.StatementId, false, ct)).View;
        if (record.Statement.Status != PaymentStatus.Revision
            || await repository.ApprovedRevisionAsync(record.Statement.StatementId, ct) is not { } approved) return view;
        return view with { Reasons = [$"Yêu cầu chỉnh sửa đã được Giám đốc duyệt: {approved}", .. view.Reasons] };
    }

    public async Task<PaymentDetail> SaveEdit(Actor actor, string code, PaymentEditSave request, CancellationToken ct)
    {
        await repository.WriteAsync(async () =>
        {
            var (record, source, current, edit) = await LoadEdit(actor, code, request.Token, ct);
            var s = record.Statement;
            if (edit.View.Blocker is { } blocker) throw new BusinessException("PAYMENT_NOT_EDITABLE", 409, new { message = blocker });
            if (!edit.View.HasChanges && s.Status != PaymentStatus.Revision)
                throw new BusinessException("NO_CHANGES", 409, new { message = "Số liệu đã khớp dữ liệu nguồn hiện hành; không có nội dung cần lưu." });

            var before = Snapshot(s, record.Lines.Select(l => l.Line));
            var (lines, subtotal, tax) = Priced(source, s.StatementId);
            await repository.ReplaceLinesAsync(s.StatementId, lines, ct);
            s.VolumeRevision = source.Period!.LockedRevision!.Value;
            s.PriceListId = LatestPriceList(source);
            s.Subtotal = subtotal;
            s.TaxAmount = tax;
            s.TotalAmount = subtotal + tax;
            var status = s.Status;
            s.Status = PaymentStatus.Draft;
            if (current is not null) repository.RemoveReconciliation(current.Row);
            repository.AddHistory(s.StatementId, actor.Id, "PAYMENT_EDIT", status, PaymentStatus.Draft, before, Snapshot(s, lines), edit.Change?.Message);
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await Get(actor, code, ct);
    }

    public async Task<PaymentDetail> KeepSource(Actor actor, string code, PaymentSourceKeep request, CancellationToken ct)
    {
        var basis = Required(request.Basis, "basis", "Vui lòng nhập căn cứ kết luận không cần điều chỉnh.");
        await repository.WriteAsync(async () =>
        {
            var (record, source, current, edit) = await LoadEdit(actor, code, request.Token, ct);
            var s = record.Statement;
            if (s.Status is PaymentStatus.Rejected or PaymentStatus.Cancelled)
                throw new BusinessException("PAYMENT_NOT_EDITABLE", 409, new { message = "Bảng thanh toán đã Bị từ chối hoặc Đã hủy." });
            if (edit.Change is null)
                throw new BusinessException("NO_SOURCE_CHANGE", 409, new { message = "Dữ liệu nguồn của bảng không thay đổi." });
            if (edit.Change.PeriodUnlocked) throw new BusinessException("PERIOD_UNLOCKED", 409, new { message = edit.Change.Message });
            if (!edit.View.NoAmountChange)
                throw new BusinessException("AMOUNT_CHANGED", 409, new
                {
                    message = "Thay đổi dữ liệu nguồn làm thay đổi số tiền. Không thể kết luận không cần điều chỉnh; hãy cập nhật theo dữ liệu mới.",
                });

            var lines = record.Lines.Select(l => l.Line).ToList();
            var before = Snapshot(s, lines);
            var revision = source.Period!.LockedRevision!.Value;
            if (current?.Row is { VolumeRevision: { } confirmed } row && confirmed == s.VolumeRevision) row.VolumeRevision = revision;
            s.VolumeRevision = revision;
            repository.AddHistory(s.StatementId, actor.Id, "PAYMENT_SOURCE_KEEP", s.Status, s.Status, before, Snapshot(s, lines),
                $"{edit.Change.Message} Căn cứ: {basis}");
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await Get(actor, code, ct);
    }

    private static void Creator(Actor actor, PaymentStatement statement)
    {
        if (statement.CreatedBy != actor.Id)
            throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người lập bảng thanh toán được chỉnh sửa bảng này." });
    }

    private async Task<(PaymentStatementRecord, PaymentSource, PaymentReconciliationRecord?, EditState)> LoadEdit(Actor actor, string code, string? token,
        CancellationToken ct)
    {
        var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        Creator(actor, record.Statement);
        var source = await Load(record.Statement.ContractId, record.Statement.BillingPeriod, true, ct);
        var current = await repository.ReconciliationAsync(record.Statement.StatementId, true, ct);
        var edit = Edit(record, source, current);
        if (edit.View.Token != token)
            throw new BusinessException("PAYMENT_CHANGED", 409, new
            {
                message = "Bảng thanh toán hoặc dữ liệu nguồn vừa thay đổi. Vui lòng tải lại và kiểm tra số liệu mới nhất.",
            });
        return (record, source, current, edit);
    }

    private sealed record EditState(PaymentEditView View, PaymentSourceChange? Change);

    private static EditState Edit(PaymentStatementRecord record, PaymentSource source, PaymentReconciliationRecord? current)
    {
        var s = record.Statement;
        var change = s.Status is PaymentStatus.Rejected or PaymentStatus.Cancelled ? null : SourceChange(record, source);
        var old = record.Lines.ToDictionary(l => l.Line.VolumeLineId);
        var now = source.Lines.ToDictionary(l => l.VolumeLineId);
        var lines = record.Lines.Select(l => (l.Line.VolumeLineId, l.ServiceName, l.AreaCode, l.Unit))
            .Concat(source.Lines.Where(l => !old.ContainsKey(l.VolumeLineId)).Select(l => (l.VolumeLineId, l.ServiceName, l.AreaCode, l.Unit)))
            .OrderBy(l => l.ServiceName).ThenBy(l => l.AreaCode)
            .Select(l =>
            {
                var wasRecord = old.GetValueOrDefault(l.VolumeLineId);
                var was = wasRecord?.Line;
                var next = now.GetValueOrDefault(l.VolumeLineId);
                decimal? amount = next?.Price is { } p ? Amount(next.Quantity, p.UnitPrice) : null;
                var changed = was is null || next is null || was.Quantity != next.Quantity || was.UnitPrice != next.Price?.UnitPrice
                    || wasRecord!.TaxRate != next.Price?.TaxRate;
                return new PaymentEditLine(l.VolumeLineId, l.ServiceName, l.AreaCode, next?.Unit ?? l.Unit, was?.Quantity, next?.Quantity, was?.UnitPrice,
                    next?.Price?.UnitPrice, was?.Amount, amount, wasRecord?.TaxRate, next?.Price?.TaxRate,
                    was is null ? null : LineTax(was.Amount, wasRecord!.TaxRate),
                    amount is { } a && next?.Price is { } np ? LineTax(a, np.TaxRate) : null, changed);
            }).ToList();

        var unlocked = source.Period is not { Status: VolumeStatus.Locked, LockedRevision: not null };
        var unpriced = source.Lines.Where(l => l.Price is null).Select(LineLabel).ToList();
        var blocker = s.Status is PaymentStatus.Rejected or PaymentStatus.Cancelled
                ? "Bảng thanh toán đã Bị từ chối hoặc Đã hủy nên không thể chỉnh sửa. Nếu vẫn cần thu phí, hãy lập bảng thanh toán mới."
            : !Editable.Contains(s.Status)
                ? "Bảng đã trình duyệt nên không được sửa trực tiếp. Hãy lập yêu cầu chỉnh sửa để Giám đốc xem xét."
            : unlocked ? $"Kỳ sản lượng {PeriodLabel(s.BillingPeriod)} đang mở khóa để điều chỉnh. Vui lòng chờ kỳ được khóa lại."
            : source.Lines.Count == 0 ? "Sản lượng đã khóa của kỳ không có dòng nào để tính phí."
            : unpriced.Count > 0 ? $"Có dịch vụ chưa có đơn giá: {string.Join("; ", unpriced)}. Cần Nhân viên Kinh doanh lập bảng giá cập nhật."
            : null;

        decimal? subtotal = null, tax = null;
        if (!unlocked && unpriced.Count == 0)
        {
            var priced = Priced(source, s.StatementId);
            (subtotal, tax) = (priced.Subtotal, priced.Tax);
        }
        var hasChanges = lines.Any(l => l.Changed) || !unlocked && source.Period!.LockedRevision != s.VolumeRevision;
        var sameAmounts = subtotal is not null && lines.All(l => l.OldAmount is not null && l.OldAmount == l.NewAmount)
            && subtotal == s.Subtotal && tax == s.TaxAmount;

        var row = current?.Row;
        var reasons = new List<string>();
        if (change is not null) reasons.Add(change.Message);
        if (row is { VolumeStatus: "Discrepancy" })
            reasons.Add($"Phòng Khai thác báo sai lệch sản lượng{(current!.ActorName is null ? "" : $" ({current.ActorName})")}: {row.DiscrepancyNote}");
        if (row?.PriceMismatchAt is not null) reasons.Add($"Đơn giá không khớp: {row.PriceMismatchNote}");
        if (row?.CustomerResult == CustomerResult.Disagreed) reasons.Add($"Khách hàng chưa đồng ý số liệu: {row.CustomerFeedback}");

        var view = new PaymentEditView(s.Code, s.Status.ToString(), record.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod, reasons,
            s.VolumeRevision, unlocked ? null : source.Period!.LockedRevision, $"{record.PriceListCode} · phiên bản {record.PriceListVersionNo}",
            PriceListLabel(source.Lines), lines, s.Subtotal, s.TaxAmount, s.TotalAmount, subtotal, tax, subtotal + tax,
            hasChanges, change is { PeriodUnlocked: false } && sameAmounts, blocker, EditToken(record, source));
        return new EditState(view, change);
    }

    /// <summary>Changes whenever the statement or its source data changes, so a stale screen cannot overwrite newer data.</summary>
    private static string EditToken(PaymentStatementRecord record, PaymentSource source)
    {
        var s = record.Statement;
        var lines = string.Join(";", record.Lines.OrderBy(l => l.Line.VolumeLineId).Select(l => $"{l.Line.VolumeLineId:N}:{l.Line.Quantity}:{l.Line.UnitPrice}"));
        return Hash($"{s.Status}|{s.VolumeRevision}|{lines}|{source.Period?.Status}|{Token(source.Period?.LockedRevision ?? 0, source.Lines)}");
    }

    private static string Snapshot(PaymentStatement s, IEnumerable<PaymentStatementLine> lines) => JsonSerializer.Serialize(new
    {
        volumeRevision = s.VolumeRevision, priceListId = s.PriceListId, subtotal = s.Subtotal, tax = s.TaxAmount, total = s.TotalAmount,
        lines = lines.Select(l => new { volumeLineId = l.VolumeLineId, quantity = l.Quantity, unitPrice = l.UnitPrice, amount = l.Amount }),
    });
}
