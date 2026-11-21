import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { setTimeout as sleep } from 'node:timers/promises';

export async function testPriceLifecycle({ db, one, ids, api, call, seed, password, staffToken, mailbox, check, page, base, dir, shot }) {
  const today = new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
  const email = 'acheteur@example.invalid';
  const staff = seed.tables.user_account.find(u => u.username === 'demo.sales');
  const template = seed.tables.contract.find(c => c.contract_id === ids.contract);
  const tokens = {'demo.sales':staffToken};
  const status = async id => (await one('SELECT status FROM qtkd.price_list WHERE price_list_id=$1',[id])).status;
  function verify(r, expected = 200, label = '') {
    assert.equal(r.status, expected, label + ' ' + JSON.stringify(r.data));
    return r.data;
  }
  const byCode=async p=>{const m=/^\/prices\/([0-9a-f-]{36})(\/.*)?$/.exec(p);return m?'/price-lists/'+(await one('SELECT price_list_code FROM qtkd.price_list WHERE price_list_id=$1',[m[1]])).price_list_code+(m[2]??''):p;};
  async function request(method, path, data, user = 'demo.sales') {
    path = await byCode(path);
    const multipart = data instanceof FormData;
    const r = await fetch(api + '/api/v1' + path, {method,
      headers: {Origin:base, 'X-QTKD-CSRF':'1', 'Idempotency-Key':randomUUID(),
        ...(tokens[user] ? {Authorization:'Bearer ' + tokens[user]} : {}),
        ...(multipart ? {} : {'Content-Type':'application/json'})},
      body:multipart ? data : data === undefined ? undefined : JSON.stringify(data)});
    const raw = await r.text();
    return {status:r.status,data:raw ? JSON.parse(raw) : null};
  }
  async function insert(table, row) {
    const cols = Object.keys(row).map(c => '"' + c + '"').join(',');
    await db.query('INSERT INTO qtkd.' + table + '(' + cols + ') SELECT ' + cols +
      ' FROM jsonb_populate_record(NULL::qtkd.' + table + ',$1::jsonb)', [JSON.stringify(row)]);
  }
  async function eventually(read, ok) {
    let result;
    for (let n=0; n<45; n++) {
      result = await read();
      if (ok(result)) return result;
      await sleep(300);
    }
    assert.fail('Timed out: ' + JSON.stringify(result));
  }
  const customerView = async () => verify(await call('GET','/customers/' + (await one('SELECT customer_code FROM qtkd.customer WHERE customer_id=$1',[ids.customer])).customer_code + '/edit-context'));
  let root, revision, deal, person;
  async function setup() {
    for (const u of ['demo.sales.manager','demo.board.chair','demo.accountant']) {
      const result = verify(await request('POST','/auth/login',{identifier:u,password},u),200,u);
      tokens[u] = result.accessToken;
    }
    const view = await customerView();
    const added = verify(await call('POST','/customers/' + view.customer.code + '/contacts',{
      baseVersion:view.customer.version, expectedPrimary:view.contacts.find(c=>c.isPrimary)?.id ?? null,
      person:{name:'Người nhận bảng giá',title:'',role:'Mua hàng',phone:'',email},makePrimary:true}));
    person = added.contacts.find(c=>c.email === email);
    assert(person?.isPrimary);
    deal = randomUUID();
    await insert('contract',{...template,contract_id:deal,contract_code:'S2-'+deal.slice(0,8),
      customer_id:ids.customer,owner_id:staff.user_account_id,owning_department_id:staff.department_id,
      status:'Active',start_date:'2020-01-01',end_date:'2099-12-31'});
    const scope = seed.tables.contract_item.find(i=>i.contract_id===template.contract_id);
    const scopeId = randomUUID();
    await insert('contract_item',{...scope,contract_id:deal,contract_item_id:scopeId});
    root = randomUUID();
    await insert('price_list',{price_list_id:root,contract_id:deal,created_by:staff.user_account_id,owner_id:staff.user_account_id,
      status:'Effective',approved_at:new Date().toISOString(),applied_at:new Date().toISOString(),
      effective_from:'2020-01-01',effective_to:'2099-12-31',applied_from:'2020-01-01',applied_to:'2099-12-31'});
    await db.query("SELECT set_config('qtkd.history_import','on',false)");
    try {
      await insert('price_list_line',{price_list_line_id:randomUUID(),price_list_id:root,contract_id:deal,contract_item_id:scopeId,
        service_id:scope.service_id,area_id:scope.area_id,unit:'container',unit_price:1000,tax_rate:8});
    } finally { await db.query("SELECT set_config('qtkd.history_import','off',false)"); }
  }
  const makeBody = (v, rate) => ({contentKey:v.contentKey,reason:'Khách đề nghị điều chỉnh cước', from:today,to:'2099-12-31',
    appendixId:null,rates:v.items.map(i=>({serviceId:i.serviceId,areaId:i.areaId,price:rate}))});
  const path = () => '/price-lists/' + revision.code;
  const approval = (op, data, user) => request('POST',path()+'/approval/'+op,data,user);
  async function confirm() {
    const count = mailbox.messages.length;
    verify(await request('POST',path()+'/sends',{channel:'Email',recipient:email,subject:'Đối chiếu bảng giá',body:'Vui lòng kiểm tra đơn giá.'}));
    assert(mailbox.messages.slice(count).some(m=>m.to.includes(email) && /Content-Disposition:\s*attachment/i.test(m.text)));
    const data = new FormData();
    data.set('result','Agreed'); data.set('responseDate',today); data.set('note','Khách hàng đã đối chiếu.');
    data.set('file',new Blob(['%PDF-1.4\nfixture'],{type:'application/pdf'}),'xac-nhan.pdf');
    verify(await request('POST',path()+'/responses',data));
    assert.equal(verify(await request('GET',path())).confirmation.state,'Agreed');
  }
  const round = async () => verify(await approval('submit',{baseVersion:Number(revision.contentKey)})).progress.rounds[0];
  const decision = (r, index, action, user) => approval('decisions',{roundId:r.id,stepId:r.steps[index].id,
    baseVersion:Number(revision.contentKey),action,comment:'Đã đối chiếu phiên bản.'},user);
  const openUi = async () => {
    await page.goto(base+'/bang-gia/'+revision.code); await page.locator('#price-version-actions article').first().waitFor();
  };
  await check('PRC-13 · Tạo dự thảo, gửi email có bảng giá, nhận xác nhận kèm chứng từ, trình duyệt và trả sửa',async()=>{
    await setup();
    const source = verify(await call('GET','/prices/'+root+'/revision-context')).source;
    revision = verify(await call('POST','/prices/'+root+'/revisions',makeBody(source,1234.50)));
    assert(revision.code); assert.equal(revision.sourceId,root);
    assert.equal((await approval('submit',{baseVersion:Number(revision.contentKey)})).data.code,'CUSTOMER_CONFIRMATION_REQUIRED');
    await confirm();
    await openUi(); await page.getByRole('button',{name:'Ghi nhận phản hồi',exact:true}).first().waitFor();
    await shot('SYS-PRC-05','Đối chiếu phản hồi và chứng từ của phiên bản đã gửi');
    const r = await round();
    assert.equal(verify(await decision(r,0,'revision','demo.sales.manager')).progress.status,'RevisionRequested');
    await openUi();
    await shot('SYS-PRC-05','Xem kết quả trả sửa ở vòng duyệt đầu');
  });
  await check('PRC-13 · Bản gốc hết hiệu lực trong khi duyệt, sửa và xác nhận lại đúng nội dung, duyệt đủ hai cấp',async()=>{
    await db.query("UPDATE qtkd.price_list SET status='Expired' WHERE price_list_id=$1",[root]);
    const context = verify(await call('GET','/prices/'+revision.id+'/revision-context'));
    assert.equal(context.source.status,'Expired');
    revision = verify(await call('PUT','/prices/'+revision.id+'/revision',makeBody(context.working,1530.75)));
    assert.equal((await approval('submit',{baseVersion:Number(revision.contentKey)})).data.code,'CUSTOMER_CONFIRMATION_REQUIRED');
    await confirm();
    const r = await round();
    assert.equal(verify(await decision(r,0,'approve','demo.sales.manager')).progress.status,'UnderReview');
    verify(await approval('assign',{roundId:r.id,stepId:r.steps[1].id,baseVersion:Number(revision.contentKey),assigneeId:ids.boardChair},'demo.board.chair'));
    assert.equal(verify(await decision(r,1,'approve','demo.board.chair')).progress.status,'Approved');
    await openUi();
    await page.getByRole('button',{name:'Gửi chính thức cho khách hàng'}).first().waitFor();
    await shot('SYS-PRC-05','Xem kết quả duyệt sau khi xác nhận lại');
  });
  const official = party => call('POST','/prices/'+revision.id+'/official/'+party,{contentKey:revision.contentKey});
  const ledger = () => db.query("SELECT party,channel,state,recipient,content_version FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose='PriceListOfficial' ORDER BY created_at",[revision.id]).then(r=>r.rows);
  await check('PRC-11 · SMTP lỗi ghi thất bại, gửi lại có tệp đến đúng khách, gửi lặp không tạo lượt thứ hai',async()=>{
    verify(await call('PUT','/prices/'+revision.id+'/recipient/'+person.id),204);
    mailbox.setFail(true);
    try { const failure = await official('customer'); assert.equal(failure.data.code,'PRICE_DELIVERY_FAILED'); }
    finally { mailbox.setFail(false); }
    assert.equal(await status(revision.id),'Approved');
    assert((await ledger()).some(l=>l.party==='customer' && l.state==='Failed'));
    await openUi();
    await page.getByText(/Khách hàng · Email · Gửi thất bại/).first().waitFor();
    await shot('SYS-PRC-04','Xem lượt SMTP thất bại trước khi gửi lại');
    const send=page.getByRole('button',{name:'Gửi chính thức cho khách hàng'}).first();
    const delivered=page.waitForResponse(r=>r.url().endsWith('/official/customer') && r.request().method()==='POST');
    const count=mailbox.messages.length;
    await send.click(); assert.equal((await delivered).status(),204);
    await page.getByText(/Khách hàng · Email · Đã gửi/).first().waitFor();
    assert(mailbox.messages.slice(count).some(m=>m.to.includes(email) && /Content-Disposition:\s*attachment/i.test(m.text)));
    const sentCount=()=>mailbox.messages.filter(m=>m.to.includes(email) && /Content-Disposition:\s*attachment/i.test(m.text)).length;
    const once=sentCount(); verify(await official('customer'),204); assert.equal(sentCount(),once);
    assert.equal(await status(revision.id),'Approved');
    await shot('SYS-PRC-04','Gửi chính thức cho khách và đọc nhật ký');
  });
  await check('PRC-11 · Kế toán nhận bảng giá trong hộp thư, hai nhật ký kích hoạt hiệu lực và thông báo đến cả hai bên',async()=>{
    const delivered=page.waitForResponse(r=>r.url().endsWith('/official/accounting') && r.request().method()==='POST');
    await page.getByRole('button',{name:'Gửi nội bộ cho Kế toán'}).first().click();
    assert.equal((await delivered).status(),204);
    await shot('SYS-PRC-04','Gửi bảng giá vào hộp thư Kế toán');
    assert.equal(await status(revision.id),'Effective');
    const success=(await ledger()).filter(l=>l.state==='Sent');
    assert.deepEqual(success.map(l=>[l.party,l.channel,l.content_version]),[['customer','Email',Number(revision.contentKey)],['accounting','Internal',Number(revision.contentKey)]]);
    const notices=verify(await request('GET','/notifications',undefined,'demo.accountant'));
    assert(JSON.stringify(notices).includes(revision.code));
    const record = await one("SELECT content,send_status FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE 'price:official:%'",[revision.id,ids.accountant]);
    assert.equal(record.send_status,'Sent'); assert(record.content.includes('container')); assert(record.content.includes('VAT'));
    const accountContext=await page.context().browser().newContext({viewport:{width:1440,height:1024}});
    try {
      await accountContext.route(/^https:\/\/fonts\.(googleapis|gstatic)\.com\//,r=>r.abort());
      const inbox=await accountContext.newPage();
      await inbox.goto(base+'/dang-nhap'); await inbox.locator('[name="username"]').fill('demo.accountant');
      await inbox.locator('[name="password"]').fill(password);
      await inbox.getByRole('button',{name:'Đăng nhập',exact:true}).click();
      await inbox.waitForURL(u=>!u.pathname.includes('dang-nhap'));
      await inbox.goto(base+'/thong-bao');
      const notice=inbox.locator('.notification__button').filter({hasText:revision.code}).filter({hasText:'VAT'}).first();
      await notice.waitFor();
      await shot('SYS-PRC-04','Kế toán mở danh sách thông báo nhận bảng giá',inbox);
      await notice.click();
      await inbox.locator('.notification__content--full, .notification-open__content').filter({hasText:'container'}).first().waitFor();
      await shot('SYS-PRC-04','Kế toán đọc đơn giá và thuế trong thông báo',inbox);
    } finally {await accountContext.close();}

    await eventually(()=>one("SELECT state,recipient FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose='PriceListEffective'",[revision.id]),x=>x?.state==='Sent' && x.recipient===email);
    assert((await one("SELECT count(*)::int n FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE 'price:status:%:Effective'",[revision.id,ids.accountant])).n===1);
    verify(await official('accounting'),204); assert.equal((await ledger()).filter(l=>l.state==='Sent').length,2);
    await openUi();
    await page.getByText('Đã gửi thông báo hiệu lực cho khách hàng.').first().waitFor();
    await shot('SYS-PRC-04','Đọc hai nhật ký gửi và thông báo hiệu lực');
  });
  await check('PRC-13 · Phụ lục có hiệu lực bổ sung dịch vụ nhắc Kinh doanh, mỗi chuỗi giá nhận một lần',async()=>{
    const appendix=randomUUID();
    await insert('contract',{...template,contract_id:appendix,contract_code:'PL-S2-'+appendix.slice(0,8),document_type:'Appendix',
      parent_contract_id:deal,customer_id:ids.customer,status:'Draft',owner_id:ids.salesStaff,owning_department_id:ids.sales});
    await db.query("INSERT INTO qtkd.contract_appendix_detail(contract_id,created_by,adjustment_types,effective_from,service_changes,reason) VALUES($1,$2,'[\"services\"]',$3,'[{\"operation\":\"add\"}]','Bổ sung dịch vụ')",[appendix,ids.salesStaff,today]);
    await db.query("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=$1",[appendix]);
    const key='price:appendix:'+appendix+':'+root;
    const read=()=>one('SELECT count(*)::int n FROM qtkd.notification WHERE recipient_id=$1 AND source_event_key=$2',[ids.salesStaff,key]);
    await eventually(read,r=>r?.n===1);
    await db.query('SELECT qtkd.price_calendar_tick()');
    assert.equal((await read()).n,1);
    assert(JSON.stringify(verify(await request('GET','/notifications'))).includes('PL-S2-'+appendix.slice(0,8)));
    await page.goto(base+'/thong-bao');
    await page.getByText(new RegExp('PL-S2-'+appendix.slice(0,8))).first().waitFor();
    await shot('SYS-PRC-05','Mở thông báo phụ lục của Phòng Kinh doanh');
  });
  await check('PRC-13/14 · Hủy dự thảo và tạo lại cùng phạm vi, giữ giá cùng ngày đang áp dụng chờ xử lý',async()=>{
    const current=verify(await call('GET','/prices/'+revision.id+'/revision-context')).source;
    const body=makeBody(current,1720);
    const abandoned=verify(await call('POST','/prices/'+current.id+'/revisions',body));
    verify(await call('POST','/prices/'+abandoned.id+'/cancel',{contentKey:abandoned.contentKey,reason:'Khách thay đổi yêu cầu'}),204);
    assert.equal(await status(abandoned.id),'Cancelled');
    const next=verify(await call('POST','/prices/'+current.id+'/revisions',body));
    assert.notEqual(next.id,abandoned.id);
    revision=next; await confirm();
    const r=await round();
    verify(await decision(r,0,'approve','demo.sales.manager'));
    verify(await approval('assign',{roundId:r.id,stepId:r.steps[1].id,baseVersion:Number(revision.contentKey),assigneeId:ids.boardChair},'demo.board.chair'));
    verify(await decision(r,1,'approve','demo.board.chair'));
    verify(await call('PUT','/prices/'+revision.id+'/recipient/'+person.id),204);
    verify(await official('accounting'),204); verify(await official('customer'),204);
    assert.equal(await status(current.id),'Effective'); assert.equal(await status(revision.id),'Approved');
    assert.equal((await one('SELECT qtkd.price_readiness($1,$2)::jsonb AS r',[revision.id,today])).r.code,'SAME_DAY_APPLIED');
    await openUi(); await page.getByText(/cùng ngày/i).first().waitFor();
    await shot('SYS-PRC-06','Xem kết quả chờ xử lý khi hai bản cùng ngày');
  });
  async function market() {
    const id = randomUUID(), item = randomUUID();
    await insert('contract',{...template,contract_id:id,contract_code:'S2-'+id.slice(0,8),status:'Active',start_date:'2000-01-01',end_date:'2099-12-31'});
    const line = seed.tables.contract_item.find(i=>i.contract_id===template.contract_id && i.area_id);
    await insert('contract_item',{...line,contract_item_id:item,contract_id:id});
    return {id,item,line};
  }
  async function imported(m,no,from,to,state,parent=null,author=ids.salesStaff) {
    const id=randomUUID(), applied=['Effective','Expired'].includes(state);
    await insert('price_list',{price_list_id:id,contract_id:m.id,version_no:no,parent_price_list_id:parent,created_by:author,owner_id:author,
      status:state,effective_from:from,effective_to:to,approved_at:new Date().toISOString(),...(applied?{applied_at:new Date().toISOString(),applied_from:from,applied_to:to}:{})});
    await db.query("SELECT set_config('qtkd.history_import','on',false)");
    try {
      await insert('price_list_line',{price_list_line_id:randomUUID(),price_list_id:id,contract_id:m.id,contract_item_id:m.item,
        service_id:m.line.service_id,area_id:m.line.area_id,unit_price:100*no,unit:'tấn',tax_rate:8});
    } finally { await db.query("SELECT set_config('qtkd.history_import','off',false)"); }
    return id;
  }
  async function bill(m,id,period,day,state='Calculated',includeLine=true) {
    const volume=randomUUID(), output=randomUUID(), statement=randomUUID();
    await db.query("SELECT set_config('qtkd.history_import','on',false)");
    try {
      await insert('volume_period',{volume_period_id:volume,contract_id:m.id,billing_period:period});
      await insert('volume_line',{volume_line_id:output,volume_period_id:volume,service_id:m.line.service_id,area_id:m.line.area_id,
        quantity:1,performed_at:day ? day+'T09:00:00+07:00':null});
      await insert('payment_statement',{...seed.tables.payment_statement[0],payment_statement_id:statement,contract_id:m.id,
        volume_period_id:volume,price_list_id:id,billing_period:period,status:state,is_locked:false,issued_at:null});
      if (includeLine) {
        const l=await one('SELECT price_list_line_id FROM qtkd.price_list_line WHERE price_list_id=$1',[id]);
        await insert('payment_statement_line',{payment_statement_line_id:randomUUID(),payment_statement_id:statement,price_list_line_id:l.price_list_line_id,
          volume_line_id:output,quantity:1,unit_price:100,amount:100,is_mandatory:true});
      }
    } finally { await db.query("SELECT set_config('qtkd.history_import','off',false)"); }
  }
  const deliver=(id,party)=>call('POST','/prices/'+id+'/official/'+party,{contentKey:'1'});
  const both=async id=>{for (const p of ['customer','accounting']) verify(await deliver(id,p),204);};
  const readiness=async id=>(await one("SELECT qtkd.price_readiness($1,$2::date) AS r",[id,today])).r;
  await check('PRC-13/14 · Tạo đồng thời chỉ một dự thảo, số lẻ và phạm vi được giữ, bỏ kỳ hủy, từ chối và kỳ trống',async()=>{
    const m=await market();
    const prior=await imported(m,1,'2001-01-01','2099-12-31','Effective');
    const price=await imported(m,2,'2002-01-01','2099-12-31','Approved',prior);
    await bill(m,prior,'2002-08','2002-08-01'); await bill(m,price,'2003-01',null,'Rejected');
    await bill(m,price,'2003-02',null,'Cancelled'); await bill(m,price,'2003-03',null,'Draft',false);
    const ctx=verify(await call('GET','/prices/'+prior+'/revision-context'));
    assert.equal(ctx.source.id,price); assert.equal(ctx.basis.lastPeriod,'2002-08'); assert.equal(ctx.basis.earliest,'2002-09-01');
    const body={...makeBody(ctx.source,'12345678901234567.89'),from:ctx.basis.earliest};
    const attempts=await Promise.all([1,2].map(()=>call('POST','/prices/'+price+'/revisions',body)));
    const pair=attempts.map(a=>verify(a)); assert.equal(pair[0].id,pair[1].id); assert.equal(pair[0].items[0].priceText,'12345678901234567.89');
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.price_list WHERE contract_id=$1 AND status='Draft'",[m.id])).n,1);
    const ownedByManager=await imported(await market(),1,'2001-01-01','2099-12-31','Effective',null,ids.salesManager);
    verify(await call('GET','/prices/'+ownedByManager+'/revision-context'),403);
  });
  await check('PRC-11 · Gửi muộn rà từng dòng, giữ tiền đã chốt và chỉ đóng phần thời gian cũ bị thay thế',async()=>{
    const m=await market();
    const prior=await imported(m,1,'2001-01-01','2003-06-30','Expired');
    const v=await imported(m,2,'2002-02-01','2002-03-31','Approved',prior);
    await bill(m,prior,'2002-02','2002-02-05');await bill(m,prior,'2002-04','2002-04-07');await bill(m,prior,'2002-05',null);
    assert.equal((await call('POST','/prices/'+v+'/official/customer',{contentKey:'0'})).data.code,'PRICE_CHANGED');
    await both(v);assert.equal(await status(v),'Expired');
    await eventually(()=>one("SELECT state FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose='PriceListExpired'",[v]),x=>x?.state==='Sent');
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE '%:Expired'",[v,ids.accountant])).n,1);
    assert.equal((await one('SELECT applied_to::text d FROM qtkd.price_list WHERE price_list_id=$1',[prior])).d,'2002-01-31');
    const reviews=(await db.query("SELECT value_after v FROM qtkd.audit_log WHERE entity_id=$1 AND action='PRICE_BILLING_REVIEW'",[v])).rows.map(r=>r.v);
    assert.equal(reviews.length,3);assert(reviews.some(r=>r.lookupPrice===200));assert(reviews.some(r=>r.lookupPrice===null && r.occurredOn));
    assert(reviews.some(r=>r.occurredOn===null));
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.notification WHERE recipient_id=$1 AND record_id=$2 AND source_event_key LIKE 'price:review:%'",[ids.accountant,v])).n,3);
    assert((await db.query('SELECT l.unit_price,l.amount FROM qtkd.payment_statement_line l JOIN qtkd.payment_statement s USING(payment_statement_id) WHERE s.contract_id=$1',[m.id])).rows.every(r=>r.unit_price==='100.00' && r.amount==='100.00'));
  });
  await check('PRC-11 · Hai người nhận gửi đồng thời, gửi trước ngày, chờ bản trước và chọn lại liên hệ đã nghỉ',async()=>{
    const m=await market(); const v=await imported(m,1,'2001-01-01','2099-12-31','Approved');
    const next=await imported(m,2,'2002-01-01','2099-12-31','Approved',v);
    await both(next);assert.equal((await readiness(next)).code,'WAIT_PREDECESSOR');
    const removed=await one('SELECT contact_id FROM qtkd.customer_contact WHERE customer_id=$1 AND removed_at IS NOT NULL LIMIT 1',[ids.customer]);
    await db.query('UPDATE qtkd.price_list SET recipient_contact_id=$2 WHERE price_list_id=$1',[v,removed.contact_id]);
    assert.equal((await deliver(v,'customer')).data.code,'PRICE_RESELECT_CONTACT');
    verify(await call('PUT','/prices/'+v+'/recipient/'+person.id),204);
    for (const r of await Promise.all(['accounting','customer'].map(p=>deliver(v,p)))) verify(r,204);
    await eventually(()=>status(next),s=>s==='Effective');
    await eventually(()=>one("SELECT state FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose='PriceListSuperseded'",[v]),x=>x?.state==='Sent');
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE '%:Superseded'",[v,ids.accountant])).n,1);
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.audit_log WHERE entity_id=$1 AND action='PRICE_APPLIED'",[v])).n,1);
    const when=await one('SELECT ($1::date+1)::text tomorrow,($1::date+7)::text until',[today]);
    const future=await imported(await market(),1,when.tomorrow,when.until,'Approved');
    await both(future);assert.equal((await readiness(future)).code,'NOT_DUE');assert.equal(await status(future),'Approved');
    await db.query('SELECT qtkd.apply_price_version($1,$2::date)',[future,when.tomorrow]); assert.equal(await status(future),'Effective');
  });
  await check('PRC-11 · Thiếu người nhận Kế toán ghi thất bại, khôi phục gửi lại và rà soát khi nguồn tính phí trở lại',async()=>{
    const m=await market(), v=await imported(m,1,'2004-01-01','2099-12-31','Approved');
    verify(await deliver(v,'customer'),204);
    const recipients=(await db.query("UPDATE qtkd.user_account SET status='Disabled' WHERE status='Active' AND department_id=$1 RETURNING user_account_id",[ids.accounting])).rows.map(r=>r.user_account_id);
    try {
      assert.equal((await deliver(v,'accounting')).data.code,'ACCOUNTING_UNAVAILABLE');
      assert.equal(await status(v),'Approved');
      assert.equal((await one("SELECT count(*)::int n FROM qtkd.mail_outbox WHERE price_list_id=$1 AND party='accounting' AND state='Failed'",[v])).n,1);
    } finally { await db.query("UPDATE qtkd.user_account SET status='Active' WHERE user_account_id=ANY($1::uuid[])",[recipients]); }
    await db.query('ALTER TABLE qtkd.payment_statement_line RENAME TO s2_billing_temporarily_offline');
    try {
      verify(await deliver(v,'accounting'),204);
      assert.equal(await status(v),'Effective'); assert.equal((await readiness(v)).billingReviewPending,true);
    } finally { await db.query('ALTER TABLE qtkd.s2_billing_temporarily_offline RENAME TO payment_statement_line'); }
    await eventually(()=>readiness(v),r=>r.billingReviewPending===false);
  });
}
