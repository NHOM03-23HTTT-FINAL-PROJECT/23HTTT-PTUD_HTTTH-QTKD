using System.Globalization;
using System.Net;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

internal static class PriceResponsePage
{
    internal static string Shell(string title, string body) => $$$"""
        <!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{{title}}} – QTKD</title><style>
        body{margin:0;background:#eef2f7;color:#0f172a;font:16px/1.5 Inter,system-ui,'Segoe UI',sans-serif}
        main{box-sizing:border-box;max-width:960px;margin:24px auto;padding:24px;background:#fff;border:1px solid #e2e8f0;border-radius:12px}
        h1{font-size:22px;margin:0 0 8px}p{color:#475569}h2{font-size:18px;margin:0 0 4px}
        .info{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:12px 24px;margin:16px 0 20px;padding:14px 16px;background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px}
        .info div{min-width:0}.info dt{font-size:12px;color:#64748b}.info dd{margin:2px 0 0;font-weight:500;overflow-wrap:anywhere}.info .wide{grid-column:1/-1}
        .wrap{overflow-x:auto;border:1px solid #e2e8f0;border-radius:8px}table{width:100%;min-width:720px;border-collapse:collapse;font-size:14px}
        th,td{padding:10px 12px;border-bottom:1px solid #e2e8f0;text-align:left;vertical-align:top}th{background:#f1f5f9;color:#334155;font-size:13px;white-space:nowrap}
        .n{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}tbody tr:last-child td{border-bottom:1px solid #cbd5e1}
        tfoot td,tfoot th{border-bottom:0;background:#f8fafc}tfoot tr:last-child th{font-size:16px;border-top:2px solid #0f172a;background:#fff}
        .answer{margin-top:24px;padding-top:20px;border-top:1px solid #e2e8f0}#choice{display:flex;flex-wrap:wrap;gap:12px}#choice button{margin:12px 0 0}
        button{font:inherit;min-height:44px;padding:8px 20px;border:1px solid #e2e8f0;border-radius:8px;background:#fff;cursor:pointer;margin:12px 8px 0 0}
        .ok{background:#15803d;border-color:#15803d;color:#fff}.no{background:#dc2626;border-color:#dc2626;color:#fff}
        textarea{box-sizing:border-box;width:100%;min-height:96px;font:inherit;padding:8px;border:1px solid #cbd5e1;border-radius:8px}
        [hidden]{display:none}@media(max-width:600px){main{margin:0;padding:16px;border-radius:0}}
        dialog{box-sizing:border-box;width:min(440px,calc(100% - 32px));padding:24px;border:0;border-radius:12px;box-shadow:0 20px 48px rgba(15,23,42,.25)}
        dialog::backdrop{background:rgba(15,23,42,.45)}dialog h2{font-size:18px;margin:0 0 8px}dialog p{margin:0}
        .actions{display:flex;justify-content:flex-end;flex-wrap:wrap}
        </style></head><body><main>{{{body}}}</main></body></html>
        """;

    /// <summary>The Đồng ý / Không đồng ý controls of an answer page; the POST carries header as its CSRF marker.</summary>
    internal static string Answer(string header, string confirmText) => """
        <section class="answer"><h2>Ý kiến của Quý khách</h2>
        <div id="choice"><button class="ok" id="agree">Đồng ý</button><button id="disagree">Không đồng ý</button></div>
        <div id="why" hidden><label for="reason">Lý do không đồng ý (bắt buộc)</label><textarea id="reason" maxlength="2000"></textarea>
        <button class="no" id="confirm">Gửi phản hồi không đồng ý</button><button id="back">Quay lại</button></div>
        <p id="message" role="status"></p>
        <dialog id="ask" aria-labelledby="ask-title"><h2 id="ask-title">Xác nhận đồng ý</h2><p>@@CONFIRM@@</p>
        <div class="actions"><button id="cancel">Quay lại</button><button class="ok" id="yes">Xác nhận đồng ý</button></div></dialog>
        <script>
        const $=id=>document.getElementById(id);
        async function send(result,reason){
          document.querySelectorAll('button').forEach(b=>b.disabled=true);
          try{
            const r=await fetch(location.pathname,{method:'POST',headers:{'Content-Type':'application/json','@@HEADER@@':'1'},body:JSON.stringify({result,reason})});
            if(!r.ok)throw new Error();
            location.reload();
          }catch{
            $('message').textContent='Chưa gửi được phản hồi. Vui lòng tải lại trang và thử lại.';
            document.querySelectorAll('button').forEach(b=>b.disabled=false);
          }
        }
        $('agree').onclick=()=>$('ask').showModal();
        $('cancel').onclick=()=>$('ask').close();
        $('yes').onclick=()=>{$('ask').close();send('Agreed',null)};
        $('disagree').onclick=()=>{$('why').hidden=false;$('choice').hidden=true;$('reason').focus()};
        $('back').onclick=()=>{$('why').hidden=true;$('choice').hidden=false};
        $('confirm').onclick=()=>{const v=$('reason').value.trim();if(!v){$('message').textContent='Vui lòng nhập lý do.';return}send('Disagreed',v)};
        </script></section>
        """.Replace("@@HEADER@@", header).Replace("@@CONFIRM@@", confirmText);

    public static string Unavailable() => Shell("Liên kết không khả dụng",
        "<h1>Liên kết không còn khả dụng</h1><p>Liên kết đã hết hạn hoặc bảng giá đã được thay đổi. Vui lòng liên hệ nhân viên kinh doanh phụ trách.</p>");

    public static string Render(PublicPriceView view)
    {
        static string E(string? v) => WebUtility.HtmlEncode(v ?? "");
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        var p = view.List;
        // Only price lists made before prices became per service still name areas.
        var byArea = p.Lines.Any(l => l.AreaName != null);
        var rows = string.Concat(p.Lines.Select(l =>
            $"<tr><td>{E(l.ServiceName)}</td>{(byArea ? $"<td>{E(l.AreaName ?? "Toàn hợp đồng")}</td>" : "")}<td>{E(l.Unit)}</td><td class=\"n\">{l.UnitPrice.ToString("#,##0.##", vi)}\u00A0₫</td><td class=\"n\">{l.TaxRate.ToString("0.##", vi)}%</td></tr>"));
        var answer = view.Result != null
            ? $"<h2>Đã ghi nhận: {(view.Result == "Agreed" ? "Đồng ý" : "Không đồng ý")}</h2>{(view.Reason == null ? "" : $"<p>Lý do: {E(view.Reason)}</p>")}"
            : Answer("X-QTKD-Price", "Xác nhận đồng ý bảng giá này?");
        return Shell($"Bảng giá {E(p.Code)}", $"""
            <h1>Bảng giá {E(p.Code)}</h1>
            <p>{E(p.CustomerName)} · Hợp đồng {E(p.ContractCode)} · Hiệu lực {p.EffectiveFrom:dd/MM/yyyy} – {p.EffectiveTo:dd/MM/yyyy}</p>
            <div class="wrap"><table><thead><tr><th>Dịch vụ</th>{(byArea ? "<th>Khu vực</th>" : "")}<th>Đơn vị</th><th class="n">Đơn giá</th><th class="n">Thuế</th></tr></thead><tbody>{rows}</tbody></table></div>
            {answer}
            """);
    }
}
