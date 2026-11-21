// Browser -> real API/EF/worker, using a test-only verification source in WebApplicationFactory.
// Never starts against production or reads Supabase configuration.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { mkdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
const env = process.env;
const base = env.QTKD_UI_BASE;
const port = Number(env.QTKD_CUSTOMER_TEST_PORT);
if (env.QTKD_CUSTOMER_TEST_DISPOSABLE !== 'true' || env.QTKD_CUSTOMER_UI_ENABLED !== 'true'
    || base !== 'http://localhost:5175' || !env.QTKD_UI_CUSTOMER || !env.QTKD_UI_ARTIFACTS
    || !Number.isInteger(port) || port < 1024 || port > 65535)
  throw new Error('An explicit disposable customer browser fixture is required.');
const { chromium } = createRequire(import.meta.url)(env.QTKD_PLAYWRIGHT_PACKAGE);
const { Client } = createRequire(new URL('../../DB/package.json', import.meta.url))('pg');
const db = new Client({ host: '127.0.0.1', port, database: 'qtkdtest', user: 'postgres', password: 'qtkd-test-only' });
const output = env.QTKD_UI_ARTIFACTS; await mkdir(output, { recursive: true });
const browser = await chromium.launch({ executablePath: env.QTKD_BROWSER_PATH, headless: true });
const code = env.QTKD_UI_CUSTOMER; const checks = []; const errors = []; let active;
async function check(name, body) { await body(); checks.push({ name, passed: true }); console.log('PASS ' + name); }
async function login(username) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
  await context.route(/https:\/\/(fonts\.googleapis\.com|fonts\.gstatic\.com)\//, route => route.abort());
  const page = await context.newPage(); page.setDefaultTimeout(15000); page.on('pageerror', e => errors.push(e.message));
  active = page;
  await page.goto(base + '/dang-nhap'); await page.locator('[name="username"]').fill(username);
  await page.locator('[name="password"]').fill('Customer.Test@2026');
  const response = page.waitForResponse(r => new URL(r.url()).pathname === '/api/v1/auth/login' && r.request().method() === 'POST');
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  const result = await response;
  assert.equal(result.status(), 200, 'Test-host login must succeed: ' + (result.status() === 200 ? '' : await result.text()));
  await page.waitForURL(u => !u.pathname.includes('dang-nhap')); return page;
}
try {
  await db.connect(); const manager = await login(env.QTKD_UI_MANAGER); const staff = await login(env.QTKD_UI_STAFF); active = manager;
  const current = (await db.query('SELECT * FROM qtkd.customer WHERE customer_code=$1', [code])).rows[0];
  await check('staff cannot suspend an assigned customer', async () => {
    await staff.goto(base + '/khach-hang/' + code + '/tam-ngung');
    await staff.getByText('Bạn không có quyền tạm ngưng khách hàng này', { exact: true }).waitFor();
  });
  let suspended, reactivated;
  await check('notification recording failure before commit preserves customer, review and retry data', async () => {
    await manager.goto(base + '/khach-hang/' + code + '/tam-ngung');
    await manager.getByLabel('Nhóm lý do', { exact: false }).selectOption('KHAC');
    await manager.getByLabel('Nội dung cụ thể', { exact: false }).fill('Tạm ngưng theo kiểm thử nguồn có kiểm soát');
    const reviewing = manager.waitForResponse(r => new URL(r.url()).pathname.endsWith('/suspension-review'));
    await manager.getByRole('button', { name: 'Tiếp tục rà soát', exact: true }).click();
    const review = await (await reviewing).json(); assert.deepEqual(review.items, []); assert.deepEqual(review.failedKinds, []);
    await manager.getByRole('heading', { name: 'Hồ sơ và công việc bị ảnh hưởng', exact: true }).waitFor();
    await manager.screenshot({ path: join(output, 'complete-review-no-records.png'), fullPage: true });
    const recipients = (await db.query("UPDATE qtkd.user_account SET status='Disabled' WHERE status='Active' AND department_id IN (SELECT department_id FROM qtkd.department WHERE code='KTOAN') RETURNING user_account_id")).rows.map(r=>r.user_account_id);
    try {
      await manager.getByRole('button', { name: 'Xác nhận tạm ngưng', exact: true }).click();
      const response = manager.waitForResponse(r => new URL(r.url()).pathname.endsWith('/suspend') && r.request().method() === 'POST');
      await manager.getByRole('alertdialog').getByRole('button', { name: 'Xác nhận tạm ngưng', exact: true }).click();
      const result = await response; assert.equal(result.status(),503); assert.equal((await result.json()).code,'NOTIFICATION_RECIPIENTS_UNAVAILABLE');
      await manager.getByText('Chưa ghi nhận được thông báo', { exact: true }).waitFor();
      assert.equal(await manager.getByRole('alertdialog').count(),0);
      await manager.getByText('Tạm ngưng theo kiểm thử nguồn có kiểm soát', { exact: true }).first().waitFor();
      const saved=(await db.query('SELECT status,version FROM qtkd.customer WHERE customer_id=$1',[current.customer_id])).rows[0];
      assert.equal(saved.status,'Active'); assert.equal(saved.version,current.version);
      assert.equal(Number((await db.query('SELECT count(*) n FROM qtkd.customer WHERE customer_id=$1 AND status_decision_id IS NOT NULL',[current.customer_id])).rows[0].n),0);
      await manager.screenshot({path:join(output,'notification-error-preserves-review.png'),fullPage:true});
    } finally { await db.query("UPDATE qtkd.user_account SET status='Active' WHERE user_account_id=ANY($1::uuid[])",[recipients]); }
  });
  await check('manager can retry and suspend with a complete empty review and no area or contract prerequisite', async () => {
    await manager.getByRole('button', { name: 'Xác nhận tạm ngưng', exact: true }).click();
    const response = manager.waitForResponse(r => new URL(r.url()).pathname.endsWith('/suspend') && r.request().method() === 'POST');
    await manager.getByRole('alertdialog').getByRole('button', { name: 'Xác nhận tạm ngưng', exact: true }).click();
    const result = await response; assert.equal(result.status(), 200); suspended = await result.json();
    assert.equal(suspended.customer.status, 'suspended'); assert.equal(suspended.customer.version, current.version + 1);
    await manager.waitForURL(u => u.pathname === '/khach-hang/' + code);
    await manager.getByText('Tạm ngưng', { exact: true }).first().waitFor();
    await manager.screenshot({ path: join(output, 'suspended-success.png'), fullPage: true });
  });
  await check('staff cannot reactivate after the manager suspension', async () => {
    await staff.goto(base + '/khach-hang/' + code + '/kich-hoat-lai');
    await staff.getByText('Bạn không có quyền kích hoạt lại khách hàng này', { exact: true }).waitFor();
  });
  await check('manager reactivates after verified conditions and the UI shows the active customer', async () => {
    await manager.goto(base + '/khach-hang/' + code + '/kich-hoat-lai');
    await manager.getByLabel('Lý do kích hoạt lại', { exact: false }).fill('Nguồn kiểm thử xác nhận đủ điều kiện tiếp tục');
    const response = manager.waitForResponse(r => new URL(r.url()).pathname.endsWith('/reactivate') && r.request().method() === 'POST');
    await manager.getByRole('button', { name: 'Xác nhận kích hoạt lại', exact: true }).click();
    const result = await response; assert.equal(result.status(), 200); reactivated = await result.json();
    assert.equal(reactivated.customer.status, 'active'); assert.equal(reactivated.customer.version, current.version + 2);
    assert.equal(reactivated.customer.statusDecisions.length, 2);
    await manager.waitForURL(u => u.pathname === '/khach-hang/' + code);
    await manager.getByText('Hoạt động', { exact: true }).first().waitFor();
    await manager.screenshot({ path: join(output, 'reactivated-success.png'), fullPage: true });
  });
  await check('database keeps the latest decision on customer, both in audit, and replay receipts with no duplicate notifications', async () => {
    const latest = (await db.query('SELECT status_decision_type FROM qtkd.customer WHERE customer_id=$1', [current.customer_id])).rows[0];
    assert.equal(latest.status_decision_type, 'Reactivate');
    const receipts = (await db.query("SELECT * FROM qtkd.idempotency_request WHERE response->>'customerId'=$1", [current.customer_id])).rows;
    assert.equal(receipts.length, 2); assert.deepEqual(receipts.map(r => r.operation).sort(), ['customer:reactivate', 'customer:suspend']);
    const audit = (await db.query("SELECT * FROM qtkd.audit_log WHERE entity_id=$1 AND action IN ('CUSTOMER_SUSPENDED','CUSTOMER_REACTIVATED')", [current.customer_id])).rows;
    assert.equal(audit.length, 2); assert(audit.every(a => a.value_before && a.value_after && a.ip_address));
    const notices = (await db.query('SELECT * FROM qtkd.notification WHERE record_id=$1', [current.customer_id])).rows;
    assert.equal(new Set(notices.map(n => n.source_event_key)).size, 2);
    assert.equal(new Set(notices.map(n => n.source_event_key + ':' + n.recipient_id)).size, notices.length);
    const stored = (await db.query('SELECT * FROM qtkd.customer WHERE customer_id=$1', [current.customer_id])).rows[0];
    assert.equal(stored.status, 'Active'); assert.equal(stored.created_at, null); assert.equal(stored.created_by, null);
    await manager.getByRole('tab', { name: 'Lịch sử', exact: true }).click();
    await manager.getByText('Chưa có lịch sử tạo hoặc cập nhật thông tin được ghi nhận.', { exact: true }).waitFor();
    await manager.getByRole('heading', { name: 'Lịch sử trạng thái', exact: true }).waitFor();
    await manager.screenshot({ path: join(output, 'status-history-no-fabricated-profile.png'), fullPage: true });
  });
  await check('shared worker publishes the reactivation notice and staff can open it with current access', async () => {
    const decision = (await db.query("SELECT status_decision_id FROM qtkd.customer WHERE customer_id=$1 AND status_decision_type='Reactivate'", [current.customer_id])).rows[0];
    let notification;
    for (let i = 0; i < 40; i++) {
      notification = (await db.query(`SELECT n.notification_id FROM qtkd.notification n JOIN qtkd.user_account u ON u.user_account_id=n.recipient_id
        WHERE u.username=$1 AND n.source_event_key=$2 AND n.send_status='Sent'`, [env.QTKD_UI_STAFF, 'customer:decision:' + decision.status_decision_id])).rows[0];
      if (notification) break; await new Promise(resolve => setTimeout(resolve, 250));
    }
    assert(notification); active = staff;
    await staff.goto(base + '/thong-bao/' + notification.notification_id);
    await staff.waitForURL(u => u.pathname === '/khach-hang/' + code);
    await staff.getByRole('heading', { name: 'Khách kiểm thử', exact: true }).waitFor();
    assert.equal((await db.query('SELECT is_read FROM qtkd.notification WHERE notification_id=$1', [notification.notification_id])).rows[0].is_read, true);
    await staff.screenshot({ path: join(output, 'shared-notification-success.png'), fullPage: true });
  });
  assert.deepEqual(errors, []); console.log('PASS both status directions from UI through API to PostgreSQL with a test-only source: ' + code);
} catch (error) {
  checks.push({ passed: false, detail: error.message });
  await active?.screenshot({ path: join(output, 'failed-status-flow.png'), fullPage: true }); throw error;
} finally {
  await writeFile(join(output, 'status-success-report.json'), JSON.stringify({ source: 'controlled source only in test factory; actual UI, HTTP, EF and worker on disposable PostgreSQL', customer: code, errors, checks }, null, 2));
  await browser.close(); await db.end();
}
