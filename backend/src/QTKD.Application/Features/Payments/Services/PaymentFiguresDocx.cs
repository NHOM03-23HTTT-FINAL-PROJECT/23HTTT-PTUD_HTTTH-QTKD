using System.Text;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Application.Features.Payments;

/// <summary>The statement figures as a Word document the customer can check, tick and sign.</summary>
internal static class PaymentFiguresDocx
{
    public static byte[] Build(PaymentStatementRecord record, string exportedAt)
    {
        var s = record.Statement;
        var body = new StringBuilder();
        body.Append(PriceDocx.Text("ABC LOGISTICS", bold: true, size: 30, color: "1D4ED8", after: 0));
        body.Append(PriceDocx.Text("Công ty Cổ phần Logistics ABC · Phòng Kế toán", size: 18, color: "475569", after: 240));
        body.Append(PriceDocx.Text("SỐ LIỆU THANH TOÁN ĐỀ NGHỊ XÁC NHẬN", bold: true, size: 36, align: "center", after: 60));
        body.Append(PriceDocx.Text($"Số: {s.Code}", size: 19, align: "center", color: "475569", after: 240));

        int[] info = [2300, 7338];
        string Info(string label, string value) => PriceDocx.Row(PriceDocx.Cell(info[0], PriceDocx.Text(label, bold: true, after: 0), "F1F5F9"), PriceDocx.Cell(info[1], PriceDocx.Text(value, after: 0)));
        body.Append(PriceDocx.Table(info, [
            Info("Khách hàng", s.CustomerNameSnapshot),
            Info("Mã số thuế", s.TaxCodeSnapshot),
            Info("Địa chỉ", s.AddressSnapshot),
            Info("Đại diện khách hàng", s.RepresentativeSnapshot),
            Info("Hợp đồng", record.ContractCode),
            Info("Kỳ thanh toán", PaymentService.PeriodLabel(s.BillingPeriod)),
            Info("Phiên bản sản lượng", $"v{s.VolumeRevision}"),
            Info("Bảng giá áp dụng", $"{record.PriceListCode} · phiên bản {record.PriceListVersionNo} · hiệu lực từ {record.PriceListFrom:dd/MM/yyyy}")]));

        body.Append(PriceDocx.Text("I. SỐ LIỆU THANH TOÁN", bold: true, size: 23, before: 280, after: 100));
        int[] w = [430, 1600, 950, 620, 1100, 1190, 1250, 900, 1598];
        string Head(int i, string t, string align = "left") => PriceDocx.Cell(w[i], PriceDocx.Text(t, bold: true, size: 19, align: align, color: "FFFFFF", after: 0), "1E3A8A");
        var rows = new List<string>
        {
            PriceDocx.Row(Head(0, "STT", "center"), Head(1, "Dịch vụ"), Head(2, "Khu vực"), Head(3, "ĐVT"), Head(4, "Sản lượng tính phí", "right"),
                Head(5, "Đơn giá (₫)", "right"), Head(6, "Thành tiền (₫)", "right"),
                Head(7, "Thuế suất", "right"), Head(8, "Tiền thuế (₫)", "right"))
        };
        for (var i = 0; i < record.Lines.Count; i++)
        {
            var l = record.Lines[i];
            var fill = i % 2 == 1 ? "F8FAFC" : null;
            string C(int c, string t, string align = "left") => PriceDocx.Cell(w[c], PriceDocx.Text(t, size: 19, align: align, after: 0), fill);
            rows.Add(PriceDocx.Row(C(0, (i + 1).ToString(), "center"), C(1, l.ServiceName), C(2, l.AreaCode ?? "—"), C(3, l.Unit),
                C(4, PaymentService.FigureNumber(l.Line.Quantity), "right"), C(5, PaymentService.FigureMoney(l.Line.UnitPrice), "right"),
                C(6, PaymentService.FigureMoney(l.Line.Amount), "right"), C(7, $"{PaymentService.FigureNumber(l.TaxRate)}%", "right"),
                C(8, PaymentService.FigureMoney(PaymentService.LineTax(l.Line.Amount, l.TaxRate)), "right")));
        }
        body.Append(PriceDocx.Table(w, rows));

        int[] total = [7000, 2638];
        string Sum(string label, decimal value, bool bold = false) => PriceDocx.Row(PriceDocx.Cell(total[0], PriceDocx.Text(label, bold: bold, align: "right", after: 0)),
            PriceDocx.Cell(total[1], PriceDocx.Text($"{PaymentService.FigureMoney(value)} ₫", bold: bold, align: "right", after: 0)));
        body.Append(PriceDocx.Text("", after: 60));
        body.Append(PriceDocx.Table(total, [Sum("Cộng tiền dịch vụ", s.Subtotal), Sum("Thuế GTGT", s.TaxAmount), Sum("Tổng tiền thanh toán", s.TotalAmount, true)]));

        body.Append(PriceDocx.Text("II. XÁC NHẬN CỦA KHÁCH HÀNG", bold: true, size: 23, before: 280, after: 100));
        body.Append(PriceDocx.Text("Quý khách vui lòng đánh dấu lựa chọn, ghi nội dung chênh lệch (nếu có), ký tên và gửi lại cho ABC Logistics.", size: 19, color: "475569", after: 100));
        int[] resp = [4819, 4819];
        body.Append(PriceDocx.Table(resp, [
            PriceDocx.Row(PriceDocx.Cell(resp[0], PriceDocx.Text("☐  ĐỒNG Ý với số liệu thanh toán", bold: true, after: 0)),
                PriceDocx.Cell(resp[1], PriceDocx.Text("☐  KHÔNG ĐỒNG Ý", bold: true, after: 0))),
            PriceDocx.Row(PriceDocx.Cell(PriceDocx.PageWidth, PriceDocx.Text("Nội dung chênh lệch / đề nghị điều chỉnh:", bold: true, size: 19, after: 700), span: 2)),
            PriceDocx.Row(PriceDocx.Cell(resp[0], PriceDocx.Text("Ngày phản hồi: ____ / ____ / ________", size: 19, after: 0, before: 60)),
                PriceDocx.Cell(resp[1], PriceDocx.Text("Người đại diện (ký, ghi rõ họ tên, đóng dấu):", size: 19, after: 900, before: 60)))]));

        body.Append(PriceDocx.Text($"{s.Code} · xuất lúc {exportedAt}", size: 16, color: "94A3B8", align: "center", before: 240, after: 0));
        return PriceDocx.Package(body.ToString());
    }
}
