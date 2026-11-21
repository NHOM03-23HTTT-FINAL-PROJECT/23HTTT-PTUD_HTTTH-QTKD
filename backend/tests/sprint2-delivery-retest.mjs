import assert from 'node:assert/strict';
import { randomUUID, createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

export async function retest({db, one, ids, call, check, page, base, code, dir, mailbox, seed, shot, record}) {
  const cus = 'SYS-CUS-10', versions = 'SYS-PRC-05', draftUc = 'SYS-PRC-02', sendUc = 'SYS-PRC-03', applyUc = 'SYS-PRC-04';
  const today = new Date().toLocaleDateString('en-CA', {timeZone:'Asia/Ho_Chi_Minh'});
  const customer = '/customers/' + code;
  const oldEmail = 'lan.cu@example.invalid', newEmail = 'minh.hienhanh@example.invalid';
  const verify = (result, expected=200) => { assert.equal(result.status, expected, JSON.stringify(result.data)); return result.data; };
  const button = (name, screen=page) => screen.getByRole('button', {name,exact:true});
  const docs = address => mailbox.messages.filter(m => m.to.includes(address) && /Content-Disposition:\s*attachment/i.test(m.text)).length;
  const ledger = async (p, purpose) => (await db.query('SELECT mail_outbox_id AS id, party, channel, state, recipient, content_version, source_id, subject, body, created_at FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose=$2 ORDER BY created_at', [p.id,purpose])).rows;
  const state = async p => (await one('SELECT status, applied_from, applied_to FROM qtkd.price_list WHERE price_list_id=$1',[p.id]));
  const log = (uc, title, expected, observed, facts) => record(uc, title, expected, observed, facts);
  async function clickHttp(name, suffix, status, screen=page) {
    const [r] = await Promise.all([screen.waitForResponse(r => r.url().includes(suffix) && r.request().method() !== 'OPTIONS'), button(name,screen).click()]);
    assert.equal(r.status(),status,await r.text().catch(()=>r.url())); return r;
  }
  async function openPrice(p, uc, label) {
    await page.goto(base+'/bang-gia/'+p.code);
    await page.locator('#price-version-actions article').first().waitFor();
    await shot(uc,label);
  }
  async function openDraftDialog(label) {
    await button('Gửi khách hàng').click(); await page.getByRole('alertdialog').waitFor(); await shot(draftUc,label);
  }
  async function addContact(name,email,makePrimary) {
    const view=verify(await call('GET',customer+'/edit-context'));
    const result=verify(await call('POST',customer+'/contacts',{baseVersion:view.customer.version,expectedPrimary:view.contacts.find(p=>p.isPrimary)?.id??null,
      person:{name,title:'',role:'Mua hàng',email,phone:''},makePrimary}));
    return result.contacts.find(c=>c.email===email);
  }
  async function insert(table,row){
    const keys=Object.keys(row).map(k=>'"'+k+'"').join(',');
    await db.query('INSERT INTO qtkd.'+table+'('+keys+') SELECT '+keys+' FROM jsonb_populate_record(NULL::qtkd.'+table+',$1::jsonb)',[JSON.stringify(row)]);
  }
  async function newPrice(status){
    const c=seed.tables.contract.find(p=>p.contract_id===ids.contract), ci=seed.tables.contract_item.find(p=>p.contract_id===ids.contract&&p.area_id);
    const contract=randomUUID(),item=randomUUID(),id=randomUUID();
    await insert('contract',{...c,contract_id:contract,contract_code:'QA-'+contract.slice(0,8),customer_id:ids.customer,owner_id:ids.salesStaff,status:'Active',start_date:'2020-01-01',end_date:'2099-12-31'});
    await insert('contract_item',{...ci,contract_id:contract,contract_item_id:item});
    await insert('price_list',{price_list_id:id,contract_id:contract,owner_id:ids.salesStaff,created_by:ids.salesStaff,status,effective_from:today,effective_to:'2099-12-31',...(status==='Approved'?{approved_at:new Date().toISOString()}:{})});
    await db.query("SELECT set_config('qtkd.history_import','on',false)");
    try {await insert('price_list_line',{price_list_line_id:randomUUID(),price_list_id:id,contract_id:contract,contract_item_id:item,service_id:ci.service_id,area_id:ci.area_id,unit:'tấn',unit_price:1200,tax_rate:8});}
    finally{await db.query("SELECT set_config('qtkd.history_import','off',false)");}
    const row=await one('SELECT price_list_code AS code,version FROM qtkd.price_list WHERE price_list_id=$1',[id]);
    return {id,...row};
  }

  const replacement = await addContact('Minh hiện hành',newEmail,false);
  const old = await addContact('Lan đã nghỉ',oldEmail,true);
  const source = await newPrice('Approved');
  const context = verify(await call('GET','/prices/'+source.id+'/revision-context'));
  const draft = verify(await call('POST','/prices/'+source.id+'/revisions',{contentKey:context.source.contentKey,
    reason:'Điều chỉnh đơn giá theo yêu cầu khách hàng',from:context.basis.earliest,to:'2099-12-31',appendixId:null,
    rates:context.source.items.map(i=>({serviceId:i.serviceId,areaId:i.areaId,price:1450}))}));
  const draftPath='/price-lists/'+draft.code;
  const contentVersion=Number(draft.contentKey);
  const subj='Đối chiếu đơn giá đã điều chỉnh', body='Kính gửi Quý công ty, vui lòng kiểm tra bảng giá đính kèm.';
  let directory;

  await check('Mở phiên bản điều chỉnh từ hồ sơ khách hàng',async()=>{
    assert.equal(draft.sourceId,source.id); assert.equal(draft.version,2);
    await page.goto(base+'/khach-hang/'+code+'?tab=bang-gia');
    const link=page.getByRole('link',{name:'Mở chi tiết bảng giá '+draft.code,exact:true});
    await link.scrollIntoViewIfNeeded(); await shot(versions,'Mở danh sách bảng giá của khách hàng và xem phiên bản 2');
    await link.click(); await button('Gửi khách hàng').waitFor();
    await shot(versions,'Mở chi tiết phiên bản điều chỉnh cần gửi xác nhận');
    const detail=verify(await call('GET',draftPath));
    assert.equal(detail.priceList.versionNo,2); assert.equal(detail.customerContact.id,old.id);
    log(versions,'Gửi xác nhận phiên bản điều chỉnh','Bản vừa lập mở được luồng gửi khách hàng của SYS-PRC-02.',
      'Mở đúng phiên bản 2, màn chi tiết có nút Gửi khách hàng. API trả về đúng mã phiên bản và người nhận hiện tại.',
      {source:source.code, price:draft.code, revision:draft.version,contentVersion});
  });
  await check('Loại đầu mối trong tab thứ hai trong khi thư nháp vẫn mở',async()=>{
    await openDraftDialog('Mở thư nháp, người nhận mặc định là Lan');
    assert((await page.getByLabel(/^Người nhận/).inputValue()).includes(oldEmail));
    await page.getByLabel(/^Tiêu đề email/).fill(subj); await shot(draftUc,'Nhập tiêu đề riêng cho thư nháp');
    await page.getByLabel('Nội dung email').fill(body); await shot(draftUc,'Nhập nội dung riêng cho thư nháp');
    directory=await page.context().newPage();
    await directory.goto(base+'/khach-hang/'+code+'/chinh-sua');
    const person=directory.getByRole('article',{name:old.name});
    await person.scrollIntoViewIfNeeded(); await shot(cus,'Mở hồ sơ khách hàng trong tab thứ hai',directory);
    await person.getByRole('button',{name:'Loại'}).click();
    const dialog=directory.getByRole('alertdialog');
    await dialog.getByLabel('Lý do loại người liên hệ').waitFor();
    await shot(cus,'Chọn loại Lan khỏi danh sách liên hệ',directory);
    await dialog.getByLabel('Lý do loại người liên hệ').fill('Khách hàng xác nhận Lan đã nghỉ việc.');
    await shot(cus,'Nhập lý do loại liên hệ',directory);
    await clickHttp('Xác nhận','/remove',200,directory);
    await dialog.waitFor({state:'hidden'}); await directory.getByText('Chưa có liên hệ chính',{exact:true}).scrollIntoViewIfNeeded();
    await shot(cus,'Xác nhận loại Lan và xem danh sách hiện hành',directory);
    const active=verify(await call('GET',customer+'/contacts'));
    const stored=await one('SELECT removed_at IS NOT NULL AS removed, is_primary FROM qtkd.customer_contact WHERE contact_id=$1',[old.id]);
    assert.equal(stored.removed,true); assert(!active.some(c=>c.id===old.id)); assert(active.some(c=>c.id===replacement.id));
    log(cus,'Loại liên hệ đang được chọn','Sau khi loại, người này rời danh bạ hiện hành. Thư đang soạn phải chọn lại trước khi gửi.',
      'POST loại trả 200. Danh bạ đọc lại có Minh và không còn Lan. PostgreSQL đã lưu thời điểm loại.',
      {contactId:old.id,stored,active:active.map(c=>c.name)});
  });
  await check('Từ chối người nhận cũ và giữ nguyên thư nháp để chọn người hiện hành',async()=>{
    await page.bringToFront(); await shot(draftUc,'Quay lại tab thư nháp đang mở từ trước khi loại Lan');
    const blocked=await clickHttp('Gửi email','/sends',409);
    const choices=page.getByLabel('Người liên hệ hiện hành');
    await choices.waitFor(); await shot(draftUc,'Gửi tới người vừa bị loại và xem yêu cầu chọn lại');
    assert.equal((await blocked.json()).code,'PRICE_RESELECT_CONTACT'); assert.equal(await choices.inputValue(),'');
    assert.equal(await page.getByLabel(/^Tiêu đề email/).inputValue(),subj); assert.equal(await page.getByLabel('Nội dung email').inputValue(),body);
    assert.equal(await button('Gửi email').isDisabled(),true); assert.equal(await choices.locator('option[value="'+old.id+'"]').count(),0);
    const legacy=await call('POST',draftPath+'/sends',{channel:'Email',recipient:oldEmail.toUpperCase(),subject:subj,body});
    assert.equal(verify(legacy,409).code,'PRICE_RESELECT_CONTACT'); assert.equal(docs(oldEmail),0); assert.equal((await ledger(draft,'PriceListDraft')).length,0);
    log(draftUc,'Thư đang soạn có người nhận đã bị loại','Chặn gửi trước SMTP và yêu cầu chọn lại. Giữ tiêu đề và nội dung.',
      'API trả 409 PRICE_RESELECT_CONTACT kể cả khi chỉ truyền email viết hoa. Hộp thư cũ nhận 0 thư, nhật ký gửi có 0 dòng.',
      {oldEmail,draftRows:0,messages:docs(oldEmail),unchangedSubject:subj,unchangedBody:body});
    await clickHttp('Cập nhật danh sách người nhận',customer+'/contacts',200);
    assert.equal(await page.getByLabel(/^Tiêu đề email/).inputValue(),subj);
    await shot(draftUc,'Cập nhật danh sách người nhận trong khi vẫn giữ thư nháp');
    await choices.selectOption(replacement.id); await shot(draftUc,'Chọn Minh trong danh sách người liên hệ hiện hành');
    await clickHttp('Gửi email','/sends',200); await page.getByRole('alertdialog').waitFor({state:'hidden'});
    await page.getByText('Đã gửi bảng giá '+draft.code+' cho khách hàng',{exact:true}).scrollIntoViewIfNeeded();
    await shot(draftUc,'Gửi lại bản nháp đến Minh và xem thông báo thành công');
    const rows=await ledger(draft,'PriceListDraft');
    assert.equal(rows.length,1); assert.equal(rows[0].source_id,replacement.id); assert.equal(rows[0].subject,subj); assert.equal(rows[0].body,body);
    assert.equal(docs(newEmail),1); assert.equal(docs(oldEmail),0);
    log(draftUc,'Gửi nháp sau khi chọn lại','Gửi đúng người mới một lần, kèm bảng giá đúng nội dung.',
      'API trả 200. Minh nhận một email có tệp Word. Nhật ký giữ đúng người nhận, tiêu đề, nội dung và phiên bản.',{rows,oldMailbox:docs(oldEmail),newMailbox:docs(newEmail)});
  });

  await check('Trao Word chỉ được ghi nhận sau khi tải thành công và xác nhận',async()=>{
    const recipient='Minh – nhận trực tiếp';
    const handovers=async()=>(await ledger(draft,'PriceListDraft')).filter(m=>m.channel==='ExportFile');
    const request={channel:'ExportFile',recipientName:recipient,format:'docx',handoverDate:today,contentVersion};
    const staleFile=await call('GET',draftPath+'/export?format=docx&handover=true&version='+(contentVersion+1));
    assert.equal(verify(staleFile,409).code,'PRICE_LIST_CHANGED');
    const withoutDownload=await call('POST',draftPath+'/sends',request);
    assert.equal(verify(withoutDownload,409).code,'HANDOVER_DOWNLOAD_REQUIRED');
    async function exportMode() {
      await page.getByText('Export file (gặp trực tiếp)',{exact:true}).click();
      await shot(draftUc,'Chọn hình thức trao file Word trực tiếp');
    }
    await openDraftDialog('Mở hộp thoại gửi để thử trao bản Word');
    await exportMode();
    await page.getByLabel(/^Người nhận trực tiếp/).fill(''); await shot(draftUc,'Xóa tên người nhận trực tiếp');
    await button('Tải file Word').click(); await page.getByText(/Nhập tên người nhận trực tiếp, tối đa/).waitFor();
    await shot(draftUc,'Thử tải khi thiếu tên và xem lỗi tại trường người nhận');
    await page.getByLabel(/^Người nhận trực tiếp/).fill(recipient); await shot(draftUc,'Nhập tên người nhận trực tiếp');
    await page.getByLabel(/^Ngày trao/).fill(''); await shot(draftUc,'Xóa ngày trao file');
    await button('Tải file Word').click(); await page.getByText('Chọn ngày trao từ hôm nay trở về trước.').waitFor();
    await shot(draftUc,'Thử tải khi thiếu ngày trao và xem lỗi tại trường ngày');
    await page.getByLabel(/^Ngày trao/).fill(today); await shot(draftUc,'Chọn ngày trao hợp lệ');
    assert.equal((await handovers()).length,0);
    // The API generates a valid file. The relay loses that response before it reaches the browser.
    let upstreamExport;
    const fileRoute='**/export?*';
    await page.route(fileRoute,async route=>{
      const upstream=await route.fetch(); upstreamExport=upstream.status();
      await route.fulfill({status:503,contentType:'application/json',body:JSON.stringify({code:'FILE_UNAVAILABLE'})});
    });
    try {
      await clickHttp('Tải file Word','/export?',503);
      await page.getByText('Chưa tải được file Word',{exact:true}).waitFor();
      await shot(draftUc,'Tải Word khi đường truyền trả 503 và xem báo lỗi');
    } finally {await page.unroute(fileRoute);}
    assert.equal(upstreamExport,200); assert.equal((await handovers()).length,0); assert.equal(await button('Xác nhận đã trao file').count(),0);
    log(draftUc,'Tải Word thất bại','Không cho xác nhận trao khi chưa nhận file. Tải lỗi không sinh nhật ký trao.',
      'Backend tạo file trả 200. Đường truyền thử trả 503 cho Edge. PostgreSQL có 0 dòng ExportFile. POST trực tiếp thiếu bằng chứng tải trả 409.',
      {backendGet:upstreamExport,browserGet:503,confirmationBeforeDownload:withoutDownload.status,wrongDownloadVersion:staleFile.status,handovers:0});
    const [download]=await Promise.all([page.waitForEvent('download'),clickHttp('Tải file Word','/export?',200)]);
    const fileName=download.suggestedFilename(); assert.equal(fileName,draft.code+'_v'+contentVersion+'.docx');
    await download.saveAs(join(dir,'bang-gia-da-tai.docx'));
    const file=await readFile(join(dir,'bang-gia-da-tai.docx')); assert.equal(file.subarray(0,2).toString(),'PK'); assert(file.length>1000);
    await button('Xác nhận đã trao file').waitFor(); await shot(draftUc,'Tải lại Word thành công và xem bước chờ xác nhận trao');
    assert.equal((await handovers()).length,0);
    await button('Hủy').click(); await page.getByRole('alertdialog').waitFor({state:'hidden'}); await shot(draftUc,'Hủy khi đã tải file nhưng chưa xác nhận trao');
    assert.equal((await handovers()).length,0);
    log(draftUc,'Tải thành công và hủy trước khi trao','Tải file hoặc đóng hộp thoại chưa ghi một lần trao.',
      'Edge nhận đủ tệp DOCX của phiên bản đang mở. Trước và sau khi bấm Hủy đều có 0 lượt trao.',{fileName,bytes:file.length,sha256:createHash('sha256').update(file).digest('hex'),handovers:0});
    await openDraftDialog('Mở lại hộp thoại để thực hiện một lần trao');
    await exportMode();
    await page.getByLabel(/^Người nhận trực tiếp/).fill(recipient); await shot(draftUc,'Điền người nhận cho lần trao thực tế được mô phỏng');
    await Promise.all([page.waitForEvent('download'),clickHttp('Tải file Word','/export?',200)]);
    await button('Xác nhận đã trao file').waitFor(); await shot(draftUc,'Tải đúng bản Word để trao cho người nhận');
    let upstreamConfirmation, payload;
    const pattern='**'+draftPath+'/sends';
    await page.route(pattern,async route=>{
      payload=route.request().postDataJSON();
      const accepted=await route.fetch(); upstreamConfirmation=accepted.status();
      await route.fulfill({status:503,contentType:'application/json',body:JSON.stringify({code:'NETWORK'})});
    });
    try {
      await clickHttp('Xác nhận đã trao file','/sends',503);
      await page.getByText('Chưa nhận được xác nhận từ hệ thống',{exact:true}).waitFor();
      await shot(draftUc,'Xác nhận đã trao khi phản hồi từ máy chủ bị mất');
    } finally {await page.unroute(pattern);}
    const before=await handovers(); assert.equal(upstreamConfirmation,200); assert.equal(before.length,1);
    await page.reload(); await button('Gửi khách hàng').waitFor(); await shot(draftUc,'Tải lại trang sau khi mất phản hồi xác nhận');
    await openDraftDialog('Mở lại lần trao đang chờ kết quả sau khi tải lại trang');
    assert.equal(await page.getByLabel(/^Người nhận trực tiếp/).inputValue(),recipient);
    await clickHttp('Xác nhận đã trao file','/sends',200); await page.getByRole('alertdialog').waitFor({state:'hidden'});
    await page.getByText('Đã ghi nhận trao bảng giá '+draft.code,{exact:true}).scrollIntoViewIfNeeded();
    await shot(draftUc,'Xác nhận lại và xem thông báo ghi nhận lần trao');
    const repeats=await Promise.all([call('POST',draftPath+'/sends',payload),call('POST',draftPath+'/sends',payload)]);
    for(const r of repeats) verify(r);
    const changed=await call('POST',draftPath+'/sends',{...payload,recipientName:'Người khác'}); assert.equal(verify(changed,409).code,'IDEMPOTENCY_KEY_REUSED');
    const changedVersion=await call('POST',draftPath+'/sends',{...payload,contentVersion:contentVersion+1}); assert.equal(verify(changedVersion,409).code,'HANDOVER_DOWNLOAD_REQUIRED');
    const after=await handovers(); assert.deepEqual(after,before);
    assert.equal(after[0].recipient,recipient); assert.equal(after[0].content_version,contentVersion);
    const detail=verify(await call('GET',draftPath)); assert.equal(detail.history.filter(h=>h.channel==='ExportFile').length,1);
    const history=page.getByRole('row').filter({hasText:recipient}).filter({hasText:fileName});
    await history.scrollIntoViewIfNeeded(); await shot(draftUc,'Xem dòng trao Word trong lịch sử bảng giá');
    log(draftUc,'Phát lại xác nhận sau khi mất phản hồi','Một lần trao chỉ có một nhật ký, kể cả khi tải lại trang hoặc bấm lại.',
      'Backend đã lưu và trả 200 ở lần đầu, Edge nhận 503. Xác nhận lại trả 200. Hai yêu cầu lặp đồng thời giữ đúng một mã nhật ký. Đổi người hoặc dùng sai phiên bản bị từ chối.',
      {firstBackend:upstreamConfirmation,firstBrowser:503,retries:repeats.map(r=>r.status),changedRecipient:changed.status,wrongVersion:changedVersion.status,rows:after});
  });
  const official=await newPrice('Approved');
  verify(await call('PUT','/prices/'+official.id+'/recipient/'+replacement.id),204);
  const officialPath='/prices/'+official.id;
  const officialData={contentKey:String(official.version)};
  const officialRows=()=>ledger(official,'PriceListOfficial');
  const sentAtStart=docs(newEmail);
  let beforeApply;
  await check('Gửi nội bộ Kế toán và kiểm tra khi SMTP từ chối rõ ràng',async()=>{
    await openPrice(official,sendUc,'Mở bảng giá đã duyệt để gửi cho hai bên');
    await clickHttp('Gửi nội bộ cho Kế toán','/official/accounting',204);
    await page.getByText(/Kế toán · Nội bộ · Đã gửi/).waitFor(); await shot(sendUc,'Gửi nội bộ cho Kế toán và xem nhật ký thành công');
    const accounting=await one("SELECT count(*)::int AS count FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE 'price:official:%'",[official.id,ids.accountant]);
    assert.equal(accounting.count,1); assert.equal((await state(official)).status,'Approved');
    mailbox.setFail(true);
    try {
      const r=await clickHttp('Gửi chính thức cho khách hàng','/official/customer',503); assert.equal((await r.json()).code,'PRICE_DELIVERY_FAILED');
      await page.getByText(/Khách hàng · Email · Gửi thất bại/).waitFor();
      await shot(sendUc,'Gửi cho khách khi máy chủ thư trả 451 và xem kết quả');
    } finally {mailbox.setFail(false);}
    const receipts=await officialRows(); assert.deepEqual(receipts.map(r=>r.state),['Sent','Failed']); assert.equal(docs(newEmail),sentAtStart);
    log(sendUc,'Một bên đã nhận, SMTP từ chối bên còn lại','Giữ nhật ký Kế toán. Cho phép thử lại bên khách hàng khi SMTP xác nhận từ chối.',
      'API nội bộ trả 204, Kế toán có một thông báo. SMTP trả 451, API khách hàng trả 503, DB có Failed và hộp thư chưa nhận thêm tệp.',{price:official.code,accounting,receipts,docsAdded:0});
  });
  // Restrict the real database error to changing the status of this isolated fixture.
  await db.query("ALTER TABLE qtkd.price_list ADD CONSTRAINT qa_block_effective CHECK (price_list_id <> '"+official.id+"'::uuid OR status <> 'Effective') NOT VALID");
  try {
    await check('SMTP đã nhận thư và bước áp dụng sau đó gặp lỗi database',async()=>{
      const r=await clickHttp('Gửi chính thức cho khách hàng','/official/customer',503);
      assert.equal((await r.json()).code,'PRICE_APPLICATION_PENDING');
      await page.getByText(/Khách hàng · Email · Đã gửi/).waitFor();
      await button('Thử áp dụng lại').scrollIntoViewIfNeeded(); await shot(sendUc,'Gửi lại cho khách thành công và xem hai nhật ký khi áp dụng giá bị lỗi');
      beforeApply=await officialRows();
      const success=beforeApply.filter(m=>m.state==='Sent');
      assert.deepEqual(success.map(m=>[m.party,m.channel,m.content_version]),[['accounting','Internal',official.version],['customer','Email',official.version]]);
      assert.equal(docs(newEmail)-sentAtStart,1); assert.equal((await state(official)).status,'Approved');
      log(sendUc,'SMTP nhận thư trước khi bước áp dụng lỗi','Giữ cả hai nhật ký gửi thành công đúng nội dung và phân biệt lỗi áp dụng với lỗi gửi.',
        'Hộp thư nhận một thư chính thức có DOCX. DB giữ hai dòng Sent và lần Failed trước đó. API báo PRICE_APPLICATION_PENDING, bảng giá còn Đã duyệt.',
        {price:official.code,priceId:official.id,receipts:beforeApply,withAttachment:1,state:await state(official)});
    });
    await check('Thử áp dụng trong lúc lỗi còn tồn tại hoặc phát lại yêu cầu gửi',async()=>{
      const r=await clickHttp('Thử áp dụng lại','/retry-application',503); assert.equal((await r.json()).code,'PRICE_APPLICATION_PENDING');
      await page.getByText(/Đã ghi nhận việc gửi\. Bảng giá đang chờ áp dụng/).first().scrollIntoViewIfNeeded();
      await shot(applyUc,'Thử áp dụng lại trong khi database vẫn từ chối đổi trạng thái');
      const replay=await call('POST',officialPath+'/official/customer',officialData); assert.equal(verify(replay,503).code,'PRICE_APPLICATION_PENDING');
      assert.equal(docs(newEmail)-sentAtStart,1); assert.deepEqual(await officialRows(),beforeApply);
      log(applyUc,'Thử lại khi lỗi áp dụng vẫn còn','Giữ trạng thái Đã duyệt, giữ nhật ký hai bên và chỉ thử áp dụng lại.',
        'Cả API thử áp dụng và phát lại yêu cầu gửi đều báo 503 PRICE_APPLICATION_PENDING. Số thư chính thức có tệp vẫn là một, ID và thời điểm của hai nhật ký Sent giữ nguyên.',
        {price:official.code,retryApplication:r.status(),replayDispatch:replay.status,state:await state(official),mailCount:1});
    });
  } finally {await db.query('ALTER TABLE qtkd.price_list DROP CONSTRAINT qa_block_effective');}
  await check('Khôi phục áp dụng và xác minh việc phát lại sau khi hoàn tất',async()=>{
    await clickHttp('Thử áp dụng lại','/retry-application',204);
    await page.getByRole('heading',{name:/Phiên bản 1 · Đang áp dụng/}).waitFor();
    await shot(applyUc,'Thử áp dụng sau khi database phục hồi và xem khoảng hiệu lực');
    const result=await state(official); assert.equal(result.status,'Effective'); assert(result.applied_from);
    const duplicates=await Promise.all(['customer','accounting'].map(p=>call('POST',officialPath+'/official/'+p,officialData)));
    for(const r of duplicates) verify(r,204);
    assert.deepEqual(await officialRows(),beforeApply); assert.equal(docs(newEmail)-sentAtStart,1);
    log(applyUc,'Áp dụng thành công sau khi gỡ lỗi','Đổi sang Đang áp dụng đúng khoảng ngày. Thử lại không gửi thêm thư hay thông báo chính thức.',
      'API thử áp dụng trả 204, bảng giá chuyển Effective. Phát lại từng bên trả 204. Các ID, ngày ghi nhận và số thư chính thức có DOCX giữ nguyên.',
      {result,receipts:beforeApply.map(r=>({id:r.id,party:r.party,state:r.state})),replays:duplicates.map(r=>r.status),officialMailWithFile:1});
  });
  await check('Thông báo hiệu lực được chuyển riêng cho khách hàng và Kế toán',async()=>{
    let entries=[];
    for(let n=0;n<60;n++){
      entries=await ledger(official,'PriceListEffective');
      if(entries[0]?.state==='Sent') break;
      await delay(250);
    }
    assert.equal(entries.length,1); assert.equal(entries[0].state,'Sent'); assert.equal(entries[0].recipient,newEmail);
    const accounting=await one("SELECT count(*)::int AS count FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key=$3 AND send_status='Sent'",
      [official.id,ids.accountant,'price:status:'+official.id+':Effective']);
    assert.equal(accounting.count,1);
    assert(mailbox.messages.some(m=>m.to.includes(newEmail) && !/Content-Disposition:\s*attachment/i.test(m.text)));
    await page.reload(); await page.getByText('Đã gửi thông báo hiệu lực cho khách hàng.').scrollIntoViewIfNeeded();
    await shot(applyUc,'Tải lại bảng giá và xem trạng thái thông báo hiệu lực cho khách hàng');
    log(applyUc,'Thông báo sau khi áp dụng','Khách hàng nhận email hiệu lực và Kế toán nhận thông báo nội bộ đúng bảng giá.',
      'PostgreSQL có một PriceListEffective đã gửi cho Minh và một thông báo hiệu lực cho người dùng Kế toán. SMTP nhận thông báo hiệu lực riêng với thư có bảng giá đính kèm.',
      {customerNotice:entries,accountingNotice:accounting});
  });
  await check('SMTP nhận thư nhưng mất phản hồi cuối cùng',async()=>{
    const uncertain=await newPrice('Approved');
    verify(await call('PUT','/prices/'+uncertain.id+'/recipient/'+replacement.id),204);
    const before=docs(newEmail);
    await openPrice(uncertain,sendUc,'Mở một bảng giá đã duyệt để thử mất phản hồi SMTP');
    mailbox.loseNextReply();
    const response=await clickHttp('Gửi chính thức cho khách hàng','/official/customer',409);
    assert.equal((await response.json()).code,'PRICE_DELIVERY_UNCONFIRMED');
    await page.getByText(/Khách hàng · Email · Chờ đối soát gửi/).waitFor();
    await shot(sendUc,'Gửi khi SMTP nhận thư nhưng ngắt kết nối trước phản hồi cuối');
    assert.equal(await button('Gửi chính thức cho khách hàng').count(),0);
    const retry=await call('POST','/prices/'+uncertain.id+'/official/customer',{contentKey:String(uncertain.version)});
    assert.equal(verify(retry,409).code,'PRICE_DELIVERY_UNCONFIRMED');
    const rows=await ledger(uncertain,'PriceListOfficial');
    assert.deepEqual(rows.map(r=>r.state),['Blocked']); assert.equal(docs(newEmail)-before,1); assert.equal((await state(uncertain)).status,'Approved');
    log(sendUc,'Không xác định được kết quả SMTP','Chờ đối soát và ngăn phát lại khi chưa biết chắc SMTP đã nhận hay chưa.',
      'SMTP thử đã giữ một thư và ngắt kết nối trước phản hồi cuối. UI hiển thị Chờ đối soát, API phát lại trả 409. DB có một dòng Blocked, hộp thư chỉ nhận một tệp.',
      {price:uncertain.code,priceId:uncertain.id,first:response.status(),repeat:retry.status,rows,mailCount:1});
  });

  await check('SMTP đã nhận nhưng database lỗi ngay lúc lưu kết quả gửi',async()=>{
    const pending=await newPrice('Approved');
    verify(await call('PUT','/prices/'+pending.id+'/recipient/'+replacement.id),204);
    await openPrice(pending,sendUc,'Mở bảng giá thử lỗi lưu biên nhận sau khi SMTP nhận thư');
    const before=docs(newEmail);
    await db.query("ALTER TABLE qtkd.mail_outbox ADD CONSTRAINT qa_hold_sent_receipt CHECK (price_list_id <> '"+pending.id+"'::uuid OR purpose <> 'PriceListOfficial' OR state <> 'Sent') NOT VALID");
    try {
      const lostReceipt=await clickHttp('Gửi chính thức cho khách hàng','/official/customer',409);
      assert.equal((await lostReceipt.json()).code,'PRICE_DELIVERY_UNCONFIRMED');
      await page.getByText(/Khách hàng · Email · Chờ đối soát gửi/).waitFor();
      await shot(sendUc,'Gửi khi database lỗi ngay lúc ghi biên nhận và xem trạng thái chờ đối soát');
    } finally {await db.query('ALTER TABLE qtkd.mail_outbox DROP CONSTRAINT qa_hold_sent_receipt');}
    const retry=await call('POST','/prices/'+pending.id+'/official/customer',{contentKey:String(pending.version)});
    assert.equal(verify(retry,409).code,'PRICE_DELIVERY_UNCONFIRMED');
    const rows=await ledger(pending,'PriceListOfficial');
    assert.deepEqual(rows.map(r=>r.state),['Pending']); assert.equal(docs(newEmail)-before,1);
    log(sendUc,'SMTP đã nhận nhưng chưa lưu được kết quả gửi','Giữ mã lần gửi để đối soát, ngăn phát hành thêm một email khi kết quả chưa rõ.',
      'SMTP đã nhận một DOCX. Lỗi khi lưu kết quả trả 409 PRICE_DELIVERY_UNCONFIRMED, DB còn một lượt Pending. Sau khi phục hồi DB, phát lại API trả 409, số thư vẫn là một.',
      {price:pending.code,priceId:pending.id,receipts:rows,replay:retry.status,mailCount:1});
  });
  await check('Danh bạ hết người nhận rồi cùng địa chỉ được giao cho người mới',async()=>{
    const oldPerson=await addContact('Người phụ trách cũ','hopchung@example.invalid',true);
    const p=await newPrice('Draft');
    await openPrice(p,draftUc,'Mở dự thảo khác để thử danh bạ hết người nhận');
    await openDraftDialog('Mở thư có địa chỉ được giao cho người phụ trách cũ');
    const unchanged=await page.getByLabel(/^Tiêu đề email/).inputValue();
    // Setup in another client while the compose dialog stays open.
    let view=verify(await call('GET',customer+'/edit-context'));
    for(const person of [...view.contacts]) {
      view=verify(await call('POST',customer+'/contacts/'+person.id+'/remove',{
        baseVersion:view.customer.version,expectedPrimary:view.contacts.find(c=>c.isPrimary)?.id??null,reason:'Chuẩn bị danh bạ trống trên hồ sơ thử'}));
    }
    const blocked=await clickHttp('Gửi email','/sends',409); assert.equal((await blocked.json()).contacts.length,0);
    await page.getByText('Bổ sung email trong hồ sơ khách hàng rồi cập nhật danh sách tại đây.').waitFor();
    await shot(draftUc,'Gửi khi danh bạ đã trống và xem hướng dẫn bổ sung liên hệ');
    const other=await addContact('Người phụ trách mới',oldPerson.email,true);
    const manual=await call('POST','/price-lists/'+p.code+'/sends',{channel:'Email',recipient:other.email,subject:unchanged});
    assert.equal(verify(manual,409).code,'PRICE_RESELECT_CONTACT');
    await clickHttp('Cập nhật danh sách người nhận',customer+'/contacts',200);
    const choice=page.getByLabel('Người liên hệ hiện hành');
    await choice.locator('option[value="'+other.id+'"]').waitFor({state:'attached'});
    await shot(draftUc,'Cập nhật danh sách sau khi bổ sung người phụ trách mới');
    await choice.selectOption(other.id);
    assert.equal(await page.getByLabel(/^Tiêu đề email/).inputValue(),unchanged);
    await shot(draftUc,'Chọn rõ người mới đang dùng địa chỉ email đã được bàn giao');
    await clickHttp('Gửi email','/sends',200); await page.getByRole('alertdialog').waitFor({state:'hidden'});
    await page.getByText('Đã gửi bảng giá '+p.code+' cho khách hàng',{exact:true}).scrollIntoViewIfNeeded();
    await shot(draftUc,'Gửi bản nháp đã giữ cho đúng danh tính người mới');
    const rows=await ledger(p,'PriceListDraft'); assert.equal(rows.length,1); assert.equal(rows[0].source_id,other.id);
    log(draftUc,'Danh bạ trống hoặc địa chỉ đã được bàn giao','Giữ thư nháp trong lúc bổ sung danh bạ. Khi địa chỉ được dùng lại, chọn rõ người đang phụ trách.',
      'Khi danh bạ trống, UI chặn gửi. Gửi chỉ bằng địa chỉ đã bàn giao trả 409. Sau khi cập nhật danh sách và chọn người mới, API trả 200, chỉ một nhật ký có ID người mới.',
      {oldContact:oldPerson.id,newContact:other.id,emptyDirectory:409,addressOnly:manual.status,rows});
  });
}
