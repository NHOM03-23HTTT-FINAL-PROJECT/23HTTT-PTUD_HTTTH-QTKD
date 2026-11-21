import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdtemp, readFile, readdir, realpath, rm } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';
import { hash } from 'bcryptjs';
import pg from 'pg';

const root = fileURLToPath(new URL('../../', import.meta.url));
const infrastructure = join(root, 'backend/src/QTKD.Infrastructure/Persistence');
const migrations = join(infrastructure, 'Migrations/Sql');
const { ids, tables } = JSON.parse(await readFile(join(infrastructure, 'Seed/demo-seed.json'), 'utf8'));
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
      }
      const columns = Object.keys(row).map(name => `"${name}"`).join(', ');
      await db.query(`INSERT INTO qtkd."${table}" (${columns})
        SELECT ${columns} FROM jsonb_populate_record(NULL::qtkd."${table}", $1::jsonb)`, [JSON.stringify(row)]);
    }
  }
  for (const department of tables.department)
    if (department.manager_id) await db.query('UPDATE qtkd.department SET manager_id=$1 WHERE department_id=$2', [department.manager_id, department.department_id]);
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

async function browserFlow(port, apiPort) {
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
      const page = await browser.newPage({ viewport: { width: 1440, height: 930 } });
      page.setDefaultTimeout(15_000);
      page.on('pageerror', error => pageErrors.push(error.message));
      await page.goto(url + path);
      await page.locator('input[name=username]').fill(tables.user_account.find(user => user.user_account_id === id).username);
      await page.locator('input[name=password]').fill(password);
      await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      return page;
    }
    const page = await open(ids.operationsStaff, '/san-luong/ghi-nhan');
    await page.getByRole('heading', { name: 'Ghi nhận sản lượng', exact: true }).waitFor();
    await page.getByRole('combobox', { name: /^Khách hàng/ }).selectOption(ids.customer);
    await page.getByRole('combobox', { name: /^Hợp đồng/ }).selectOption(ids.contract);
    await page.getByLabel('Kỳ ghi nhận *').fill('2027-01');
    await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).selectOption(ids.lifting);
    await page.getByLabel('Số lượng *').fill('11');
    await page.getByLabel('Thời điểm thực hiện *').fill('2027-01-06T09:30');
    await page.getByRole('combobox', { name: 'Khu vực', exact: true }).selectOption(ids.block);
    await page.getByLabel('Mã dòng chứng từ *').fill('BROWSER-OUT-01');
    await page.getByLabel('Đính kèm chứng từ *').setInputFiles({
      name: 'browser.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nBrowser test'),
    });
    if (process.env.QTKD_OUTPUTS_SCREENSHOT_DIR)
      await page.screenshot({ path: join(process.env.QTKD_OUTPUTS_SCREENSHOT_DIR, 'outputs-entry.png'), fullPage: true });
    await page.getByRole('button', { name: 'Kiểm tra dữ liệu' }).click();
    await page.getByRole('button', { name: 'Xác nhận ghi nhận' }).click();
    await page.getByRole('heading', { name: 'Chi tiết sản lượng' }).waitFor();
    await page.getByRole('link', { name: 'Điều chỉnh', exact: true }).click();
    await page.getByLabel('Số lượng *').fill('13');
    await page.getByLabel('Lý do điều chỉnh *').fill('Đối chiếu lại phiếu');
    await page.getByLabel('Đính kèm căn cứ *').setInputFiles({
      name: 'correction.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nBrowser correction'),
    });
    await page.getByRole('button', { name: 'Rà soát điều chỉnh' }).click();
    await page.getByRole('button', { name: 'Lưu điều chỉnh' }).click();
    await page.getByRole('heading', { name: 'Điều chỉnh đã thực hiện' }).waitFor();
    const detailPath = new URL(page.url()).pathname;
    await page.getByRole('link', { name: 'Chuẩn bị khóa kỳ', exact: true }).click();
    await page.getByRole('row').filter({ hasText: '01/2027' }).getByRole('link', { name: 'Xem kỳ' }).click();
    await page.getByRole('button', { name: 'Hoàn tất và chuyển xem xét' }).click();
    await page.getByText('Chờ xem xét', { exact: true }).first().waitFor();
    const manager = await open(ids.operationsManager, '/san-luong/ky/cho-xem-xet');
    await manager.getByRole('row').filter({ hasText: '01/2027' }).getByRole('link', { name: 'Xem xét' }).click();
    await manager.getByRole('button', { name: 'Xác nhận khóa kỳ' }).click();
    await manager.getByRole('button', { name: 'Xác nhận khóa', exact: true }).click();
    await manager.getByRole('heading', { name: 'Kỳ sản lượng đã khóa' }).waitFor();
    const accounting = await open(ids.accountant, detailPath);
    await accounting.getByRole('heading', { name: 'Chi tiết sản lượng' }).waitFor();
    await accounting.getByText('Đã khóa', { exact: true }).first().waitFor();
    assert.equal(await accounting.getByRole('link', { name: 'Điều chỉnh', exact: true }).count(), 0);
    const [download] = await Promise.all([
      accounting.waitForEvent('download'), accounting.getByRole('button', { name: 'Tải xuống' }).first().click(),
    ]);
    assert(download.suggestedFilename().endsWith('.pdf'));
    assert.deepEqual(pageErrors, []);
    console.log('PASS browser: real login, Figma-based entry, adjustment, submit, manager lock and accountant download.');
  } finally {
    if (browser) await browser.close();
    if (vite.exitCode === null) {
      const ended = new Promise(resolve => vite.once('exit', resolve));
      vite.kill();
      await ended;
    }
  }
}

try {
  const files = (await readdir(migrations)).filter(name => name.endsWith('.sql') && !name.includes('_EfHistoryRls')).sort();
  for (const file of files.filter(name => !name.includes('_Output')))
    await db.exec(await readFile(join(migrations, file), 'utf8'));
  await seed();
  // Apply OUT migrations after an existing locked period has already been written.
  const legacyRows = (await db.query('SELECT volume_line_id, volume_period_id, service_id, area_id, quantity FROM qtkd.volume_line ORDER BY volume_line_id')).rows;
  for (const file of files.filter(name => name.includes('_Output')))
    await db.exec(await readFile(join(migrations, file), 'utf8'));
  assert.deepEqual((await db.query('SELECT volume_line_id, volume_period_id, service_id, area_id, quantity FROM qtkd.volume_line ORDER BY volume_line_id')).rows, legacyRows);
  assert.equal((await db.query('SELECT status FROM qtkd.volume_period WHERE volume_period_id=$1', [ids.volume])).rows[0].status, 'Locked');

  const apiPort = await freePort();
  const browserPort = playwright ? await freePort() : null;
  const origin = browserPort ? `http://127.0.0.1:${browserPort}` : 'http://localhost:5173';
  const dbPort = nativePort ? Number(nativePort) : await freePort();
  if (!nativePort) {
    socket = new PGLiteSocketServer({ db, host: '127.0.0.1', port: dbPort, maxConnections: 4 });
    await socket.start();
  }
  api = spawn('dotnet', [join(root, 'backend/src/QTKD.Api/bin/Debug/net10.0/QTKD.Api.dll'), '--urls', `http://127.0.0.1:${apiPort}`], {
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
  async function request(path, token, expected, body) {
    const headers = new Headers({ Origin: origin, 'X-QTKD-CSRF': '1' });
    if (token) headers.set('Authorization', 'Bearer ' + token);
    if (body && !(body instanceof FormData)) headers.set('Content-Type', 'application/json');
    const response = await fetch(base + '/v1' + path, {
      headers, method: body ? 'POST' : 'GET', body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined,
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
  const data = { contractId: ids.contract, billingPeriod: '2026-11', lines: [entry('PC-Test-1 / 01')] };
  assert.equal((await request(rootPath + '/options', staff, 200)).contracts.some(c => c.id === ids.contract), true);
  const check = await request(rootPath + '/check', staff, 200, payload(data));
  assert.deepEqual(check.lines, [{ index: 0, error: null, exception: null, missingPrice: true }]);
  const wrongArea = { ...data, lines: [entry('NO-AREA-ACCESS', { areaId: ids.warehouse })] };
  await request(rootPath + '/check', staff, 403, payload(wrongArea));
  const batch = { ...data, lines: [entry('PC-Test-1 / 01'), entry('PC-Test-1 / 02')] };
  const created = (await request(rootPath, staff, 201, payload(batch, 2))).items;
  assert.equal(created.length, 2);
  const [line] = created;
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
  const firstReview = await request(periodPath + '/submit', staff, 200, { revision: original.period.revision });
  const fields = { ...entry(''), version: line.version, quantity: 26, reason: 'Đối chiếu lại chứng từ' };
  const adjusted = await request(rootPath + '/' + line.id + '/adjust', staff, 200, payload(fields));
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

  const outside = { contractId: ids.submittedContract, billingPeriod: data.billingPeriod, lines: [entry('EXCEPTION-1')] };
  const blockedCheck = await request(rootPath + '/check', staff, 200, payload(outside));
  assert.equal(blockedCheck.lines[0].exception, 'OUTPUT_OUTSIDE_TERM');
  const exception = (await request(rootPath, staff, 201, payload({ ...outside, acceptExceptions: true }))).items[0];
  const blocked = await request(rootPath + '/periods/' + exception.periodId, staff, 200);
  assert.equal(blocked.blockers[0], exception.id);
  await request(rootPath + '/periods/' + exception.periodId + '/submit', staff, 409, { revision: blocked.period.revision });
  await request(rootPath + '/area-sources', staff, 503);
  assert.equal((await db.query("SELECT count(*)::int AS count FROM qtkd.notification WHERE record_type='VolumePeriod' AND record_id=$1", [line.periodId])).rows[0].count, 7);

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
  if (browserPort) await browserFlow(browserPort, apiPort);

  console.log('PASS OUT upgrade, multi-line capture, scope checks, deduplication, document download, versions, review, return, locking and exceptions.');
} catch (error) {
  console.error(logs.slice(-14_000));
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
