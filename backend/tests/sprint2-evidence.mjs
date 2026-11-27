import { mkdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

const sprintCases = {
  'SYS-CUS-02':['US-CUS-13','Sửa người liên hệ và hồ sơ chung'],
  'SYS-CUS-07':['US-CUS-03','Thay đổi mã số thuế'],
  'SYS-CUS-08':['US-CUS-12','Thêm người liên hệ'],
  'SYS-CUS-10':['US-CUS-14','Loại người liên hệ'],
  'SYS-CUS-11':['US-CUS-15','Đặt người liên hệ chính'],
  'SYS-PRC-04':['US-PRC-11','Gửi chính thức và áp dụng bảng giá'],
  'SYS-PRC-05':['US-PRC-13','Tạo, xác nhận và duyệt phiên bản'],
  'SYS-PRC-06':['US-PRC-14','Đối chiếu ngày hiệu lực và kỳ đã tính phí']
};
const escape = text => String(text).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const document = (heading, body) => '<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>'+escape(heading)+'</title><style>body{max-width:1060px;margin:30px auto;padding:0 20px;font:16px/1.55 system-ui;color:#142d3d;background:#f7f9fa}a{color:#075f86}header,section,figure{margin:18px 0;padding:18px;background:white;border:1px solid #d6e0e4;border-radius:8px}h1,h2{line-height:1.2}table{width:100%;border-collapse:collapse}td,th{vertical-align:top;text-align:left;border:1px solid #d6e0e4;padding:8px}img{max-width:100%;display:block;margin-top:8px}figcaption{font-weight:650}li{margin:.45em 0}</style><h1>'+escape(heading)+'</h1>'+body+'</html>';

const deliveryCases = {
  'SYS-CUS-10':['US-CUS-14','Loại người liên hệ đang là người nhận thư nháp'],
  'SYS-PRC-05':['US-PRC-13','Mở phiên bản điều chỉnh để gửi khách hàng'],
  'SYS-PRC-02':['US-PRC-13 · bước gửi và xác nhận','Gửi bản nháp qua email hoặc trao file Word'],
  'SYS-PRC-03':['Điều kiện gửi cho US-PRC-11','Gửi chính thức cho khách hàng và Kế toán'],
  'SYS-PRC-04':['US-PRC-11','Áp dụng lại sau khi đã ghi nhận đủ hai lượt gửi']
};
export function evidence(dir, delivery = false) {
  const cases = delivery ? deliveryCases : sprintCases;
  const checks = [];
  function record(uc, title, expected, observed, values) {
    checks.push({uc, title, expected, observed, values, time: new Date().toISOString()});
  }
  const actions = [];
  const requests = [];
  const backend = [];
  function trace(method, url, status, origin) {
    const path = new URL(url).pathname;
    if (path.startsWith('/api/')) requests.push({time:new Date().toISOString(),origin,method,path,status});
  }
  function serverLog(line) {
    let item;
    try { item = JSON.parse(line); } catch { return; }
    const message = item.Message || '';
    if (item.Category === 'Microsoft.AspNetCore.Hosting.Diagnostics' && /Request finished/.test(message)) {
      const state=item.State;
      if (state?.RequestMethod && state?.RequestPath && state?.StatusCode) {
        backend.push({time:new Date().toISOString(),method:state.RequestMethod,path:state.RequestPath,status:state.StatusCode});return;
      }
      const m = message.match(/Request finished \S+ (\w+) (\S+) - (\d{3})/);
      if (m) backend.push({time:new Date().toISOString(),method:m[1],path:new URL(m[2]).pathname,status:Number(m[3])});
    } else if (['Warning','Error','Critical'].includes(item.LogLevel) || /Official price email accepted/.test(message)) {
      const safe = /Official price (send failed|email)|Price application deferred|Price status notice|Price effectivity/.test(message);
      backend.push({time:new Date().toISOString(),level:item.LogLevel,category:item.Category,event:item.EventId,...(safe?{message}: {})});
    }
  }
  async function shot(page, uc, label) {
    if (!cases[uc]) throw Error('Unknown use case ' + uc);
    const n=actions.filter(a=>a.uc===uc).length+1;
    const file=String(n).padStart(3,'0')+'.png';
    await mkdir(join(dir,uc),{recursive:true});
    await page.screenshot({path:join(dir,uc,file),animations:'disabled'});
    const time = new Date().toISOString();
    const action = {uc,n,label,file,time};
    if (delivery) {
      const from = actions.at(-1)?.time ?? new Date(Date.parse(time)-1200).toISOString();
      const inWindow = r => r.time>from && r.time<=time && r.path && !r.path.includes('/auth/') && r.path!='/api/health';
      action.browser = requests.filter(r => r.origin === 'Edge' && inWindow(r));
      const paths = new Set(action.browser.map(r=>r.method+' '+r.path));
      action.backend = backend.filter(r => inWindow(r) && paths.has(r.method+' '+r.path));
    }
    actions.push(action);
  }
  async function finish(results) {
    const heading = delivery ? 'Kiểm thử lại ba lỗi gửi bảng giá · Sprint 2' : 'Kiểm thử lại Sprint 2';
    const describe = c => '<tr><td>'+escape(c.title)+'</td><td>'+escape(c.expected)+'</td><td>'+escape(c.observed)+'</td></tr>';
    const table = rows => rows.length ? '<section><h2>Đối chiếu hành vi</h2><table><thead><tr><th>Trường hợp</th><th>Theo đặc tả và đề xuất đã chốt</th><th>Kết quả kiểm tra</th></tr></thead><tbody>'+rows.map(describe).join('')+'</tbody></table></section>' : '';
    const evidenceLinks = dir => '<a href="'+dir+'api.json">API</a> · <a href="'+dir+'backend.json">Log backend</a> · <a href="'+dir+'doi-chieu.json">PostgreSQL, SMTP và kiểm tra tệp</a>';
    for (const [uc,[us,title]] of Object.entries(cases)) {
      const rows=actions.filter(a=>a.uc===uc);
      await mkdir(join(dir,uc),{recursive:true});
      const network = a => {
        if (!delivery || !a.browser?.length) return '';
        const lines = list => list.map(r => escape(r.method+' '+r.path+' → '+r.status)).join('<br>');
        return '<details><summary>API và log trong thời gian thao tác</summary><p><b>Edge</b><br>'+lines(a.browser)+'</p>'+
          (a.backend.length ? '<p><b>Backend</b><br>'+lines(a.backend)+'</p>' : '')+'</details>';
      };
      const figures=rows.map(a=>'<figure id="buoc-'+a.n+'"><figcaption>'+a.n+'. '+escape(a.label)+'</figcaption><a href="'+a.file+'"><img loading="lazy" src="'+a.file+'" alt="'+escape(a.label)+'"></a>'+network(a)+'</figure>').join('');
      await writeFile(join(dir,uc,'index.html'),document(uc+' · '+title,'<p><a href="../index.html">Toàn bộ Sprint 2</a> · '+us+' · '+rows.length+' thao tác có ảnh</p>'+(delivery ? table(checks.filter(c=>c.uc===uc))+'<p>'+evidenceLinks('../')+'</p>' : '')+figures));
    }
    const links=Object.entries(cases).map(([uc,[us,title]])=>'<li><a href="'+uc+'/index.html">'+uc+' · '+escape(title)+'</a> · '+us+' · '+actions.filter(a=>a.uc===uc).length+' ảnh</li>').join('');
    const list=results.map(s=>'<li>'+escape(s)+'</li>').join('');
    await writeFile(join(dir,'index.html'),document(heading, (delivery ? '<p>Dùng Edge để thao tác trên giao diện thật, với API .NET, PostgreSQL riêng và hộp thư SMTP thử trên máy. Phiên nhân viên đã đăng nhập là điều kiện đầu vào. Mỗi thao tác trong phạm vi UC có một ảnh chụp ngay sau thao tác. Thời gian trong tệp chứng cứ dùng UTC.</p>'+table(checks)+'<p>'+evidenceLinks('')+'</p>' : '')+'<p>Edge · API .NET · PostgreSQL 17 · SMTP thử trên máy</p><section><h2>Ảnh theo UC</h2><ul>'+links+'</ul></section><section><h2>Kết quả đối chiếu</h2><ul>'+list+'</ul><p><a href="api.json">Yêu cầu API</a> · <a href="backend.json">Nhật ký backend</a> · <a href="smtp.json">Thư SMTP nhận được</a> · <a href="nhat-ky-bang-gia.json">Nhật ký bảng giá trong PostgreSQL</a> · <a href="buoc-kiem-thu.json">Mục lục thao tác</a></p></section>'));
    if (delivery) await writeFile(join(dir,'doi-chieu.json'),JSON.stringify(checks,null,2));
    for (const [name, data] of Object.entries({'buoc-kiem-thu':actions,api:requests,backend,'ket-qua':results}))
      await writeFile(join(dir,name+'.json'),JSON.stringify(data,null,2));
  }
  return {trace,serverLog,shot,record,finish};
}
