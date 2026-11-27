using System.Net;
using System.Text.Json;
using QTKD.Application.Features.Signatures;

namespace QTKD.Api.Controllers.Signatures;

internal static class SigningWhiteboard
{
    public static string Unavailable(bool expired) => """
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Không thể mở trang ký – QTKD</title><style>
body{margin:0;background:#f8fafc;color:#0f172a;font:16px/1.5 Inter,system-ui,'Segoe UI',sans-serif}main{box-sizing:border-box;max-width:880px;margin:32px auto;padding:24px;background:#fff;border:1px solid #e2e8f0;border-radius:12px}h1{font-size:24px;margin:0 0 16px}p{color:#475569}@media(max-width:600px){main{margin:0;padding:16px;border-radius:0}h1{font-size:20px}}
</style></head><body><main><h1>Không thể mở trang ký</h1>
""" + (expired ? "<p>Liên kết ký đã hết hạn.</p>" : "<p>Liên kết ký không còn khả dụng hoặc hồ sơ đã kết thúc.</p>") +
        "<p>Vui lòng liên hệ người phụ trách hợp đồng để kiểm tra hoặc nhận liên kết phù hợp.</p></main></body></html>";
    // A single standalone signing surface; no app shell or login is available to external customers.
    public static string Render(PublicSigningView view)
    {
        static string E(string value) => WebUtility.HtmlEncode(value);
        var content = SigningDocumentHtml.RenderSnapshot(view.Snapshot);
        return $$$$"""
<!doctype html>
<html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Ký hồ sơ {{{{E(view.Code)}}}} – QTKD</title>
<style>
:root{--accent:#3b82f6;--accent-strong:#1d4ed8;--text-primary:#0f172a;--text-secondary:#475569;--bg-surface:#fff;--bg-subtle:#eef2f7;--border-default:#e2e8f0;--status-danger:#dc2626;--status-ok:#15803d;--font-sans:Inter,system-ui,'Segoe UI',sans-serif}
*{box-sizing:border-box}body{margin:0;background:var(--bg-subtle);color:var(--text-primary);font:16px/1.5 var(--font-sans)}
.bar{position:sticky;top:0;z-index:1;background:var(--bg-surface);border-bottom:1px solid var(--border-default)}.bar-in{max-width:880px;margin:0 auto;padding:12px 16px;display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap}
.bar h1{font-size:18px;margin:0}.bar p{margin:0;color:var(--text-secondary);font-size:14px}.chip{display:inline-block;padding:2px 10px;border-radius:999px;background:#dbeafe;color:var(--accent-strong);font-size:13px;font-weight:600}
main{max-width:880px;margin:24px auto;padding:0 16px}.note{background:#fffbeb;border:1px solid #fde68a;color:#78350f;border-radius:8px;padding:10px 14px;margin:0 0 16px;font-size:14px}
{{{{SigningDocumentHtml.Styles}}}}
.panel{margin-top:24px;background:var(--bg-surface);border:1px solid var(--border-default);border-radius:12px;padding:20px}.panel h2{font-size:18px;margin:0 0 4px}.panel p{color:var(--text-secondary);margin:4px 0}
canvas{width:100%;height:220px;margin-top:12px;border:2px dashed #94a3b8;border-radius:8px;touch-action:none;background:var(--bg-surface)}button{font:inherit;min-height:44px;padding:8px 20px;border:1px solid var(--border-default);border-radius:8px;background:var(--bg-surface);cursor:pointer}button[type=submit]{background:var(--accent-strong);border-color:var(--accent-strong);color:white;font-weight:600}button:disabled{opacity:.5;cursor:default}button:focus-visible,canvas:focus-visible{outline:3px solid var(--accent);outline-offset:3px}.actions{display:flex;gap:8px;margin-top:16px;flex-wrap:wrap}#message{min-height:24px}#message[data-error=true]{color:var(--status-danger)}
@media(max-width:600px){main{margin:16px auto;padding:0 8px}.panel{padding:16px}}
</style></head><body>
<header class="bar"><div class="bar-in"><div><h1>Ký hồ sơ {{{{E(view.Code)}}}}</h1><p>{{{{E(view.Title)}}}}</p></div>
<div><span class="chip">{{{{(view.Party == "customer" ? "Bên B – Khách hàng" : "Bên A – Doanh nghiệp")}}}}</span><p>Người ký: <strong>{{{{E(view.SignerName)}}}}</strong> · Hạn ký: {{{{view.ExpiresAt.AddHours(7):dd/MM/yyyy HH:mm}}}} (giờ Việt Nam)</p></div></div></header>
<main>
<p class="note">Vui lòng đọc kỹ toàn bộ văn bản trước khi ký. Đây là ký mô phỏng trên bảng trắng; khách hàng ký trước, doanh nghiệp ký sau.</p>
{{{{content}}}}
<section class="panel">
<form id="sign-form"><h2 id="canvas-label">Chữ ký của {{{{(view.Party == "customer" ? "Bên B" : "Bên A")}}}}</h2>
<p id="canvas-help">Chạm hoặc vẽ bằng chuột để tạo nét ký. Dùng bàn phím: phím cách hoặc phím mũi tên để tạo nét. Chọn Xác nhận ký khi bạn đã sẵn sàng.</p>
<canvas id="canvas" width="1200" height="360" tabindex="0" role="img" aria-label="Bảng trắng chữ ký" aria-describedby="canvas-help">Trình duyệt cần hỗ trợ canvas để ký.</canvas>
<div class="actions"><button type="submit" id="submit" disabled>Xác nhận ký</button></div>
<p id="message" role="status" aria-live="polite">{{{{(view.AlreadySigned ? "Đã ghi nhận chữ ký của bạn." : view.CanSign ? "Tạo nét trên bảng, sau đó chọn Xác nhận ký để lưu." : "Hiện chưa thể ký. Doanh nghiệp cần chờ khách hàng ký trước hoặc phiên đã đóng.")}}}}</p></form>
</section></main><script>
const enabled={{{{(view.CanSign && !view.AlreadySigned ? "true" : "false")}}}};
const canvas=document.getElementById('canvas'),ctx=canvas.getContext('2d'),submit=document.getElementById('submit'),message=document.getElementById('message');
let down=false,marked=false,sending=false,completed=false,x=100,y=180;
ctx.lineWidth=4;ctx.lineCap='round';ctx.strokeStyle='#0f172a';
function point(event){const r=canvas.getBoundingClientRect();return [(event.clientX-r.left)*canvas.width/r.width,(event.clientY-r.top)*canvas.height/r.height]}
function mark(a,b){ctx.lineTo(a,b);ctx.stroke();marked=true;submit.disabled=!enabled||sending||completed||!marked}
canvas.addEventListener('pointerdown',event=>{if(!enabled||sending||completed)return;event.preventDefault();canvas.setPointerCapture(event.pointerId);down=true;const p=point(event);ctx.beginPath();ctx.moveTo(p[0],p[1]);mark(p[0]+1,p[1]+1)});
canvas.addEventListener('pointermove',event=>{if(down&&!sending&&!completed){const p=point(event);mark(p[0],p[1])}});
canvas.addEventListener('pointerup',()=>{down=false});canvas.addEventListener('pointercancel',()=>{down=false});
canvas.addEventListener('keydown',event=>{if(!enabled||sending||completed)return;const directions={ArrowLeft:[-10,0],ArrowRight:[10,0],ArrowUp:[0,-10],ArrowDown:[0,10],Space:[1,1]};const d=directions[event.code];if(!d)return;event.preventDefault();ctx.beginPath();ctx.moveTo(x,y);x=Math.max(4,Math.min(canvas.width-4,x+d[0]));y=Math.max(4,Math.min(canvas.height-4,y+d[1]));mark(x,y)});
async function save(){if(!enabled||sending||completed||!marked)return;sending=true;down=false;submit.disabled=true;message.textContent='Đang lưu chữ ký…';message.dataset.error='false';try{const response=await fetch(location.pathname.replace(/\/$/,'')+'/sign',{method:'POST',headers:{'Content-Type':'application/json','X-QTKD-Signing':'1'},body:JSON.stringify({canvas:canvas.toDataURL('image/png')})});const data=await response.json();if(!response.ok)throw new Error(data.code||'SYSTEM_ERROR');completed=true;message.textContent='Đã ghi nhận chữ ký. Bạn có thể đóng trang này.';canvas.style.pointerEvents='none';canvas.setAttribute('aria-disabled','true')}catch(error){message.dataset.error='true';message.textContent='Không thể lưu chữ ký. Phiên có thể đã đóng hoặc hết hạn. Chọn Xác nhận ký để thử lại hoặc liên hệ người phụ trách.';sending=false;submit.disabled=false}}
document.getElementById('sign-form').addEventListener('submit',event=>{event.preventDefault();save()});
</script></body></html>
""";
    }

}
