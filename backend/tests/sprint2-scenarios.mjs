import { testPriceLifecycle } from './sprint2-price-workflow.mjs';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { join } from 'node:path';

function ok(response, expected=200) {
  assert.equal(response.status,expected,JSON.stringify(response.data));
  return response.data;
}
const expected = r => ({baseVersion:r.customer.version,expectedPrimary:r.contacts.find(p=>p.isPrimary)?.id??null});
const fields = (name,email) => ({name,title:'Điều phối',role:'Vận hành',phone:'',email});

export async function testCustomers({db,one,ids,call,check,page,login,base,code,dir,shot}) {
  const root='/customers/'+code, get=async()=>ok(await call('GET',root+'/edit-context'));
  const snapshot=async()=>await one('SELECT c.customer_snapshot,s.tax_code_snapshot,s.representative_snapshot,l.unit_price FROM qtkd.contract c JOIN qtkd.payment_statement s USING(contract_id) JOIN qtkd.payment_statement_line l USING(payment_statement_id) WHERE c.contract_id=$1 ORDER BY l.payment_statement_line_id LIMIT 1',[ids.contract]);
  const before=await snapshot();
  const permission=async(grant,code)=>db.query(grant?
    "INSERT INTO qtkd.role_permission(role,permission_code) VALUES('SalesStaff',$1) ON CONFLICT DO NOTHING":
    "DELETE FROM qtkd.role_permission WHERE role='SalesStaff' AND permission_code=$1",[code]);
  await page.goto(base+'/khach-hang/'+code+'/chinh-sua');
  await shot('SYS-CUS-02','Mở trang sửa hồ sơ');
  const common=page.getByLabel(/^Tên khách hàng/);
  await common.fill('Nháp chung cần giữ');
  await shot('SYS-CUS-02','Nhập tên khách hàng và giữ bản nháp');
  const dialog=()=>page.getByRole('alertdialog');
  let a=(await get()).contacts.find(p=>p.isPrimary); assert(a);
  let b;
  await check('UI thêm B, loại chính A, ca 11.12 chọn B; nháp chung và lịch sử Chưa có → B được giữ',async()=>{
    await page.getByRole('button',{name:'Thêm người liên hệ',exact:true}).click();
    await shot('SYS-CUS-08','Mở biểu mẫu thêm người liên hệ');
    await dialog().getByLabel('Họ và tên').fill('Bình');
    await shot('SYS-CUS-08','Nhập họ tên Bình');
    await dialog().getByLabel('Vai trò công việc').fill('Kế toán');
    await shot('SYS-CUS-08','Nhập vai trò công việc');
    await dialog().getByLabel('Email liên hệ').fill('binh@example.invalid');
    await shot('SYS-CUS-08','Nhập email người mới');
    await dialog().getByRole('button',{name:'Lưu',exact:true}).click();
    await shot('SYS-CUS-08','Lưu người liên hệ mới');
    await dialog().waitFor({state:'hidden'});
    b=(await get()).contacts.find(p=>p.name==='Bình');assert(b);
    await page.getByRole('article',{name:a.name}).getByRole('button',{name:'Loại'}).click();
    await shot('SYS-CUS-10','Chọn loại người đang là liên hệ chính');
    await dialog().getByLabel('Lý do loại người liên hệ').fill('Khách xác nhận A đã nghỉ việc.');
    await shot('SYS-CUS-10','Nhập lý do loại');
    await dialog().getByRole('button',{name:'Xác nhận'}).click();
    await shot('SYS-CUS-10','Xác nhận loại liên hệ chính');
    await page.getByText('Chưa có liên hệ chính',{exact:true}).waitFor();
    await page.getByRole('button',{name:'Đặt người liên hệ chính',exact:true}).click();
    await shot('SYS-CUS-11','Mở danh sách chọn liên hệ chính');
    assert.equal(await dialog().locator('option').filter({hasText:a.name}).count(),0);
    await dialog().getByLabel('Chọn người liên hệ').selectOption(b.id);
    await shot('SYS-CUS-11','Chọn Bình làm người chính');
    await page.screenshot({path:join(dir,'11.12-confirm.png')});
    await dialog().getByRole('button',{name:'Xác nhận'}).click();
    await shot('SYS-CUS-11','Xác nhận thay người liên hệ chính');
    await dialog().waitFor({state:'hidden'});
    assert.equal(await common.inputValue(),'Nháp chung cần giữ');
    const view=await get();assert.deepEqual(view.contacts.filter(p=>p.isPrimary).map(p=>p.id),[b.id]);
    assert(view.customer.history.some(h=>h.action==='Đặt người liên hệ chính'&&h.changes.some(c=>c.before==='Chưa có'&&c.after==='Bình')));
    await page.screenshot({path:join(dir,'11.12-saved.png')});
  });

  await check('Đối chiếu trùng email; sửa đúng ID; thêm người mới làm chính nguyên tử và phát lại đúng kết quả',async()=>{
    const start=await get();
    const request={...expected(start),person:fields('Châu','BINH@example.invalid'),makePrimary:true};
    const key=randomUUID();
    const conflict=ok(await call('POST',root+'/contacts',request,key),409);
    assert.deepEqual(conflict.matches.map(p=>p.id),[b.id]);
    const accepted={...request,confirmedMatches:[b.id]};
    const r=ok(await call('POST',root+'/contacts',accepted,key));
    assert.equal(r.customer.version,start.customer.version+1);
    const c=r.contacts.find(p=>p.name==='Châu');assert(c.isPrimary);
    const replay=ok(await call('POST',root+'/contacts',accepted,key));
    assert.deepEqual(replay,r);
    const read=ok(await call('GET',root+'/receipts/add-person',undefined,key));assert.deepEqual(read.result,r);
    const updated=ok(await call('PUT',root+'/contacts/'+b.id,{...expected(r),person:fields('Bình đã sửa','binh2@example.invalid')}));
    assert.equal(updated.contacts.find(p=>p.id===b.id).name,'Bình đã sửa');
    assert.equal(updated.contacts.find(p=>p.id===c.id).name,'Châu');
  });

  await check('Từ chối ghi đè khi người khác sửa trước, giữ nháp liên hệ và yêu cầu đối chiếu số điện thoại trùng',async()=>{
    await page.getByRole('article',{name:'Bình',exact:true}).getByRole('button',{name:'Sửa'}).click();
    await shot('SYS-CUS-02','Mở biểu mẫu sửa đúng người liên hệ');
    await dialog().getByLabel('Họ và tên').fill('Nháp tên của Bình');
    await shot('SYS-CUS-02','Nhập tên người liên hệ mới');
    const latest=await get();
    const person=latest.contacts.find(p=>p.id===b.id);
    ok(await call('PUT',root+'/contacts/'+b.id,{...expected(latest),person:{...person,phone:'0907654321'}}));
    await dialog().getByRole('button',{name:'Lưu',exact:true}).click();
    await shot('SYS-CUS-02','Lưu sau khi người khác đã sửa');
    await dialog().getByText(/Dữ liệu đã thay đổi/).waitFor();
    assert.equal(await dialog().getByLabel('Họ và tên').inputValue(),'Nháp tên của Bình');
    await dialog().getByRole('button',{name:'Hủy'}).click();
    await shot('SYS-CUS-02','Hủy và quay lại hồ sơ');
    const current=await get();
    const duplicate=ok(await call('POST',root+'/contacts',{...expected(current),person:{...fields('Liên hệ khác',''),phone:'0907654321'}}),409);
    assert.deepEqual(duplicate.matches.map(p=>p.id),[b.id]);
  });

  await check('Hai lần xác nhận cùng phiên bản; người đã loại và người của hồ sơ khác không thể làm chính',async()=>{
    const r=await get();const payload={...expected(r),contactId:b.id};
    const cmds=await Promise.all([call('POST',root+'/contacts/primary',payload),call('POST',root+'/contacts/'+b.id+'/remove',{...expected(r),reason:'Đối chiếu đồng thời'})]);
    assert.deepEqual(cmds.map(x=>x.status).sort(),[200,409]);
    const current=await get();
    for(const id of [a.id,randomUUID()]) assert.equal(ok(await call('POST',root+'/contacts/primary',{...expected(current),contactId:id}),409).code,'CONTACT_NOT_ACTIVE');
    const foreign=await one("INSERT INTO qtkd.customer(customer_name,tax_code,address,legal_representative,contact_name,phone,account_manager_id) VALUES('Khách khác','0201900033','HN','Đại diện','Ngoài hồ sơ','09003',$1) RETURNING customer_id,customer_code",[ids.salesManager]);
    const other=await one('SELECT contact_id FROM qtkd.customer_contact WHERE customer_id=$1',[foreign.customer_id]);
    ok(await call('POST',root+'/contacts/primary',{...expected(current),contactId:other.contact_id}),409);
    ok(await call('GET','/customers/'+foreign.customer_code+'/edit-context'),403);
    ok(await call('PUT','/customers/'+foreign.customer_code+'/contacts/'+other.contact_id,{...expected(current),person:fields('Sai','s@example.invalid')}),403);
  });

  await check('Loại đầu mối cuối khi hồ sơ hết kênh; danh sách rỗng dẫn tới thêm người; lưu hồ sơ chung cần kênh hợp lệ',async()=>{
    const x=await one("INSERT INTO qtkd.customer(customer_name,tax_code,address,legal_representative,account_manager_id) VALUES('An Phú','0201900081','HN','Người đại diện',$1) RETURNING customer_code",[ids.salesStaff]);
    const path='/customers/'+x.customer_code;
    const initial=ok(await call('GET',path+'/edit-context'));
    const withLan=ok(await call('POST',path+'/contacts',{...expected(initial),person:fields('Lan','lan@example.invalid'),makePrimary:true}));
    const removed=ok(await call('POST',path+'/contacts/'+withLan.contacts[0].id+'/remove',{...expected(withLan),reason:'Đã thôi phụ trách'}));
    assert.equal(removed.contacts.length,0);
    const d=removed.customer;
    const draft={name:d.name,address:'Địa chỉ mới',representative:d.representative,contactName:'',contactTitle:'',phone:'',email:'',customerGroup:'',serviceGroups:[]};
    ok(await call('PATCH',path,{draft,baseVersion:d.version,reason:'Cập nhật hồ sơ'}),400);
    await page.goto(base+'/khach-hang/'+x.customer_code+'/chinh-sua');
    await shot('SYS-CUS-11','Mở hồ sơ đã hết người liên hệ');
    await page.getByRole('button',{name:'Đặt người liên hệ chính',exact:true}).click();
    await shot('SYS-CUS-11','Mở lựa chọn liên hệ chính');
    await dialog().getByRole('button',{name:'Thêm người liên hệ'}).click();
    await shot('SYS-CUS-08','Mở biểu mẫu thêm người từ danh sách rỗng');
    await dialog().getByLabel('Họ và tên').fill('Người mới');
    await shot('SYS-CUS-08','Nhập tên người mới');
    await dialog().getByLabel('Số điện thoại liên hệ').fill('090111');
    await shot('SYS-CUS-08','Nhập số điện thoại');
    await dialog().getByRole('button',{name:'Đặt người mới làm liên hệ chính'}).click();
    await shot('SYS-CUS-11','Đặt người mới làm người chính');
    await dialog().getByRole('button',{name:'Xác nhận'}).click();
    await shot('SYS-CUS-11','Xác nhận lựa chọn');
    await dialog().getByRole('button',{name:'Lưu',exact:true}).click();
    await shot('SYS-CUS-11','Lưu liên hệ mới và lựa chọn chính');
    await dialog().waitFor({state:'hidden'});
    const latest=ok(await call('GET',path+'/edit-context'));
    assert.equal(latest.contacts[0].isPrimary,true);
    ok(await call('PATCH',path,{draft:{...draft,contactName:'Người mới'},baseVersion:latest.customer.version,reason:'Đã có số liên hệ của người mới'}));
  });

  await check('Quyền MST riêng lúc mở/lưu, trùng khách Tạm ngưng, giữ số 0 đầu và khôi phục kết quả sau mất phản hồi',async()=>{
    ok(await call('GET',root+'/edit-context?taxOnly=true'),403);
    await permission(true,'customers.change-tax');await permission(false,'customers.update');
    await page.goto(base+'/khach-hang/'+code+'/chinh-sua');
    await shot('SYS-CUS-07','Mở hồ sơ với quyền sửa mã số thuế');
    await page.getByRole('button',{name:'Thay đổi mã số thuế'}).click();
    await shot('SYS-CUS-07','Mở biểu mẫu thay đổi mã số thuế');
    assert(await common.isDisabled());
    const initial=await get();assert.equal(initial.canUpdate,false);
    const old=initial.customer.taxCode;
    ok(await call('GET',root+'/edit-context?contactsOnly=true'),403);
    const foreign=await one("SELECT customer_code FROM qtkd.customer WHERE tax_code='0201900033'");
    ok(await call('GET','/customers/'+foreign.customer_code+'/edit-context?taxOnly=true'),403);
    const tax={expectedTaxCode:old,newTaxCode:'0012345678-001',reason:'Đối chiếu đăng ký',basis:'Hồ sơ ĐKKD số 17',sameEntity:true};
    ok(await call('POST','/customers/'+foreign.customer_code+'/tax-code',tax),403);
    await permission(false,'customers.change-tax');
    ok(await call('POST',root+'/tax-code',tax),403);ok(await call('GET',root+'/edit-context'),403);
    await permission(true,'customers.change-tax');
    const duplicate=await one('SELECT tax_code FROM qtkd.customer WHERE customer_id=$1',[ids.suspendedCustomer]);
    assert.equal(ok(await call('POST',root+'/tax-code',{...tax,newTaxCode:duplicate.tax_code}),409).code,'DUPLICATE_TAX_CODE');
    ok(await call('POST',root+'/tax-code',{...tax,newTaxCode:'001-2345678001'}),400);
    ok(await call('POST',root+'/tax-code',{...tax,sameEntity:false}),400);
    await dialog().getByLabel('Mã số thuế mới').fill(tax.newTaxCode);
    await shot('SYS-CUS-07','Nhập mã số thuế mới');
    await dialog().getByLabel('Lý do thay đổi').fill(tax.reason);
    await shot('SYS-CUS-07','Nhập lý do thay đổi');
    await dialog().getByLabel('Căn cứ đối chiếu').fill(tax.basis);
    await shot('SYS-CUS-07','Nhập căn cứ đối chiếu');
    await dialog().getByLabel('Bên đứng tên').selectOption('same');
    await shot('SYS-CUS-07','Xác nhận bên đứng tên');
    // Drop only the browser response after the real API has committed it.
    await page.route('**/tax-code',async route=>{const actual=await route.fetch();assert.equal(actual.status(),200,await actual.text());await route.abort('failed');},{times:1});
    await dialog().getByRole('button',{name:'Lưu',exact:true}).click();
    await shot('SYS-CUS-07','Lưu thay đổi khi phản hồi mạng bị ngắt');
    await dialog().getByRole('button',{name:'Kiểm tra kết quả và thử lại'}).click();
    await shot('SYS-CUS-07','Kiểm tra kết quả lưu và thử lại');
    await dialog().waitFor({state:'hidden'});
    const saved=await get();assert.equal(saved.customer.taxCode,'0012345678001');assert.equal(saved.customer.code,code);
    assert.equal(saved.customer.history.filter(h=>h.action==='Thay đổi mã số thuế').length,1);
    assert.equal(ok(await call('POST',root+'/tax-code',{...tax,newTaxCode:'0012345679'}),409).code,'TAX_CHANGED');
    await permission(true,'customers.update');
    ok(await call('PATCH',root,{baseVersion:saved.customer.version,draft:{taxCode:'0123456789'},reason:'Sửa thường'}),400);
    await assert.rejects(db.query("UPDATE qtkd.customer SET tax_code='0123456789' WHERE customer_id=$1",[ids.customer]),e=>e.code==='23514');
    assert.deepEqual(await snapshot(),before);
  });

  await check('Thu hồi quyền quản lý sau mở và rollback cả liên hệ, đánh dấu chính, lịch sử, receipt khi lưu audit lỗi',async()=>{
    const current=await get(), key=randomUUID();
    const body={...expected(current),person:fields('Rollback','rollback@example.invalid'),makePrimary:true};
    await permission(false,'customers.update');ok(await call('POST',root+'/contacts',body,key),403);await permission(true,'customers.update');
    await db.query(`CREATE FUNCTION qtkd.s2_fail_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END; $$;
      CREATE TRIGGER s2_fail_audit BEFORE INSERT ON qtkd.audit_log FOR EACH ROW WHEN (NEW.action='CONTACT_PRIMARY') EXECUTE FUNCTION qtkd.s2_fail_audit()`);
    try { const failure=await call('POST',root+'/contacts',body,key);assert(failure.status>=500);
      assert.deepEqual(await get(),current);assert.equal(ok(await call('GET',root+'/receipts/add-person',undefined,key)).result,null);
    } finally {await db.query('DROP TRIGGER s2_fail_audit ON qtkd.audit_log');}
    await db.query("CREATE TRIGGER s2_fail_tax BEFORE INSERT ON qtkd.audit_log FOR EACH ROW WHEN (NEW.action='CUSTOMER_TAX_CHANGED') EXECUTE FUNCTION qtkd.s2_fail_audit()");
    try {
      const taxKey=randomUUID();
      const fail=await call('POST',root+'/tax-code',{expectedTaxCode:current.customer.taxCode,newTaxCode:'0100888801',
        sameEntity:true,reason:'Cập nhật MST',basis:'Bản đối chiếu'},taxKey);
      assert(fail.status>=500); assert.deepEqual(await get(),current);
      assert.equal(ok(await call('GET',root+'/receipts/tax',undefined,taxKey)).result,null);
    } finally {await db.query('DROP TRIGGER s2_fail_tax ON qtkd.audit_log');}
    assert.deepEqual(await snapshot(),before);
  });
}

export async function testPrices({db,one,independent,ids,call,check,page,base,code,dir,shot}) {
  const list='/customers/'+code+'/records/priceLists';
  const prices=async()=>ok(await call('GET',list));
  const ctx=async id=>ok(await call('GET','/prices/'+id+'/revision-context'));
  const acct=await one("SELECT user_account_id AS user_id FROM qtkd.user_account WHERE role='Accountant' LIMIT 1");
  const contact=(await one('SELECT contact_id FROM qtkd.customer_contact WHERE customer_id=$1 AND removed_at IS NULL LIMIT 1',[ids.customer])).contact_id;
  const dialog=()=>page.getByRole('alertdialog');
  let draft,source,body;
  const stmt = async()=>await one("SELECT unit_price::text AS price, amount::text AS amount FROM qtkd.payment_statement_line WHERE payment_statement_line_id=$1",[ids.liftingPaymentLine ?? '00000000-0000-4000-8000-000000005209']);
  const initialMoney=await stmt();

  await check('UI bảng giá lấy dòng thật, mốc theo kỳ 2026-10, lưu dự thảo cùng phạm vi; mở lại bản đang xử lý',async()=>{
    await page.goto(base+'/khach-hang/'+code+'?tab=bang-gia');
    await shot('SYS-PRC-05','Mở danh sách bảng giá của khách hàng');
    await page.getByRole('button',{name:'Tạo phiên bản mới'}).first().click();
    await shot('SYS-PRC-05','Chọn tạo phiên bản mới');
    await dialog().getByText(/Kỳ gần nhất 2026-10/).waitFor();
    assert.equal(await dialog().getByLabel('Ngày bắt đầu').inputValue(),'2026-11-01');
    await dialog().getByLabel('Lý do điều chỉnh').fill('Điều chỉnh đơn giá đã đối chiếu');
    await shot('SYS-PRC-05','Nhập lý do điều chỉnh');
    await dialog().getByLabel(/^Đơn giá/).first().fill('12345.67');
    await shot('SYS-PRC-05','Sửa đơn giá dịch vụ');
    await dialog().getByRole('button',{name:'Lưu dự thảo'}).click();
    await shot('SYS-PRC-05','Lưu dự thảo');
    await dialog().waitFor({state:'hidden'});
    draft=(await prices()).find(v=>v.status==='Draft'); assert(draft);
    source=(await ctx(ids.price)).source;
    assert.equal(draft.sourceId,source.id);assert.equal(draft.version,2);assert.equal(draft.items.length,source.items.length);
    assert(draft.items.some(l=>l.price===12345.67));assert.equal(draft.confirmed,false);
    await page.getByRole('button',{name:'Mở phiên bản'}).click();
    await shot('SYS-PRC-05','Mở lại phiên bản đang xử lý');
    await dialog().getByLabel('Lý do điều chỉnh').waitFor();
    await dialog().getByText(/Kỳ gần nhất 2026-10/).scrollIntoViewIfNeeded();
    await page.screenshot({path:join(dir,'price-version.png')});
    await dialog().getByRole('button',{name:'Đóng',exact:true}).last().click();
    await shot('SYS-PRC-05','Đóng dự thảo');
    assert.deepEqual(await stmt(),initialMoney);
  });

  await check('Căn cứ ngày không giả lập khi mất nguồn; lỗi giữ dự thảo; gửi đề nghị kỳ đã tính đến Kế toán đúng một lần',async()=>{
    const ref={period:'2026-10',serviceId:ids.lifting,reason:'Yêu cầu giá hồi tố',basis:'Đề nghị của khách ngày 31/10'};
    const key=randomUUID();
    assert.equal(ok(await call('POST','/prices/'+ids.price+'/accounting-requests',{...ref,period:'2099-01'}),409).code,'PRICE_PERIOD_NOT_BILLED');
    ok(await call('POST','/prices/'+ids.price+'/accounting-requests',ref,key),204);
    ok(await call('POST','/prices/'+ids.price+'/accounting-requests',ref,key),204);
    assert.equal((await one("SELECT count(*)::int n FROM qtkd.notification WHERE recipient_id=$1 AND source_event_key LIKE 'price:refer:%'",[acct.user_id])).n,1);
    const item = source.items.find(line => line.serviceId === ids.lifting);
    const notice = await one("SELECT content FROM qtkd.notification WHERE recipient_id=$1 AND source_event_key LIKE 'price:refer:%'", [acct.user_id]);
    assert(notice.content.includes(' · ' + item.name + '. '));
    assert(!notice.content.includes(ref.serviceId));

    await page.getByRole('button', { name: 'Mở phiên bản' }).click();
    await shot('SYS-PRC-06','Mở phiên bản để đối chiếu căn cứ ngày');
    await dialog().getByRole('button', { name: 'Đề nghị Kế toán xử lý kỳ đã tính' }).click();
    await shot('SYS-PRC-06','Mở đề nghị Kế toán xử lý kỳ đã tính');
    await dialog().getByLabel('Kỳ tính phí').fill('2099-01');
    await shot('SYS-PRC-06','Nhập kỳ chưa phát sinh dòng phí');
    await dialog().getByRole('combobox', { name: /^Dịch vụ/ }).selectOption(ref.serviceId);
    await shot('SYS-PRC-06','Chọn dịch vụ cần rà soát');
    await dialog().getByLabel('Lý do đề nghị').fill(ref.reason);
    await shot('SYS-PRC-06','Nhập lý do đề nghị');
    await dialog().getByLabel('Căn cứ đề nghị').fill(ref.basis);
    await shot('SYS-PRC-06','Nhập căn cứ đề nghị');
    const submitReferral = dialog().getByRole('button', { name: 'Chuyển Kế toán' });
    const priorError = dialog().getByText('Chưa có dòng tính phí dùng giá này cho dịch vụ và kỳ đã chọn.');
    const expectFeedbackInView = async locator => {
      const element = await locator.elementHandle();
      try {
        await page.waitForFunction(node => {
          const rect = node.getBoundingClientRect();
          const x = rect.left + rect.width / 2;
          return [rect.top + 1, rect.bottom - 1].every(y => node.contains(document.elementFromPoint(x, y)));
        }, element, { timeout: 5000 });
      } finally {
        await element.dispose();
      }
    };
    await submitReferral.click();
    await shot('SYS-PRC-06','Gửi đề nghị và xem lỗi kỳ chưa tính');
    await expectFeedbackInView(priorError);
    await dialog().getByLabel('Kỳ tính phí').fill(ref.period);
    await shot('SYS-PRC-06','Sửa thành kỳ đã có dòng tính phí');
    await submitReferral.click();
    await shot('SYS-PRC-06','Chuyển đề nghị hợp lệ đến Kế toán');
    await expectFeedbackInView(dialog().getByText('Đã chuyển đề nghị đến Kế toán.'));
    assert.equal(await priorError.count(), 0);
    await dialog().getByRole('button', { name: 'Đóng', exact: true }).last().click();
    await shot('SYS-PRC-06','Đóng biểu mẫu đề nghị');
    await db.query('ALTER TABLE qtkd.payment_statement_line RENAME TO s2_temporarily_unavailable');
    try {assert.equal(ok(await call('GET','/prices/'+draft.id+'/revision-context'),503).code,'BILLING_SOURCE_UNAVAILABLE');
      await page.getByRole('button',{name:'Mở phiên bản'}).click();
      await shot('SYS-PRC-06','Mở phiên bản khi nguồn dữ liệu kỳ tính phí tạm mất');
      await page.getByText(/Chưa xác minh được nguồn kỳ tính phí/).first().waitFor();
    } finally {await db.query('ALTER TABLE qtkd.s2_temporarily_unavailable RENAME TO payment_statement_line');}
  });

  await testPriceLifecycle(arguments[0]);
}
