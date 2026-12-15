import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { mkdtemp, readFile, readdir, realpath, rm } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';
import { hash } from 'bcryptjs';
import pg from 'pg';
import { verifyOutputFilters } from './outputs-filters.mjs';
import { verifyPreparationUi } from './outputs-preparation-ui.mjs';
import { captureOutputUi, verifyOutputsUi } from './outputs-ui.mjs';
import { verifyOutputUnlocks } from './outputs-unlocks.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url));
const infrastructure = join(root, 'backend/src/QTKD.Infrastructure/Persistence');
const migrations = join(infrastructure, 'Migrations/Sql');
const { ids, tables } = JSON.parse(await readFile(join(infrastructure, 'Seed/demo-seed.json'), 'utf8'));
const signing = {
  ...tables.signing_session.find(session => session.contract_id === ids.contract),
  customer_signed_at: '2026-11-06T02:15:00Z', company_signed_at: '2026-11-06T02:30:00Z',
  result_at: '2026-11-06T02:31:00Z',
};
const nativePort = process.env.QTKD_OUTPUTS_POSTGRES_PORT;
if (nativePort && (!/^\d{4,5}$/.test(nativePort) || Number(nativePort) > 65535))
  throw new Error('QTKD_OUTPUTS_POSTGRES_PORT must be a loopback test server port.');
const nativeName = `qtkd_outputs_${randomBytes(10).toString('hex')}`;
const pgConfig = { host: '127.0.0.1', port: Number(nativePort), user: 'postgres', connectionTimeoutMillis: 5000 };
const bootstrap = nativePort ? new pg.Client({ ...pgConfig, database: 'postgres' }) : null;
if (bootstrap) {
  await bootstrap.connect();
  await bootstrap.query(`CREATE DATABASE ${nativeName}`);
}
const nativeDb = bootstrap ? new pg.Client({ ...pgConfig, database: nativeName }) : null;
if (nativeDb) await nativeDb.connect();
const db = nativeDb ? {
  query: (sql, values) => nativeDb.query(sql, values),
  exec: sql => nativeDb.query(sql),
  close: () => nativeDb.end(),
} : await PGlite.create();
const documents = await mkdtemp(join(tmpdir(), 'qtkd-outputs-'));
const password = `Aa1!${randomBytes(14).toString('hex')}`;
const playwright = process.env.QTKD_PLAYWRIGHT_MODULE;
let socket, api, logs = '';

function freePort() {
  const listener = createServer();
  return new Promise((resolve, reject) => {
    listener.on('error', reject);
    listener.listen(0, '127.0.0.1', () => {
      const { port } = listener.address();
      listener.close(() => resolve(port));
    });
  });
}

async function insertFixture(table, row) {
  const columns = Object.keys(row).map(name => `"${name}"`).join(', ');
  await db.query(`INSERT INTO qtkd."${table}" (${columns})
    SELECT ${columns} FROM jsonb_populate_record(NULL::qtkd."${table}", $1::jsonb)`, [JSON.stringify(row)]);
}

async function insertPaymentStatementFixture({
  id = randomUUID(),
  code,
  billingPeriod,
  volumePeriodId,
  volumeLineId,
  volumePeriodVersionId = null,
  createdBy = ids.accountant,
  status = 'Issued',
  createdAt = new Date().toISOString(),
}) {
  const draft = {
    ...tables.payment_statement[0],
    payment_statement_id: id,
    payment_statement_code: code,
    billing_period: billingPeriod,
    volume_period_id: volumePeriodId,
    created_by: createdBy,
    created_by_role: createdBy === ids.accountingReviewer ? 'AccountingManager' : 'Accountant',
    created_at: createdAt,
    status: 'Draft',
    is_locked: false,
    issued_at: null,
    issued_by: null,
    issued_file_id: null,
    issued_file_sha256: null,
  };
  if (volumePeriodVersionId) draft.volume_period_version_id = volumePeriodVersionId;
  else delete draft.volume_period_version_id;
  await insertFixture('payment_statement', draft);
  if (volumeLineId) {
    await insertFixture('payment_statement_line', {
      ...tables.payment_statement_line[0],
      payment_statement_line_id: randomUUID(),
      payment_statement_id: id,
      volume_line_id: volumeLineId,
    });
  }
  if (status === 'Issued') {
    const fileId = randomUUID();
    await insertFixture('attachment', {
      attachment_id: fileId,
      record_type: 'PaymentStatement',
      payment_statement_id: id,
      file_name: `${code}-signed.pdf`,
      file_path: `payments/${code}-signed.pdf`,
      file_size: 1024,
      content_type: 'application/pdf',
      uploaded_by: createdBy,
      uploaded_at: createdAt,
    });
    await db.query(
      `UPDATE qtkd.payment_statement
       SET status = 'Issued', is_locked = true, issued_at = $1, issued_by = $2, issued_file_id = $3, issued_file_sha256 = $4
       WHERE payment_statement_id = $5`,
      [createdAt, createdBy, fileId, 'A'.repeat(64), id],
    );
  } else if (status !== 'Draft') {
    await db.query('UPDATE qtkd.payment_statement SET status = $1 WHERE payment_statement_id = $2', [status, id]);
  }
  return id;
}

async function seed() {
  const passwordHash = await hash(password, 12);
  for (const table of ['department', 'user_account', 'service', 'area', 'customer', 'contract',
    'area_service', 'area_assignment', 'contract_item', 'volume_period', 'volume_line']) {
    for (const original of tables[table]) {
      const row = { ...original };
      if (table === 'department') delete row.manager_id;
      if (table === 'user_account') {
        row.password_hash = passwordHash;
        row.must_change_password = false;
        // Seed before 20261212000300_AccountingManagerRole.sql runs; let 20261212000400_AccountingManagerPermissions.sql upgrade KTOAN manager.
        if (row.role === 'AccountingManager') row.role = 'Accountant';
      }
      await insertFixture(table, row);
    }
  }
  for (const department of tables.department)
    if (department.manager_id) await db.query('UPDATE qtkd.department SET manager_id=$1 WHERE department_id=$2', [department.manager_id, department.department_id]);
  const signedFile = tables.attachment.find(file => file.attachment_id === signing.signed_file_id);
  await insertFixture('attachment', { ...signedFile, uploaded_at: signing.company_signed_at });
  await insertFixture('signing_session', signing);
}

function entry(sourceKey, patch = {}) {
  return { serviceId: ids.lifting, areaId: ids.block, quantity: 24, unit: 'TEU', performedAt: '2026-11-06T09:30:00+07:00', sourceKey, ...patch };
}

function payload(data, fileCount = 1) {
  const form = new FormData();
  form.set('payload', JSON.stringify(data));
  for (let index = 0; index < fileCount; index++)
    form.set(`file-${index}`, new Blob(['%PDF-1.7\nDisposable test evidence']), `evidence-${index}.pdf`);
  return form;
}

async function browserFlow(port, apiPort, fixtures) {
  const { chromium } = await import(pathToFileURL(playwright).href);
  const vite = spawn(process.execPath, [join(root, 'frontend/node_modules/vite/bin/vite.js'),
    '--host', '127.0.0.1', '--port', String(port), '--strictPort'], {
    cwd: join(root, 'frontend'), windowsHide: true, stdio: ['ignore','pipe','pipe'],
    env: { ...process.env, QTKD_API_PROXY: `http://127.0.0.1:${apiPort}` },
  });
  const url = `http://127.0.0.1:${port}`;
  const pageErrors = [];
  let uiLog = '';
  const capture = chunk => { uiLog = (uiLog + chunk).slice(-4000); };
  vite.stdout.on('data', capture); vite.stderr.on('data', capture);
  let browser;
  try {
    for (let attempt = 0; ; attempt++) {
      if (await fetch(url).then(result => result.ok, () => false)) break;
      if (attempt >= 299 || vite.exitCode !== null) throw new Error('Vite did not start. ' + uiLog);
      await new Promise(resolve => setTimeout(resolve, 100));
    }
    browser = await chromium.launch({ executablePath: process.env.QTKD_BROWSER_EXECUTABLE, headless: true });
    async function open(id, path) {
      const page = await browser.newPage({ viewport: { width: 1440, height: 1080 }, locale: 'vi-VN', timezoneId: 'Asia/Ho_Chi_Minh' });
      page.setDefaultTimeout(15_000);
      page.on('pageerror', error => pageErrors.push(error.message));
      page.on('response', async response => {
        if (response.url().includes('/api/v1/outputs') && !response.ok()) {
          const body = await response.text().catch(() => 'unavailable');
          console.error('UI output request failed:', response.status(), new URL(response.url()).pathname + new URL(response.url()).search, body);
          let trace;
          try { trace = JSON.parse(body).traceId; } catch { return; }
          if (trace) for (const line of logs.split('\n').filter(line => line.includes(trace) && line.includes('"LogLevel":"Error"'))) {
            try { console.error('UI API diagnostic:', JSON.parse(line).Exception?.split('\n').slice(0, 14).join('\n')); } catch { /* partial log line */ }
          }
        }
      });
      await page.goto(url + path);
      await page.locator('input[name=username]').fill(tables.user_account.find(user => user.user_account_id === id).username);
      await page.locator('input[name=password]').fill(password);
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      return page;
    }
    if (fixtures.preparationOnly) {
      const page = await open(ids.operationsStaff, '/san-luong/ky');
      await verifyPreparationUi(page, url);
      assert.deepEqual(pageErrors, []);
      console.log('PASS browser OUT preparation: contract groups, filters, navigation, submission and refresh.');
      return;
    }
    const page = await open(ids.operationsStaff, '/san-luong/ghi-nhan');
    await page.getByRole('heading', { name: 'Ghi nhận sản lượng', exact: true }).waitFor();
    await page.getByRole('combobox', { name: /^Khách hàng/ }).selectOption(ids.customer);
    await page.getByRole('combobox', { name: /^Hợp đồng/ }).selectOption(ids.contract);
    await page.getByLabel('Kỳ ghi nhận *').fill('2027-01');
    await page.getByLabel('Thời điểm phát sinh (UTC+7) *').fill('2027-01-06T09:30:37');
    await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).selectOption(ids.lifting);
    await page.getByLabel('Số lượng *').fill('11');
    await page.getByRole('combobox', { name: /^Khu vực/ }).selectOption(ids.block);
    await page.getByLabel('Mã dòng chứng từ *').fill('BROWSER-OUT-01');
    await page.getByLabel('Đính kèm chứng từ *').setInputFiles({
      name: 'browser.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nBrowser test'),
    });
    await page.getByRole('button', { name: 'Xem', exact: true }).click();
    await page.getByRole('alertdialog').waitFor();
    await page.getByRole('button', { name: 'Đóng', exact: true }).last().click();
    await page.getByText('Đăng nhập thành công', { exact: true }).waitFor({ state: 'hidden', timeout: 10000 });
    await captureOutputUi(page, 'outputs-entry');
    await page.getByRole('button', { name: 'Kiểm tra dữ liệu' }).click();
    await page.getByRole('button', { name: 'Xác nhận ghi nhận' }).click();
    await page.getByRole('heading', { name: 'Chi tiết sản lượng' }).waitFor();
    await page.getByRole('link', { name: 'Điều chỉnh', exact: true }).click();
    assert.equal(await page.getByLabel('Thời điểm phát sinh (UTC+7) *').inputValue(), '2027-01-06T09:30:37');
    await page.getByLabel('Số lượng *').fill('13');
    await page.getByLabel('Lý do điều chỉnh *').fill('Đối chiếu lại phiếu');
    await page.getByLabel('Đính kèm căn cứ *').setInputFiles({
      name: 'correction.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nBrowser correction'),
    });
    await page.getByRole('button', { name: 'Rà soát điều chỉnh', exact: true }).waitFor({ state: 'visible' });
    await page.waitForFunction(() => [...document.querySelectorAll('button')].some(b => b.textContent === 'Rà soát điều chỉnh' && !b.disabled));
    await captureOutputUi(page, 'outputs-adjustment');
    await page.getByRole('button', { name: 'Rà soát điều chỉnh' }).click();
    await page.getByRole('button', { name: 'Lưu điều chỉnh' }).click();
    await page.getByRole('heading', { name: 'Điều chỉnh đã thực hiện' }).waitFor();
    const detailPath = new URL(page.url()).pathname;
    await page.getByRole('link', { name: 'Chuẩn bị khóa kỳ', exact: true }).click();
    const code = tables.contract.find(c => c.contract_id === ids.contract).contract_code;
    const group = page.locator('details.out-contract-periods').filter({ hasText: code }).first();
    await group.waitFor();
    if (!(await group.evaluate(el => el.open))) await group.locator('summary').click();
    await group.getByRole('row').filter({ hasText: '01/2027' }).getByRole('link', { name: 'Xem kỳ' }).click();
    await page.getByRole('button', { name: 'Hoàn tất và chuyển xem xét' }).click();
    await page.getByText('Chờ xem xét', { exact: true }).first().waitFor();
    const manager = await open(ids.operationsManager, '/san-luong/ky/cho-xem-xet');
    await manager.getByRole('row').filter({ hasText: '01/2027' }).getByRole('link', { name: 'Xem xét' }).click();
    await manager.getByRole('button', { name: 'Xác nhận khóa kỳ' }).click();
    await manager.getByRole('button', { name: 'Xác nhận khóa', exact: true }).click();
    await manager.getByRole('heading', { name: 'Thông tin chốt kỳ' }).waitFor();
    const accounting = await open(ids.accountant, detailPath);
    await accounting.getByRole('heading', { name: 'Chi tiết sản lượng' }).waitFor();
    await accounting.getByText('Đã khóa', { exact: true }).first().waitFor();
    assert.equal(await accounting.getByRole('link', { name: 'Điều chỉnh', exact: true }).count(), 0);
    const [download] = await Promise.all([
      accounting.waitForEvent('download'), accounting.getByRole('button', { name: 'Tải xuống' }).first().click(),
    ]);
    assert(download.suggestedFilename().endsWith('.pdf'));
    const periodPage = new URL(manager.url()).pathname;
    await captureOutputUi(manager, 'out-s3-01-locked-period');
    const director = await open(ids.boardMember, '/');
    const queueCard = director.locator('section.out-s3-card').filter({
      has: director.getByRole('heading', { name: 'Đề nghị mở khóa chờ phê duyệt', exact: true }),
    });
    await queueCard.getByText('Chưa có đề nghị mở khóa nào chờ bạn xem xét.').waitFor();
    await captureOutputUi(director, 'out-10-a2-queue-empty');
    const stalePending = (await db.query("SELECT public_code FROM qtkd.output_unlock WHERE status='Stale' AND decided_at IS NULL ORDER BY submitted_at DESC LIMIT 1")).rows[0];
    assert(stalePending);
    await director.goto(url + '/san-luong/de-nghi-mo-khoa');
    await director.getByRole('heading', { name: '0 đề nghị chờ phê duyệt' }).waitFor();
    assert.equal(await director.getByRole('link', { name: stalePending.public_code, exact: true }).count(), 0);
    await director.getByRole('tab', { name: /^Tất cả/ }).click();
    await director.getByRole('checkbox', { name: 'Chỉ hiện hồ sơ cần rà soát' }).check();
    await director.getByRole('link', { name: stalePending.public_code, exact: true }).click();
    await director.getByText(/Chưa có quyết định\. Hồ sơ không còn nằm trong hàng chờ phê duyệt/).waitFor();
    assert.equal(await director.getByRole('button', { name: 'Chấp thuận', exact: true }).count(), 0);
    assert.equal(await director.getByRole('button', { name: 'Từ chối', exact: true }).count(), 0);
    await captureOutputUi(director, 'hotfix-753-stale-undecided');
    await director.goto(url + '/');
    await queueCard.getByText('Chưa có đề nghị mở khóa nào chờ bạn xem xét.').waitFor();
    await manager.getByRole('link', { name: 'Lập đề nghị mở khóa', exact: true }).click();
    await manager.getByRole('checkbox').first().check();
    await manager.getByLabel('Nội dung sai lệch *').fill('Số lượng trên phiếu đã được đối chiếu lại');
    await manager.getByLabel('Lý do *', { exact: true }).fill('Sửa số lượng');
    await manager.getByLabel('Căn cứ điều chỉnh *').fill('Biên bản đối chiếu');
    await manager.getByLabel('Phạm vi dự kiến thay đổi *').fill('Một dòng');
    await manager.getByRole('button', { name: 'Lưu nháp', exact: true }).click();
    await manager.getByText(/Đã lưu nháp lúc/).waitFor();
    await manager.reload();
    await manager.getByText(/Đã khôi phục bản nháp/).waitFor();
    assert.equal(await manager.getByLabel('Lý do *', { exact: true }).inputValue(), 'Sửa số lượng');
    await manager.getByText('Chưa có bảng thanh toán dùng dữ liệu này.').waitFor();
    await manager.getByLabel('Ảnh hưởng dự kiến *').fill('Chưa có bảng thanh toán');
    const proof = { name: 'same.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nDraft evidence') };
    await manager.getByLabel('Chứng từ giải trình', { exact: true }).setInputFiles([proof, proof]);
    const savedFiles = manager.waitForResponse(response => response.url().includes('/drafts/') && response.request().method() === 'PUT' && response.ok());
    await manager.getByRole('button', { name: 'Lưu nháp', exact: true }).click();
    await savedFiles;
    await manager.reload();
    await manager.getByText(/Đã khôi phục bản nháp/).waitFor();
    assert.equal(await manager.getByText('Cần chọn lại tệp từ bản nháp', { exact: true }).count(), 2);
    assert(await manager.getByRole('button', { name: 'Trình Ban Giám đốc' }).isDisabled());
    await manager.getByLabel('Chứng từ giải trình', { exact: true }).setInputFiles({ name: 'bad.exe', mimeType: 'application/octet-stream', buffer: Buffer.from('invalid') });
    await manager.getByRole('alert').filter({ hasText: 'bad.exe' }).waitFor();
    assert.equal(await manager.getByText('Cần chọn lại tệp từ bản nháp', { exact: true }).count(), 2);
    await manager.getByRole('button', { name: 'Xóa tệp 3: bad.exe' }).click();
    await manager.getByRole('button', { name: 'Xóa tệp 1: same.pdf' }).click();
    await manager.getByLabel('Thay tệp 1: same.pdf', { exact: true }).setInputFiles({ ...proof, name: 'replaced.pdf' });
    assert.equal(await manager.getByText('Cần chọn lại tệp từ bản nháp', { exact: true }).count(), 0);
    await manager.getByLabel('Chứng từ giải trình', { exact: true }).setInputFiles({ ...proof, name: 'large.pdf', buffer: Buffer.alloc(20 * 1024 * 1024 + 1) });
    await manager.getByRole('alert').filter({ hasText: 'large.pdf' }).waitFor();
    assert(await manager.getByRole('button', { name: 'Trình Ban Giám đốc' }).isDisabled());
    await captureOutputUi(manager, 'hotfix-753-file-validation');
    await manager.getByRole('button', { name: 'Xóa tệp 2: large.pdf' }).click();
    await manager.getByRole('button', { name: 'Xóa tệp 1: replaced.pdf' }).click();
    assert.equal(await manager.getByLabel('Lý do *', { exact: true }).inputValue(), 'Sửa số lượng');
    assert.equal(await manager.getByLabel('Ảnh hưởng dự kiến *').inputValue(), 'Chưa có bảng thanh toán');
    await captureOutputUi(manager, 'out-s3-02-restored-draft');

    const paymentId = await insertPaymentStatementFixture({
      code: 'BTT-2027-101',
      billingPeriod: '2027-01',
      volumePeriodId: periodPage.split('/').at(-1),
      volumeLineId: detailPath.split('/').at(-1),
      createdBy: ids.accountingReviewer,
      status: 'Issued',
    });
    const round1Id = randomUUID();
    const round1Date = new Date().toISOString();
    await insertFixture('approval_round', {
      approval_round_id: round1Id, record_type: 'PaymentStatement', payment_statement_id: paymentId,
      record_version: 1, round_no: 1, submitted_by: ids.accountingReviewer, submitted_at: round1Date,
      result: 'Completed', ended_at: round1Date, record_snapshot: {},
    });
    await insertFixture('approval_step', {
      approval_step_id: randomUUID(), approval_round_id: round1Id, step_name: 'Duyệt kế toán', step_order: 1,
      assignee_id: ids.accountant, assigned_at: round1Date, accepted_at: round1Date,
      step_status: 'Completed', decision: 'Approve', comment: 'Đã đối chiếu', decided_by: ids.accountant, decided_at: round1Date,
    });
    await manager.getByRole('checkbox').first().uncheck();
    await manager.getByRole('checkbox').first().check();
    const impactRow = manager.getByRole('row').filter({ hasText: paymentId });
    await impactRow.getByText('v2', { exact: true }).waitFor();
    await manager.getByLabel('Ảnh hưởng dự kiến *').fill('Bảng đã phát hành dùng phiên bản v2');
    await manager.getByLabel('Chứng từ giải trình', { exact: true }).setInputFiles({
      name: 'unlock-proof.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nUnlock request evidence'),
    });
    await manager.route(/\/api\/v1\/outputs\/periods\/[^/]+\/unlock-requests$/, route =>
      route.fulfill({ status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}' }), { times: 1 });
    await manager.getByRole('button', { name: 'Trình Ban Giám đốc' }).click();
    await manager.getByText('Không thể hoàn tất yêu cầu. Vui lòng thử lại.', { exact: true }).waitFor();
    assert.equal(await manager.getByLabel('Lý do *', { exact: true }).inputValue(), 'Sửa số lượng');
    assert.equal(await manager.getByLabel('Ảnh hưởng dự kiến *').inputValue(), 'Bảng đã phát hành dùng phiên bản v2');
    await manager.getByText('unlock-proof.pdf', { exact: true }).waitFor();
    await captureOutputUi(manager, 'out-s3-02-submit-failure-keeps-evidence');
    await manager.getByRole('button', { name: 'Trình Ban Giám đốc' }).click();
    const unlockHeading = manager.getByRole('heading', { name: /^Đề nghị mở khóa MK-/ });
    await unlockHeading.waitFor();
    const unlockCode = (await unlockHeading.textContent()).replace('Đề nghị mở khóa ', '');
    assert.match(unlockCode, /^MK-\d{4}-\d{6}$/);
    await captureOutputUi(manager, 'out-s3-03-submitted');
    const pendingRoute = /\/api\/v1\/outputs\/unlock-requests\?status=Pending$/;
    await director.route(pendingRoute, route => route.fulfill({
      status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}',
    }));
    await director.reload();
    await queueCard.getByText('Chưa tải được đề nghị mở khóa').waitFor();
    await captureOutputUi(director, 'out-10-a3-queue-error');
    await director.unroute(pendingRoute);
    await queueCard.getByRole('button', { name: 'Thử lại' }).click();
    const pending = queueCard.getByRole('row').filter({ hasText: unlockCode });
    await pending.getByText(/1 bản ghi · Một dòng/).waitFor();
    await pending.getByText(paymentId + ' (Đã phát hành)').waitFor();
    const requestPath = await pending.getByRole('link', { name: unlockCode, exact: true }).getAttribute('href');
    await captureOutputUi(director, 'out-10-a1-queue-ready');
    await queueCard.getByRole('link', { name: 'Xem tất cả đề nghị' }).click();
    await director.getByLabel('Mã đề nghị', { exact: true }).fill(unlockCode.toLowerCase());
    await director.getByRole('button', { name: 'Tra cứu', exact: true }).click();
    await director.getByRole('heading', { name: 'Kết quả tra cứu · 1 đề nghị' }).waitFor();
    await captureOutputUi(director, 'out-s3-04-board-queue');
    await director.getByRole('link', { name: unlockCode, exact: true }).click();
    await director.getByRole('heading', { name: 'Nội dung đề nghị', exact: true }).waitFor();
    await director.getByText('unlock-proof.pdf', { exact: true }).waitFor();
    assert.equal(await director.getByRole('checkbox').count(), 1);
    assert.equal(await director.getByRole('checkbox').isDisabled(), true);
    assert.equal(await director.getByRole('checkbox').isChecked(), true);
    await captureOutputUi(director, 'out-s3-05-review-readonly');
    await director.getByRole('button', { name: 'Từ chối', exact: true }).click();
    const rejection = director.getByRole('alertdialog');
    assert.equal(await rejection.getByLabel('Lý do từ chối *').getAttribute('aria-invalid'), 'true');
    assert.equal(await rejection.getByRole('button', { name: 'Từ chối', exact: true }).isDisabled(), true);
    await captureOutputUi(director, 'out-s3-rejection-error');
    await rejection.getByRole('button', { name: 'Hủy', exact: true }).click();
    const chair = await open(ids.boardChair, requestPath);
    await chair.getByRole('button', { name: 'Chấp thuận', exact: true }).waitFor();
    await director.getByRole('button', { name: 'Chấp thuận', exact: true }).click();
    await director.getByLabel('Ý kiến phê duyệt *').fill('Đồng ý trong phạm vi đã trình');
    await director.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await director.getByRole('status').getByText('Đã chấp thuận đề nghị', { exact: true }).waitFor();
    await captureOutputUi(director, 'out-s3-07-approved');
    const decisionDetailRoute = new RegExp('/api/v1/outputs/unlock-requests/' + requestPath.split('/').at(-1) + '$');
    await chair.route(decisionDetailRoute, route => route.fulfill({
      status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}',
    }), { times: 1 });
    await chair.getByRole('button', { name: 'Chấp thuận', exact: true }).click();
    await chair.getByLabel('Ý kiến phê duyệt *').fill('Đồng ý từ phiên xem trước');
    await chair.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await chair.getByText('Đề nghị đã có quyết định · chưa tải được kết quả', { exact: true }).waitFor();
    assert.equal(await chair.getByRole('button', { name: 'Chấp thuận', exact: true }).count(), 0);
    await captureOutputUi(chair, 'out-10-b4-conflict-reload-error');
    await chair.getByRole('button', { name: 'Tải lại hồ sơ', exact: true }).click();
    await chair.getByText('Quyết định của bạn không được ghi thêm.', { exact: true }).waitFor();
    await captureOutputUi(chair, 'out-10-b3-recorded-decision');
    await manager.reload();
    await manager.getByRole('button', { name: 'Thực hiện mở khóa', exact: true }).click();
    await manager.getByRole('alertdialog').waitFor();
    await captureOutputUi(manager, 'out-s3-08-open-confirmation');
    await manager.getByRole('button', { name: 'Xác nhận mở khóa', exact: true }).click();
    await manager.getByRole('heading', { name: /Tổng hợp thay đổi so với phiên bản/ }).waitFor();
    await accounting.goto(url + periodPage);
    await accounting.getByText(/Đang xem bản đã chốt v2/).waitFor();
    const snapshotLink = accounting.getByRole('link', { name: /^Xem SL-/ }).first();
    assert.match(await snapshotLink.getAttribute('href'), /lich-su.*version=/);
    await snapshotLink.click();
    await accounting.getByRole('heading', { name: 'Lịch sử điều chỉnh và phiên bản', exact: true }).waitFor();
    await accounting.getByRole('link', { name: 'Về chi tiết kỳ', exact: true }).waitFor();
    assert.equal(await accounting.getByRole('link', { name: 'Về chi tiết kỳ', exact: true }).getAttribute('href'), periodPage);
    await captureOutputUi(accounting, 'hotfix-753-accounting-snapshot');
    await page.goto(url + detailPath + '/dieu-chinh');
    await page.getByRole('heading', { name: 'Bản ghi được phép điều chỉnh' }).waitFor();
    await page.getByLabel(/Số lượng trước/).waitFor();
    await page.getByLabel('Số lượng sau *').fill('15');
    await page.getByLabel('Lý do điều chỉnh *').fill('Đối chiếu sau khi mở khóa đặc biệt');
    await page.getByLabel('Đính kèm căn cứ *').setInputFiles({
      name: 'special-correction.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nSpecial output correction'),
    });
    await captureOutputUi(page, 'out-s3-special-adjustment');
    await page.getByRole('button', { name: 'Lưu điều chỉnh', exact: true }).click();
    await page.getByRole('heading', { name: 'Chi tiết sản lượng' }).waitFor();
    await page.getByText('15 TEU', { exact: true }).first().waitFor();
    await page.getByRole('button', { name: 'Mở yêu cầu đối soát', exact: true }).click();
    await page.getByLabel('Lý do', { exact: true }).fill('Đối soát chứng từ bổ sung');
    await page.getByLabel('Người hoặc đơn vị báo sai lệch', { exact: true }).fill('Ca khai thác');
    await page.getByRole('button', { name: 'Lưu', exact: true }).click();
    await page.getByText(/Đang đối soát v/).waitFor();
    await manager.getByRole('button', { name: 'Khóa lại kỳ', exact: true }).click();
    await manager.getByRole('button', { name: 'Xác nhận khóa lại', exact: true }).click();
    await manager.getByText(/Dữ liệu hoặc xác nhận đã thay đổi/).waitFor();
    await captureOutputUi(manager, 'out-s3-10-revision-conflict');
    await manager.getByRole('button', { name: 'Rà soát lại dữ liệu', exact: true }).click();
    await manager.getByText('Còn yêu cầu đối soát đang mở', { exact: false }).first().waitFor();
    assert(await manager.getByRole('button', { name: 'Khóa lại kỳ', exact: true }).isDisabled());
    await captureOutputUi(manager, 'out-s3-10-reconciliation-blocker');
    const reconciliation = await open(ids.operationsManager, detailPath);
    await reconciliation.getByRole('button', { name: 'Kết thúc đối soát', exact: true }).click();
    await reconciliation.getByLabel('Kết luận', { exact: true }).fill('Đã đối chiếu và xác nhận đủ căn cứ');
    await reconciliation.getByLabel('Căn cứ', { exact: true }).fill('Biên bản ca khai thác');
    await reconciliation.getByRole('button', { name: 'Lưu', exact: true }).click();
    await reconciliation.getByRole('button', { name: 'Kết thúc đối soát', exact: true }).waitFor({ state: 'hidden' });
    await manager.reload();
    await manager.getByRole('button', { name: 'Khóa lại kỳ', exact: true }).click();
    await captureOutputUi(manager, 'out-s3-11-relock-confirmation');
    await manager.getByRole('button', { name: 'Xác nhận khóa lại', exact: true }).click();
    await manager.getByRole('link', { name: 'Lịch sử điều chỉnh và phiên bản', exact: true }).waitFor();
    await captureOutputUi(manager, 'out-s3-12-relocked');
    await manager.getByRole('link', { name: 'Lịch sử điều chỉnh và phiên bản', exact: true }).click();
    await manager.getByRole('heading', { name: 'Lịch sử điều chỉnh và phiên bản' }).waitFor();
    const historical = manager.getByRole('radio', { name: /Phiên bản lịch sử/ }).first();
    await historical.check();
    await manager.getByRole('cell', { name: `Khóa lại sau ${unlockCode}`, exact: true }).waitFor();
    assert.deepEqual(await historical.evaluate(element => {
      const { width, height } = element.getBoundingClientRect();
      return [width, height, getComputedStyle(element).borderRadius];
    }), [18, 18, '50%']);
    await manager.getByRole('heading', { name: /^Bảng thanh toán đã dùng phiên bản v/ }).waitFor();
    await captureOutputUi(manager, 'out-s3-versions');
    await accounting.goto(url + periodPage + '/lich-su');
    await accounting.getByRole('heading', { name: /^Bảng thanh toán đã dùng phiên bản v/ }).waitFor();
    await captureOutputUi(accounting, 'out-s3-14-accounting-history');
    const oldVersion = accounting.getByRole('radio', { name: /Phiên bản lịch sử/ }).first();
    await oldVersion.check();
    await accounting.getByRole('cell', { name: 'Khóa lại sau điều chỉnh', exact: true }).waitFor();
    const openPayment = accounting.getByRole('button', { name: 'Mở tham chiếu bảng thanh toán ' + paymentId });
    await openPayment.waitFor();
    const selectedVersionUrl = accounting.url();
    await captureOutputUi(accounting, 'out-14-a0-history-link');
    const paymentRoute = new RegExp('/history/[^/]+/payments/' + paymentId + '$');
    await accounting.route(paymentRoute, route => route.fulfill({
      status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}',
    }));
    await openPayment.click();
    const paymentDialog = accounting.getByRole('alertdialog', { name: 'Tham chiếu bảng thanh toán' });
    await paymentDialog.getByText('Chưa tải được tham chiếu bảng thanh toán', { exact: true }).waitFor();
    await captureOutputUi(accounting, 'out-14-a2-payment-retry');
    await accounting.unroute(paymentRoute);
    await paymentDialog.getByRole('button', { name: 'Thử lại', exact: true }).click();
    await paymentDialog.getByText('Bảng thanh toán sử dụng phiên bản cũ', { exact: true }).waitFor();
    await paymentDialog.getByText(paymentId, { exact: true }).waitFor();
    await captureOutputUi(accounting, 'out-14-a1-payment-reference');
    await paymentDialog.getByRole('button', { name: 'Đóng', exact: true }).click();
    assert.equal(accounting.url(), selectedVersionUrl);
    assert(await openPayment.evaluate(element => document.activeElement === element));
    // Revoke Accountant's latest-round assignment via a newer round without mutating the immutable Issued statement.
    const round2Id = randomUUID();
    const round2Date = new Date().toISOString();
    await insertFixture('approval_round', {
      approval_round_id: round2Id, record_type: 'PaymentStatement', payment_statement_id: paymentId,
      record_version: 1, round_no: 2, submitted_by: ids.accountingReviewer, submitted_at: round2Date,
      result: 'Completed', ended_at: round2Date, record_snapshot: {},
    });
    await insertFixture('approval_step', {
      approval_step_id: randomUUID(), approval_round_id: round2Id, step_name: 'Duyệt kế toán', step_order: 1,
      assignee_id: ids.accountingReviewer, assigned_at: round2Date, accepted_at: round2Date,
      step_status: 'Completed', decision: 'Approve', comment: 'Phân công lại', decided_by: ids.accountingReviewer, decided_at: round2Date,
    });
    await openPayment.click();
    await paymentDialog.getByText('Bạn không còn quyền xem bảng này', { exact: true }).waitFor();
    assert.equal(await paymentDialog.getByText(paymentId, { exact: true }).count(), 0);
    await captureOutputUi(accounting, 'out-14-a3-payment-restricted');
    await paymentDialog.getByRole('button', { name: 'Đóng', exact: true }).click();
    await openPayment.waitFor({ state: 'hidden' });
    assert.equal(accounting.url(), selectedVersionUrl);

    const { periodId: emptyHistoryPeriod, version: emptyVersion, paymentId: emptyHistoryPayment } = fixtures.historyA3;
    const historyPath = `/san-luong/ky/${emptyHistoryPeriod}/lich-su`;
    const emptyMessage = accounting.getByText('Chưa có lịch sử điều chỉnh ở phiên bản này.', { exact: true });
    const adjustment = accounting.getByRole('cell', { name: /Đối chiếu sau khi khóa lần đầu/ }).first();
    await accounting.goto(url + historyPath);
    await adjustment.waitFor();
    await emptyMessage.waitFor({ state: 'hidden' });

    const emptyDetailPath = `/api/v1/outputs/periods/${emptyHistoryPeriod}/history/detail`;
    await accounting.route(target => target.pathname === emptyDetailPath && target.searchParams.get('version') === emptyVersion.id, route => route.fulfill({
      status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}',
    }), { times: 1 });
    const emptyVersionOption = accounting.getByRole('radio', { name: `v${emptyVersion.revision} · Phiên bản lịch sử` });
    await emptyVersionOption.check();
    await accounting.getByText(`Không tải được nhật ký điều chỉnh của phiên bản v${emptyVersion.revision}`, { exact: true }).waitFor();
    await emptyMessage.waitFor({ state: 'hidden' });
    await accounting.getByRole('button', { name: 'Thử lại', exact: true }).click();
    await emptyMessage.waitFor();

    const emptyJournal = accounting.locator('section.out-s3-card').filter({
      has: accounting.getByRole('heading', { name: 'Nhật ký điều chỉnh', exact: true }),
    });
    assert.equal(await emptyJournal.getByRole('table').count(), 0);
    assert.equal(await emptyJournal.getByText('Giá trị trước/sau theo từng lần sửa').count(), 0);
    assert.equal(await emptyMessage.evaluate(element => getComputedStyle(element).fontSize), '13px');
    assert.equal(new URL(accounting.url()).searchParams.get('version'), emptyVersion.id);
    assert(await emptyVersionOption.isChecked());
    await accounting.getByRole('button', { name: 'Mở tham chiếu bảng thanh toán ' + emptyHistoryPayment }).waitFor();
    await captureOutputUi(accounting, 'out-14-a3-empty-journal');

    await accounting.getByRole('radio', { name: /Bản chốt gần nhất/ }).check();
    await adjustment.waitFor();
    await emptyMessage.waitFor({ state: 'hidden' });
    console.log('PASS OUT-14 A3: Accounting sees empty journal only after the selected version loads, with its PAY reference preserved.');

    const periodId = periodPage.split('/').at(-1);
    const currentVersion = (await db.query('SELECT volume_period_version_id AS id FROM qtkd.volume_period_version WHERE volume_period_id=$1 ORDER BY revision DESC LIMIT 1', [periodId])).rows[0].id;
    const rejectionId = randomUUID();
    await insertFixture('output_unlock', { id: rejectionId, period_id: periodId, base_version_id: currentVersion, status: 'Pending',
      discrepancy: 'Sai lệch cần xác minh', reason: 'Rà soát', basis: 'Biên bản', scope: 'Một dòng', impact: 'Chưa có ảnh hưởng',
      payment_references: [], submitted_by: ids.operationsManager, submitted_at: new Date().toISOString() });
    await insertFixture('output_unlock_line', { unlock_id: rejectionId, line_id: detailPath.split('/').at(-1) });
    await director.goto(url + '/san-luong/de-nghi-mo-khoa/' + rejectionId);
    await director.getByRole('button', { name: 'Từ chối', exact: true }).click();
    const rejectDialog = director.getByRole('alertdialog');
    await rejectDialog.getByLabel('Lý do từ chối *').fill('Chứng từ chưa đủ căn cứ');
    await rejectDialog.getByRole('button', { name: 'Từ chối', exact: true }).click();
    await director.getByRole('status').getByText('Đã lưu quyết định từ chối', { exact: true }).waitFor();
    await captureOutputUi(director, 'out-10-b2-rejected-toast');
    console.log('PASS browser OUT Design to Code: Board queue states, approval/rejection toasts, recorded decision recovery and PAY references.');
    const older = (await db.query(`SELECT r.id, r.period_id, produced.revision AS produced_revision,
        (SELECT max(v.revision) FROM qtkd.volume_period_version v WHERE v.volume_period_id=r.period_id) AS latest_revision
      FROM qtkd.output_unlock r JOIN qtkd.volume_period_version produced ON produced.volume_period_version_id=r.result_version_id
      WHERE r.status='Completed' AND produced.revision < (SELECT max(v.revision) FROM qtkd.volume_period_version v WHERE v.volume_period_id=r.period_id)
      LIMIT 1`)).rows[0];
    assert(older);
    const oldRequestUrl = url + '/san-luong/de-nghi-mo-khoa/' + older.id;
    await manager.goto(oldRequestUrl);
    await manager.getByText(`Hồ sơ đã tạo phiên bản ${older.produced_revision}`, { exact: true }).waitFor();
    await manager.getByRole('row').filter({ has: manager.getByRole('cell', { name: `v${older.produced_revision}`, exact: true }) })
      .getByText('Lịch sử', { exact: true }).waitFor();
    await manager.getByRole('row').filter({ has: manager.getByRole('cell', { name: `v${older.latest_revision}`, exact: true }) })
      .getByText('Hiện hành', { exact: true }).waitFor();
    await captureOutputUi(manager, 'hotfix-753-older-request-version');
    const historyIndexPath = '/api/v1/outputs/periods/' + older.period_id + '/history';
    await manager.route(target => target.pathname === historyIndexPath, route => route.fulfill({
      status: 503, contentType: 'application/json', body: '{"code":"SYSTEM_ERROR"}',
    }), { times: 1 });
    await manager.reload();
    await manager.getByText('Chưa xác định', { exact: true }).first().waitFor();
    assert.equal(await manager.getByText('Hiện hành', { exact: true }).count(), 0);
    await manager.getByRole('button', { name: 'Thử lại', exact: true }).click();
    await manager.getByText('Hiện hành', { exact: true }).waitFor();
    console.log('PASS hotfix #753 UI: Stale queue, restored/invalid files, accounting snapshot links and old request versus current version.');
    await verifyOutputsUi({ page, manager, url, fixtures, ids });
    assert.deepEqual(pageErrors, []);
    console.log('PASS browser: role-based entry, locking, server draft, approval, reopen, relock and version history.');
  } finally {
    if (browser) await browser.close();
    if (vite.exitCode === null) {
      const ended = new Promise(resolve => vite.once('exit', resolve));
      vite.kill();
      await ended;
    }
  }
}

async function run() {
  const files = (await readdir(migrations)).filter(name => name.endsWith('.sql') && !name.includes('_EfHistoryRls')).sort();
  const areaSourcesMigration = '20261127103000_OutputAreaSources.sql';
  for (const file of files.filter(name => !name.includes('_Output') && name < areaSourcesMigration))
    await db.exec(await readFile(join(migrations, file), 'utf8'));
  await seed();
  // Apply OUT migrations after an existing locked period has already been written.
  const legacyRows = (await db.query('SELECT volume_line_id, volume_period_id, service_id, area_id, quantity FROM qtkd.volume_line ORDER BY volume_line_id')).rows;
  const retireExceptions = '20261127100200_OutputRejectExceptions.sql';
  for (const file of files.filter(name => name.includes('_Output') && name < retireExceptions))
    await db.exec(await readFile(join(migrations, file), 'utf8'));
  assert.deepEqual((await db.query('SELECT volume_line_id, volume_period_id, service_id, area_id, quantity FROM qtkd.volume_line ORDER BY volume_line_id')).rows, legacyRows);
  assert.equal((await db.query('SELECT status FROM qtkd.volume_period WHERE volume_period_id=$1', [ids.volume])).rows[0].status, 'Locked');

  const legacyPeriod = randomUUID();
  const legacyIssue = randomUUID();
  const legacyFile = randomUUID();
  const legacyIssueData = {
    volume_line_id: legacyIssue, volume_period_id: legacyPeriod, service_id: ids.lifting, area_id: ids.block,
    area_code_snapshot: 'BLOCK', area_name_snapshot: 'Legacy block', quantity: 24, unit: 'TEU', version: 1,
    record_code: 'SL-LEGACY-ISSUE', recorded_by: ids.operationsStaff, recorded_at: '2027-03-06T02:30:00Z',
    performed_at: '2027-03-06T02:30:00Z', source_kind: 'Document', source_key: 'LEGACY-ISSUE',
  };
  await insertFixture('volume_period', { volume_period_id: legacyPeriod, contract_id: ids.contract, billing_period: '2027-03' });
  await insertFixture('volume_line', { ...legacyIssueData, confirmation_status: 'Exception', exception_code: 'OUTPUT_OUTSIDE_SERVICE' });
  await insertFixture('attachment', {
    attachment_id: legacyFile, record_type: 'VolumeLine', volume_line_id: legacyIssue, file_name: 'legacy.pdf',
    file_path: 'legacy.pdf', uploaded_by: ids.operationsStaff,
  });
  const issueSnapshot = { quantity: 24, unit: 'TEU', confirmationStatus: 'Exception', exceptionCode: 'OUTPUT_OUTSIDE_SERVICE' };
  await insertFixture('volume_line_version', {
    volume_line_id: legacyIssue, version: 1, after_data: issueSnapshot, changed_by: ids.operationsStaff, attachment_id: legacyFile,
    changed_at: legacyIssueData.recorded_at,
  });
  await db.exec(await readFile(join(migrations, retireExceptions), 'utf8'));
  assert.deepEqual((await db.query('SELECT confirmation_status, quantity::int, version FROM qtkd.volume_line WHERE volume_line_id=$1', [legacyIssue])).rows,
    [{ confirmation_status: null, quantity: 24, version: 1 }]);
  assert.equal((await db.query('SELECT attachment_id FROM qtkd.attachment WHERE volume_line_id=$1', [legacyIssue])).rows[0].attachment_id, legacyFile);
  assert.deepEqual((await db.query('SELECT after_data FROM qtkd.volume_line_version WHERE volume_line_id=$1', [legacyIssue])).rows[0].after_data, issueSnapshot);
  assert.equal((await db.query("SELECT value_before->>'exceptionCode' AS reason FROM qtkd.audit_log WHERE entity_id=$1 AND action='OUTPUT_EXCEPTION_RETIRED'", [legacyIssue])).rows[0].reason, 'OUTPUT_OUTSIDE_SERVICE');
  await assert.rejects(db.query('SELECT exception_code FROM qtkd.volume_line'), /does not exist/);
  await assert.rejects(db.query("UPDATE qtkd.volume_line SET confirmation_status='Exception' WHERE volume_line_id=$1", [legacyIssue]), /volume_line_confirm/);
  await assert.rejects(insertFixture('volume_line', {
    ...legacyIssueData, volume_line_id: randomUUID(), record_code: 'SL-NO-CONFIRMATION', source_key: 'NO-CONFIRMATION',
  }), /volume_line_confirmed_on_write/);
  await db.exec(await readFile(join(migrations, areaSourcesMigration), 'utf8'));
  const codesMigration = '20261208000200_OutputPublicCodes.sql';
  for (const file of files.filter(name => name > areaSourcesMigration && name < codesMigration))
    await db.exec(await readFile(join(migrations, file), 'utf8'));

  const legacyUnlock = randomUUID();
  const legacySnapshotId = randomUUID();
  const oldLine = (await db.query('SELECT volume_line_id AS id, record_code AS code, quantity::int FROM qtkd.volume_line WHERE volume_period_id=$1 LIMIT 1', [ids.volume])).rows[0];
  const oldSnapshot = { lines: [{ ...oldLine, version: 1 }] };
  await insertFixture('volume_period_version', { volume_period_version_id: legacySnapshotId, volume_period_id: ids.volume,
    revision: 1, snapshot: oldSnapshot, locked_by: ids.operationsManager, locked_at: '2026-11-30T02:00:00Z' });
  await insertFixture('output_unlock', { id: legacyUnlock, period_id: ids.volume, base_version_id: legacySnapshotId, status: 'Rejected',
    discrepancy: 'Sai lệch', reason: 'Đối chiếu', basis: 'Biên bản', scope: 'Một dòng', impact: 'Không có ảnh hưởng',
    payment_references: [], submitted_by: ids.operationsManager, submitted_at: '2026-12-31T17:00:00Z' });
  await db.exec(await readFile(join(migrations, codesMigration), 'utf8'));
  for (const file of files.filter(name => name > codesMigration))
    await db.exec(await readFile(join(migrations, file), 'utf8'));
  const upgradedRoles = Object.fromEntries(
    (await db.query('SELECT user_account_id, role::text AS role FROM qtkd.user_account WHERE user_account_id = ANY($1::uuid[])',
      [[ids.accountingReviewer, ids.accountant]])).rows.map(r => [r.user_account_id, r.role]),
  );
  assert.equal(upgradedRoles[ids.accountingReviewer], 'AccountingManager');
  assert.equal(upgradedRoles[ids.accountant], 'Accountant');
  assert.deepEqual((await db.query('SELECT snapshot FROM qtkd.volume_period_version WHERE volume_period_version_id=$1', [legacySnapshotId])).rows[0].snapshot, oldSnapshot);
  const oldPublic = (await db.query('SELECT public_code, record_code FROM qtkd.volume_line WHERE volume_line_id=$1', [oldLine.id])).rows[0];
  assert.equal(oldPublic.record_code, oldLine.code);
  assert.match(oldPublic.public_code, /^SL-\d{4}-\d{6}$/);
  const oldUnlockCode = (await db.query('SELECT public_code FROM qtkd.output_unlock WHERE id=$1', [legacyUnlock])).rows[0].public_code;
  assert.match(oldUnlockCode, /^MK-2027-\d{6}$/);
  assert.equal((await db.query("SELECT qtkd.format_output_public_code('SL','2027',1000000) AS code")).rows[0].code, 'SL-2027-1000000');
  await assert.rejects(db.query('UPDATE qtkd.volume_line SET quantity=quantity+1 WHERE volume_line_id=$1', [legacyIssue]), /volume_line_confirmed_on_write/);
  await assert.rejects(db.query("UPDATE qtkd.volume_line SET public_code='SL-2027-999999' WHERE volume_line_id=$1", [legacyIssue]), /code is immutable/);
  await assert.rejects(db.query("UPDATE qtkd.output_unlock SET public_code='MK-2027-999999' WHERE id=$1", [legacyUnlock]), /code is immutable/);

  const apiPort = await freePort();
  const browserPort = playwright ? await freePort() : null;
  const origin = browserPort ? `http://127.0.0.1:${browserPort}` : 'http://localhost:5173';
  const dbPort = nativePort ? Number(nativePort) : await freePort();
  if (!nativePort) {
    socket = new PGLiteSocketServer({ db, host: '127.0.0.1', port: dbPort, maxConnections: 32 });
    await socket.start();
  }
  api = spawn('dotnet', [process.env.QTKD_OUTPUTS_API_DLL ?? join(root, 'backend/src/QTKD.Api/bin/Debug/net10.0/QTKD.Api.dll'), '--urls', `http://127.0.0.1:${apiPort}`], {
    cwd: join(root, 'backend/src/QTKD.Api'), windowsHide: true,
    env: {
      ...process.env, ASPNETCORE_ENVIRONMENT: 'Testing', Notifications__Delivery__Enabled: 'false',
      ConnectionStrings__Identity: `Host=127.0.0.1;Port=${dbPort};Database=${nativePort ? nativeName : 'postgres'};Username=postgres;SSL Mode=Disable;Pooling=false;Timeout=5;Command Timeout=10`,
      Storage__Root: documents, Jwt__SigningKey: randomBytes(48).toString('hex'),
      Jwt__Issuer: 'outputs-test', Jwt__Audience: 'outputs-test', Cors__Origins__3: origin,
    },
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  api.stdout.on('data', chunk => { logs += chunk; });
  api.stderr.on('data', chunk => { logs += chunk; });
  const base = `http://127.0.0.1:${apiPort}/api`;
  for (let attempt = 0; ; attempt++) {
    if (await fetch(base + '/health').then(result => result.ok, () => false)) break;
    if (attempt >= 99 || api.exitCode !== null) throw new Error('API did not start.');
    await new Promise(resolve => setTimeout(resolve, 100));
  }
  async function request(path, token, expected, body, method = body ? 'POST' : 'GET') {
    const headers = new Headers({ Origin: origin, 'X-QTKD-CSRF': '1' });
    if (token) headers.set('Authorization', 'Bearer ' + token);
    if (body && !(body instanceof FormData)) headers.set('Content-Type', 'application/json');
    const response = await fetch(base + '/v1' + path, {
      headers, method, body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined,
    });
    const result = response.headers.get('content-type')?.includes('json') ? await response.json() : await response.text();
    const allowed = Array.isArray(expected) ? expected : [expected];
    assert(allowed.includes(response.status), `${path}: expected ${allowed.join('/')} but got ${response.status}: ${JSON.stringify(result)}`);
    return result;
  }
  async function login(id) {
    const user = tables.user_account.find(u => u.user_account_id === id);
    return (await request('/auth/login', null, 200, { identifier: user.username, password })).accessToken;
  }
  const staff = await login(ids.operationsStaff);
  const manager = await login(ids.operationsManager);
  const accountant = await login(ids.accountant);
  const sales = await login(ids.salesStaff);
  const rootPath = '/outputs';
  const checkedSnapshot = await request(`${rootPath}/periods/${ids.volume}/history/detail?version=${legacySnapshotId}`, accountant, 200);
  assert.equal(checkedSnapshot.lines[0].code, oldPublic.public_code);
  assert.equal(checkedSnapshot.lines[0].quantity, oldLine.quantity);
  const boardForCodeSearch = await login(ids.boardMember);
  const oldUnlockRef = 'MK-2027-' + legacyUnlock.replaceAll('-', '');
  const boardQueue = rootPath + '/unlock-requests?code=';
  for (const code of [oldUnlockRef, oldUnlockCode]) {
    assert.deepEqual((await request(boardQueue + code.toLowerCase(), boardForCodeSearch, 200)).map(item => item.id), [legacyUnlock]);
  }
  assert.deepEqual(await request(boardQueue + oldUnlockRef.replace('2027', '2026'), boardForCodeSearch, 200), []);
  await request(boardQueue + oldUnlockCode, sales, 403);
  const data = { contractId: ids.contract, billingPeriod: '2026-11', lines: [entry('PC-Test-1 / 01')] };
  assert.equal((await request(rootPath + '/options', staff, 200)).contracts.some(c => c.id === ids.contract), true);
  const check = await request(rootPath + '/check', staff, 200, payload(data));
  assert.deepEqual(check.lines, [{ index: 0, error: null, missingPrice: true }]);
  const wrongArea = { ...data, lines: [entry('NO-AREA-ACCESS', { areaId: ids.warehouse })] };
  await request(rootPath + '/check', staff, 403, payload(wrongArea));

  const unsigned = { ...data, contractId: ids.submittedContract, acceptExceptions: true, lines: [entry('UNSIGNED')] };
  const unsignedCheck = await request(rootPath + '/check', staff, 200, payload(unsigned));
  assert.deepEqual(unsignedCheck.lines, [{ index: 0, error: 'OUTPUT_CONTRACT_NOT_SIGNED', missingPrice: false }]);
  assert.equal((await request(rootPath, staff, 422, payload(unsigned))).code, 'OUTPUT_CONTRACT_NOT_SIGNED');
  await db.query("UPDATE qtkd.contract SET status='Signing' WHERE contract_id=$1", [ids.submittedContract]);
  await insertFixture('signing_session', {
    ...signing, signing_session_id: randomUUID(), provider_session_id: randomUUID(), contract_id: ids.submittedContract,
    status: 'Signing', company_signed_at: null, signed_file_id: null, result_at: null,
  });
  assert.equal((await request(rootPath, staff, 422, payload(unsigned))).code, 'OUTPUT_CONTRACT_NOT_SIGNED');
  await db.query("UPDATE qtkd.contract SET status='Active' WHERE contract_id=$1", [ids.submittedContract]);
  assert.equal((await request(rootPath, staff, 422, payload(unsigned))).code, 'OUTPUT_SIGNING_EVIDENCE_MISSING');
  assert.equal((await db.query('SELECT count(*)::int AS count FROM qtkd.volume_period WHERE contract_id=$1', [ids.submittedContract])).rows[0].count, 0);

  const beforeSigning = { performedAt: '2026-11-06T09:29:59+07:00' };
  const mixed = { ...data, acceptExceptions: true, lines: [entry('REJECTED-BATCH-VALID'), entry('REJECTED-BATCH-EARLY', beforeSigning)] };
  const beforeFiles = await readdir(documents);
  const mixedCheck = await request(rootPath + '/check', staff, 200, payload(mixed, 2));
  assert.deepEqual(mixedCheck.lines, [
    { index: 0, error: null, missingPrice: true },
    { index: 1, error: 'OUTPUT_BEFORE_CONTRACT_SIGNING', missingPrice: false },
  ]);
  const rejected = await request(rootPath, staff, 422, payload(mixed, 2));
  assert.equal(rejected.code, 'OUTPUT_BEFORE_CONTRACT_SIGNING');
  assert.equal(rejected.line, 2);
  assert.equal((await db.query("SELECT count(*)::int AS count FROM qtkd.volume_line WHERE source_key LIKE 'REJECTED-BATCH-%'")).rows[0].count, 0);
  assert.deepEqual(await readdir(documents), beforeFiles);

  const batch = { ...data, lines: [entry('PC-Test-1 / 01'), entry('PC-Test-1 / 02')] };
  const created = (await request(rootPath, staff, 201, payload(batch, 2))).items;
  assert.equal(created.length, 2);
  const [line] = created;
  assert(created.every(item => /^SL-2026-\d{6}$/.test(item.code)));
  assert.equal(new Set(created.map(item => item.code)).size, 2);
  const legacyCode = (await db.query('SELECT record_code FROM qtkd.volume_line WHERE volume_line_id=$1', [line.id])).rows[0].record_code;
  for (const code of [legacyCode.toUpperCase(), line.code.toLowerCase()]) {
    assert.deepEqual((await request(rootPath + '?code=' + code, staff, 200)).items.map(item => item.id), [line.id]);
  }
  await request(rootPath + '?code=' + line.code, sales, 403);
  assert.equal(line.version, 1);
  assert.equal(line.files.length, 1);
  assert.equal((await request(rootPath + '/check', staff, 200, payload(data))).lines[0].error, 'OUTPUT_DUPLICATE');
  await request(rootPath, staff, 409, payload(data));
  await request(rootPath + '/' + line.id, sales, 403);
  await request(rootPath + '/' + line.id + '/files/' + line.files[0].id, accountant, 404);
  assert.equal((await request(rootPath + '?page=1&contractId=' + ids.contract, staff, 200)).items.filter(x => x.periodId === line.periodId).length, 2);

  const periodPath = rootPath + '/periods/' + line.periodId;
  const original = await request(periodPath, staff, 200);
  assert.equal(original.groups[0].quantity, 48);
  assert.equal(original.warnings.length, 1);
  const preparationPath = rootPath + '/periods?includePreparation=true';
  const prepared = async id => (await request(preparationPath, staff, 200)).find(period => period.id === id);
  for (const other of [manager, accountant]) await request(preparationPath, other, 403);
  const plainPeriods = await request(rootPath + '/periods', staff, 200);
  assert(plainPeriods.every(p => !('canSubmit' in p) && !('blockerSummary' in p)));
  const started = performance.now();
  const preparations = await request(preparationPath, staff, 200);
  console.log('Preparation list:', preparations.length, 'periods in', Math.round(performance.now() - started), 'ms');
  assert.deepEqual(preparations.map(p => p.id).sort(), plainPeriods.map(p => p.id).sort());
  const ready = preparations.find(p => p.id === line.periodId);
  assert.equal(ready.contractId, ids.contract);
  assert.equal(ready.customerId, ids.customer);
  assert.equal(ready.canSubmit, true);
  assert.deepEqual(ready.blockerSummary, {});
  // One visible line must not expose a partially visible period or its preparation counts.
  await db.query('UPDATE qtkd.volume_line SET area_id=$1 WHERE volume_line_id=$2', [ids.warehouse, created[1].id]);
  try {
    assert.equal(await prepared(line.periodId), undefined);
    await request(periodPath, staff, 404);
  } finally {
    await db.query('UPDATE qtkd.volume_line SET area_id=$1 WHERE volume_line_id=$2', [created[1].areaId, created[1].id]);
  }
  assert.deepEqual((await prepared(legacyPeriod)).blockerSummary, { NOT_CONFIRMED: 1 });
  const firstReview = await request(periodPath + '/submit', staff, 200, { revision: original.period.revision });
  assert.equal((await prepared(line.periodId)).canSubmit, false);
  const fields = { ...entry(''), version: line.version, quantity: 26, reason: 'Đối chiếu lại chứng từ' };
  const beforeAdjustFiles = (await readdir(documents)).sort();
  const earlyAdjust = await request(rootPath + '/' + line.id + '/adjust', staff, 422, payload({ ...fields, ...beforeSigning }));
  assert.equal(earlyAdjust.code, 'OUTPUT_BEFORE_CONTRACT_SIGNING');
  const unadjusted = await request(rootPath + '/' + line.id, staff, 200);
  assert.equal(unadjusted.version, line.version);
  assert.equal(unadjusted.files.length, 1);
  assert.deepEqual((await readdir(documents)).sort(), beforeAdjustFiles);
  const adjusted = await request(rootPath + '/' + line.id + '/adjust', staff, 200, payload(fields));
  assert.equal(adjusted.code, line.code);
  assert.equal(adjusted.version, 2);
  assert.equal(adjusted.files.length, 2);
  assert.equal(adjusted.adjustments[0].previousQuantity, 24);
  assert.equal(adjusted.adjustments[0].quantity, 26);
  await request(rootPath + '/' + line.id + '/adjust', staff, 409, payload(fields));
  assert.equal((await request(periodPath + '/lock', manager, 409, { revision: firstReview.period.revision })).code, 'OUTPUT_STALE');
  const fresh = await request(periodPath, staff, 200);
  await request(periodPath + '/submit', staff, 200, { revision: fresh.period.revision });
  const returned = await request(periodPath + '/return', manager, 200, { revision: fresh.period.revision, reason: 'Kiểm tra lại' });
  assert.equal(returned.period.returnReason, 'Kiểm tra lại');
  const rework = await prepared(line.periodId);
  assert.equal(rework.returnReason, returned.period.returnReason);
  assert.equal(rework.canSubmit, true);
  const submitted = await request(periodPath + '/submit', staff, 200, { revision: returned.period.revision });
  await request(periodPath + '/lock', staff, 403, { revision: submitted.period.revision });
  const locked = await request(periodPath + '/lock', manager, 200, { revision: submitted.period.revision });
  assert.equal(locked.period.lockedRevision, submitted.period.revision);
  assert.equal(locked.groups[0].quantity, 50);
  await request(periodPath + '/lock', manager, 409, { revision: submitted.period.revision });
  await request(rootPath + '/' + line.id + '/adjust', staff, 409, payload({ ...fields, version: 2 }));
  assert.match(await request(rootPath + '/' + line.id + '/files/' + line.files[0].id, accountant, 200), /Disposable test evidence/);
  await assert.rejects(db.query('UPDATE qtkd.volume_line SET quantity=0 WHERE volume_line_id=$1', [line.id]), /Locked output line/);
  await assert.rejects(db.query('DELETE FROM qtkd.volume_line_version WHERE volume_line_id=$1', [line.id]), /append-only/);

  const outside = { ...data, billingPeriod: '2027-10', lines: [entry('REJECTED-OUTSIDE-TERM', { performedAt: '2027-10-01T09:30:00+07:00' })] };
  const rejectFiles = (await readdir(documents)).sort();
  assert.deepEqual((await request(rootPath + '/check', staff, 200, payload(outside))).lines,
    [{ index: 0, error: 'OUTPUT_OUTSIDE_TERM', missingPrice: false }]);
  assert.equal((await request(rootPath, staff, 422, payload({ ...outside, acceptExceptions: true }))).code, 'OUTPUT_OUTSIDE_TERM');
  assert.equal((await db.query("SELECT count(*)::int AS count FROM qtkd.volume_period WHERE contract_id=$1 AND billing_period='2027-10'", [ids.contract])).rows[0].count, 0);
  assert.deepEqual((await readdir(documents)).sort(), rejectFiles);
  const legacyPeriodPath = rootPath + '/periods/' + legacyPeriod;
  const blocked = await request(legacyPeriodPath, staff, 200);
  assert.deepEqual(blocked.blockers, [legacyIssue]);
  await request(legacyPeriodPath + '/submit', staff, 409, { revision: blocked.period.revision });
  const correction = { ...entry('', { performedAt: '2027-03-06T09:30:00+07:00' }), version: 1, reason: 'Đối soát dòng cũ' };
  const repaired = await request(rootPath + '/' + legacyIssue + '/adjust', staff, 200, payload(correction));
  assert.equal(repaired.status, 'Confirmed');
  assert.equal(repaired.version, 2);
  assert.deepEqual((await request(legacyPeriodPath, staff, 200)).blockers, []);
  const sourcePath = rootPath + '/area-sources';
  const handoverPath = `/areas/${ids.block}/output-sources`;
  assert.deepEqual(await request(sourcePath, staff, 200), []);
  const handoverOptions = await request(handoverPath + '/options', manager, 200);
  assert(handoverOptions.contracts.some(c => c.id === ids.contract));
  assert(handoverOptions.services.some(s => s.id === ids.lifting && s.contractIds.includes(ids.contract)));
  const handover = {
    ...entry('', { performedAt: '2027-03-06T09:30:00+07:00', quantity: 100 }),
    contractId: ids.contract, reference: 'ARE Agreement 01', areaCode: 'BLOCK-OLD', areaName: 'Legacy block',
    confirmed: true,
  };
  await request(handoverPath, staff, 403, payload(handover));
  await request(handoverPath, manager, 422, payload({ ...handover, confirmed: false }));
  await request(handoverPath, manager, 422, payload(handover, 0));
  assert.deepEqual(await request(sourcePath, staff, 200), []);
  const handedOver = await request(handoverPath, manager, 200, payload(handover));
  assert.equal(handedOver.revision, 1);
  assert.equal(handedOver.billingPeriod, '2027-03');
  assert.equal(handedOver.outputId, null);
  assert.equal((await request(handoverPath, manager, 409, payload(handover))).code, 'OUTPUT_SOURCE_REFERENCE_EXISTS');
  const awaitingReceipt = await request(legacyPeriodPath, staff, 200);
  assert.deepEqual(awaitingReceipt.blockers, [handedOver.id]);
  assert.deepEqual((await prepared(legacyPeriod)).blockerSummary, { AREA_SOURCE_UNRECEIVED: 1 });
  const hold = rootPath + '/' + legacyIssue + '/reconciliation';
  await request(hold, staff, 200, { reason: 'Đối chiếu chứng từ', reportedBy: 'Ca vận hành' });
  const multiple = await prepared(legacyPeriod);
  assert.equal(multiple.canSubmit, false);
  assert.deepEqual(multiple.blockerSummary, { AREA_SOURCE_UNRECEIVED: 1, RECONCILIATION_OPEN: 1 });
  assert.equal((await request(legacyPeriodPath, staff, 200)).blockers.length, 2);
  await request(hold + '/close', manager, 200, { adjusted: false, conclusion: 'Đã đối chiếu', basis: 'Chứng từ gốc' });
  const afterHold = await request(legacyPeriodPath, staff, 200);
  assert.equal((await request(legacyPeriodPath + '/submit', staff, 409, { revision: afterHold.period.revision })).code, 'OUTPUT_BLOCKED');
  const source = `${sourcePath}/${handedOver.id}`;
  assert.deepEqual((await request(sourcePath, staff, 200)).map(x => x.id), [handedOver.id]);
  assert.match(await request(source + '/files/1', staff, 200), /Disposable test evidence/);
  await request(source + '/files/1', sales, 403);
  await request(`/areas/${ids.warehouse}/output-sources/${handedOver.id}/files/1`, manager, 404);
  await request(source + '/receive', manager, 403, { revision: 1 });
  const filesBeforeReceipt = (await readdir(documents)).sort();
  let receipt;
  if (nativePort) {
    const receipts = await Promise.all(Array.from({ length: 2 }, () =>
      request(source + '/receive', staff, [201, 409], { revision: 1 })));
    receipt = receipts.find(item => item.id);
    assert.equal(receipts.filter(item => item.id).length, 1);
    assert.equal(receipts.find(item => !item.id).code, 'OUTPUT_DUPLICATE');
  } else {
    receipt = await request(source + '/receive', staff, 201, { revision: 1 });
  }
  assert.deepEqual((await readdir(documents)).sort(), filesBeforeReceipt);
  assert.equal(receipt.sourceKind, 'Area');
  assert.equal(receipt.areaSourceId, handedOver.id);
  assert.equal(receipt.areaSourceRevision, 1);
  assert.equal(receipt.areaCode, handover.areaCode);
  assert.equal(receipt.areaName, handover.areaName);
  assert.equal(receipt.quantity, 100);
  assert.equal(receipt.periodId, legacyPeriod);
  assert.equal(receipt.files.length, 1);
  assert.match(await request(`${rootPath}/${receipt.id}/files/${receipt.files[0].id}`, staff, 200), /Disposable test evidence/);
  assert.equal((await request(source + '/receive', staff, 409, { revision: 1 })).code, 'OUTPUT_DUPLICATE');
  assert.deepEqual(await request(sourcePath, staff, 200), []);
  assert.equal((await request(`${rootPath}/${receipt.id}/adjust`, staff, 422,
    payload({ ...handover, version: 1, reason: 'Sửa trực tiếp' }))).code, 'OUTPUT_SOURCE_RECHECK');

  const beforeHandoverReview = await request(legacyPeriodPath, staff, 200);
  const forReview = await request(legacyPeriodPath + '/submit', staff, 200, { revision: beforeHandoverReview.period.revision });
  const revision = { ...handover, revision: 1, quantity: 95, reason: 'Đối soát lại phiếu kiểm đếm' };
  const revisionPath = `${handoverPath}/${handedOver.id}`;
  const confirmedAgain = await request(revisionPath, manager, 200, payload(revision));
  assert.equal(confirmedAgain.revision, 2);
  assert.equal(confirmedAgain.outputId, receipt.id);
  assert.equal((await request(revisionPath, manager, 409, payload(revision))).code, 'OUTPUT_STALE');
  const needsReceipt = await request(legacyPeriodPath, staff, 200);
  assert.deepEqual(needsReceipt.blockers, [receipt.id]);
  assert.deepEqual((await prepared(legacyPeriod)).blockerSummary, { AREA_RECHECK_PENDING: 1 });
  assert.equal(needsReceipt.lines.find(x => x.id === receipt.id).quantity, 100);
  assert.equal((await request(legacyPeriodPath + '/lock', manager, 409, { revision: forReview.period.revision })).code, 'OUTPUT_STALE');
  assert.equal((await request(legacyPeriodPath + '/submit', staff, 409, { revision: needsReceipt.period.revision })).code, 'OUTPUT_BLOCKED');
  assert.equal((await request(source + '/revise', staff, 409, { revision: 1, outputVersion: 1 })).code, 'OUTPUT_STALE');
  const revised = await request(source + '/revise', staff, 200, { revision: 2, outputVersion: 1 });
  assert.equal(revised.id, receipt.id);
  assert.equal(revised.areaSourceRevision, 2);
  assert.equal(revised.quantity, 95);
  assert.equal(revised.version, 2);
  assert.equal(revised.files.length, 2);
  assert.equal(revised.adjustments[0].previousQuantity, 100);
  const reviewAreaPeriod = await request(legacyPeriodPath, staff, 200);
  assert.deepEqual(reviewAreaPeriod.blockers, []);
  await request(legacyPeriodPath + '/submit', staff, 200, { revision: reviewAreaPeriod.period.revision });
  await request(legacyPeriodPath + '/lock', manager, 200, { revision: reviewAreaPeriod.period.revision });
  const lockedHandover = await request(revisionPath, manager, 409, payload({ ...revision, revision: 2 }));
  assert.equal(lockedHandover.code, 'OUTPUT_LOCKED');
  assert.equal(lockedHandover.periodId, legacyPeriod);
  await assert.rejects(db.query('UPDATE qtkd.area_output_source SET quantity=0 WHERE source_id=$1', [handedOver.id]), /append-only/);
  const laterHandover = await request(handoverPath, manager, 200,
    payload({ ...handover, performedAt: '2027-06-06T09:30:00+07:00' }));
  assert.equal(laterHandover.billingPeriod, '2027-06');
  assert.equal(laterHandover.reference, handedOver.reference);
  console.log('PASS ARE-05 signed handover, scope, receipt, source evidence, revision and period locking.');
  const expectedAccountingLockRecipients = tables.user_account
    .filter(u => (u.role === 'Accountant' || u.role === 'AccountingManager') && u.status === 'Active')
    .map(u => u.user_account_id);
  assert.equal((await db.query("SELECT count(*)::int AS count FROM qtkd.notification WHERE record_type='VolumePeriod' AND record_id=$1", [line.periodId])).rows[0].count,
    5 + expectedAccountingLockRecipients.length);

  if (nativePort) {
    const concurrentData = { ...data, billingPeriod: '2026-12', lines: [entry('RACE-INITIAL', { performedAt: '2026-12-06T09:30:00+07:00' })] };
    const candidate = (await request(rootPath, staff, 201, payload(concurrentData))).items[0];
    const path = rootPath + '/periods/' + candidate.periodId;
    const before = await request(path, staff, 200);
    await request(path + '/submit', staff, 200, { revision: before.period.revision });
    const extra = { ...concurrentData, lines: [{ ...concurrentData.lines[0], sourceKey: 'RACE-EXTRA' }] };
    const [locking, writing] = await Promise.all([
      request(path + '/lock', manager, [200, 409], { revision: before.period.revision }),
      request(rootPath, staff, [201, 409], payload(extra)),
    ]);
    if (locking.period?.status === 'Locked') {
      assert.equal(writing.code, 'OUTPUT_LOCKED');
      assert.equal(locking.lines.length, 1);
    } else {
      assert.equal(locking.code, 'OUTPUT_STALE');
      assert.equal(writing.items.length, 1);
      const after = await request(path, staff, 200);
      assert.equal(after.period.status, 'Draft');
      assert.equal(after.lines.length, 2);
    }
    console.log('PASS PostgreSQL concurrent recording versus locking.');
  }
  const filterFixtures = await verifyOutputFilters({ db, ids, tables, signing, insertFixture, request, payload, entry, staff, manager, accountant, sales, password });
  if (browserPort) await browserFlow(browserPort, apiPort, { preparationOnly: true });
  if (process.argv.includes('--preparation')) return;
  await verifyOutputUnlocks({ db, request, payload, login, insertFixture, insertPaymentStatementFixture, tables, ids, staff, manager, accountant, sales, nativePort,
    period: legacyPeriod, manual: legacyIssue, areaLine: receipt.id, areaSource: handedOver.id, revisionPath, revision });
  // Exercise the actual accounting repository query with no payment masking the period.
  {
    const { items: [initial] } = await request(rootPath, staff, 201, payload({ contractId: ids.contract, billingPeriod: '2027-05',
      lines: [entry('DASHBOARD-UNLOCK', { performedAt: '2027-05-06T09:30:00+07:00' })] }));
    const path = rootPath + '/periods/' + initial.periodId;
    const before = await request(path, staff, 200);
    await request(path + '/submit', staff, 200, { revision: before.period.revision });
    await request(path + '/lock', manager, 200, { revision: before.period.revision });
    const inDashboard = async () => (await request('/dashboard/accounting', accountant, 200)).tasks.some(task => task.ref === initial.periodId);
    assert.equal(await inDashboard(), true);
    const { baseVersion } = await request(path + '/unlock-preview', manager, 200);
    const selection = { baseVersionId: baseVersion.id, lineIds: [initial.id] };
    const impact = await request(path + '/unlock-impact', manager, 200, selection);
    const { request: proposal } = await request(path + '/unlock-requests', manager, 200, payload({ ...selection, impactToken: impact.token,
      discrepancy: 'Sai số lượng', reason: 'Đối chiếu lại', basis: 'Biên bản', scope: 'Một dòng', impact: 'Chưa có bảng' }, 0));
    const proposalPath = rootPath + '/unlock-requests/' + proposal.id;
    await request(proposalPath + '/decision', boardForCodeSearch, 200, { approve: true, note: 'Đã xác minh' });
    await request(proposalPath + '/open', manager, 200, {});
    assert.equal(await inDashboard(), false);
    const ready = await request(proposalPath + '/relock-preview', manager, 200);
    await request(proposalPath + '/relock', manager, 200, { revision: ready.revision });
    assert.equal(await inDashboard(), true);
    console.log('PASS accounting dashboard: locked period disappears during active unlock and returns after relock.');
  }
  if (browserPort) {
    const billingPeriod = '2027-04';
    const historyEntry = entry('HISTORY-A3', { performedAt: '2027-04-06T09:30:00+07:00', quantity: 11 });
    const { items: [initial] } = await request(rootPath, staff, 201, payload({ contractId: ids.contract, billingPeriod, lines: [historyEntry] }));
    const historyPeriodPath = rootPath + '/periods/' + initial.periodId;
    const draftPeriod = await request(historyPeriodPath, staff, 200);
    await request(historyPeriodPath + '/submit', staff, 200, { revision: draftPeriod.period.revision });
    await request(historyPeriodPath + '/lock', manager, 200, { revision: draftPeriod.period.revision });
    const { versions: [version] } = await request(historyPeriodPath + '/history', accountant, 200);
    const paymentId = await insertPaymentStatementFixture({
      code: 'BTT-2027-102',
      billingPeriod,
      volumePeriodId: initial.periodId,
      volumeLineId: initial.id,
      createdBy: ids.accountant,
      status: 'Issued',
    });

    const selection = { baseVersionId: version.id, lineIds: [initial.id] };
    const impact = await request(historyPeriodPath + '/unlock-impact', manager, 200, selection);
    const { request: proposal } = await request(historyPeriodPath + '/unlock-requests', manager, 200, payload({
      ...selection, impactToken: impact.token, discrepancy: 'Sai số lượng', reason: 'Đối chiếu lại', basis: 'Biên bản',
      scope: 'Một dòng', impact: 'Bảng đã phát hành dùng phiên bản cũ',
    }, 0));
    const proposalPath = rootPath + '/unlock-requests/' + proposal.id;
    await request(proposalPath + '/decision', boardForCodeSearch, 200, { approve: true, note: 'Đã xác minh' });
    await request(proposalPath + '/open', manager, 200, {});
    await request(`${rootPath}/${initial.id}/adjust`, staff, 200, payload({
      ...historyEntry, version: initial.version, quantity: 13, reason: 'Đối chiếu sau khi khóa lần đầu',
    }));
    const preview = await request(proposalPath + '/relock-preview', manager, 200);
    await request(proposalPath + '/relock', manager, 200, { revision: preview.revision });
    const historical = await request(`${historyPeriodPath}/history/detail?version=${version.id}`, accountant, 200);
    assert.deepEqual(historical.changes, []);
    assert(historical.payments.some(payment => payment.id === paymentId && payment.versionId === version.id));
    await browserFlow(browserPort, apiPort, { ...filterFixtures, historyA3: { periodId: initial.periodId, version, paymentId } });
  }

  console.log('PASS OUT upgrade, multi-line capture, scope checks, deduplication, document download, versions, review, return, locking and rejection of invalid outputs.');
}

try {
  await run();
} catch (error) {
  console.error(error);
  if (process.env.QTKD_OUTPUTS_DEBUG) console.error(logs.slice(-14_000));
  throw error;
} finally {
  if (api && api.exitCode === null) {
    const ended = new Promise(resolve => api.once('exit', resolve));
    api.kill();
    await ended;
  }
  if (socket) await socket.stop();
  await db.close();
  if (bootstrap) {
    await bootstrap.query(`DROP DATABASE ${nativeName}`);
    await bootstrap.end();
  }
  const resolved = await realpath(documents);
  if (dirname(resolved) === await realpath(tmpdir()) && basename(resolved).startsWith('qtkd-outputs-'))
    await rm(resolved, { recursive: true, force: true });
}
