// Disposable PostgreSQL (PGlite) + real API: contracts and appendices are drafted without an area, the Operations
// manager assigns it, and price lists price the service whatever its area.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createHmac, randomBytes, randomUUID } from 'node:crypto';
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';

const repo = fileURLToPath(new URL('../..', import.meta.url));
const tool = process.env.QTKD_DBTOOL_DLL ?? join(repo, 'backend/src/QTKD.DbTool/bin/Debug/net10.0/QTKD.DbTool.dll');
const apiDll = process.env.QTKD_CONTRACT_API_DLL ?? join(repo, 'backend/src/QTKD.Api/bin/Debug/net10.0/QTKD.Api.dll');
const temp = await mkdtemp(join(tmpdir(), 'qtkd-contract-areas-'));
const emptyEnv = join(temp, 'empty.env');
await writeFile(emptyEnv, '');
const signingKey = randomBytes(48).toString('hex');
const freePort = () => new Promise((resolve, reject) => {
  const socket = createServer();
  socket.on('error', reject);
  socket.listen(0, '127.0.0.1', () => { const { port } = socket.address(); socket.close(() => resolve(port)); });
});
const pass = (name) => console.log(`PASS ${name}`);

const db = await PGlite.create();
await db.exec('CREATE ROLE anon; CREATE ROLE authenticated;');
const dbPort = await freePort(), apiPort = await freePort();
const server = new PGLiteSocketServer({ db, port: dbPort, host: '127.0.0.1', maxConnections: 4 });
await server.start();
let api, logs = '';
try {
  for (const command of ['migrate', 'seed']) {
    const result = await new Promise((resolve) => {
      const child = spawn('dotnet', [tool, command, '--disposable-local', '--env', emptyEnv], { windowsHide: true, env: { ...process.env,
        DIRECT_URL: `postgresql://postgres@127.0.0.1:${dbPort}/postgres?schema=qtkd&sslmode=disable`, SEED_PASSWORD: `Aa1!${randomBytes(12).toString('hex')}` } });
      let out = '';
      child.stdout.on('data', (d) => (out += d)); child.stderr.on('data', (d) => (out += d));
      child.on('close', (code) => resolve({ code, out }));
    });
    assert.equal(result.code, 0, result.out);
  }
  pass('migrations and seed run');
  const rows = async (sql, args) => (await db.query(sql, args)).rows;
  await db.query('UPDATE qtkd.user_account SET must_change_password=false');

  api = spawn('dotnet', [apiDll, '--urls', `http://127.0.0.1:${apiPort}`], { cwd: join(repo, 'backend/src/QTKD.Api'), windowsHide: true,
    stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Testing', Notifications__Delivery__Enabled: 'false',
      ConnectionStrings__Identity: `Host=127.0.0.1;Port=${dbPort};Database=postgres;Username=postgres;SSL Mode=Disable;Pooling=false;Timeout=15;Command Timeout=30`,
      Storage__Root: temp, Jwt__SigningKey: signingKey, Jwt__Issuer: 'contract-test-identity', Jwt__Audience: 'contract-test-api',
      Cors__Origins__3: 'http://127.0.0.1:5999' } });
  api.stdout.on('data', (d) => (logs += d)); api.stderr.on('data', (d) => (logs += d));
  for (let n = 0; ; n++) {
    try { if ((await fetch(`http://127.0.0.1:${apiPort}/api/health`)).ok) break; } catch {}
    if (n > 300 || api.exitCode !== null) throw new Error(`API did not start: ${logs}`);
    await new Promise((r) => setTimeout(r, 100));
  }
  async function login(username) {
    const [{ user_account_id: userId }] = await rows('SELECT user_account_id FROM qtkd.user_account WHERE username=$1', [username]);
    const sid = randomUUID();
    await db.query(`INSERT INTO qtkd.login_session(login_session_id,user_account_id,refresh_token_hash,logout_token_hash,last_activity_at,expires_at)
      VALUES($1,$2,$3,$4,now(),now()+interval '1 hour')`, [sid, userId, randomBytes(32).toString('hex'), randomBytes(32).toString('hex')]);
    const encode = (value) => Buffer.from(JSON.stringify(value)).toString('base64url');
    const unsigned = `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode({ sub: userId, sid, iss: 'contract-test-identity', aud: 'contract-test-api', exp: Math.floor(Date.now() / 1000) + 3600 })}`;
    return `${unsigned}.${createHmac('sha256', signingKey).update(unsigned).digest('base64url')}`;
  }
  async function call(token, method, path, body) {
    const response = await fetch(`http://127.0.0.1:${apiPort}/api/v1${path}`, { method, headers: { Authorization: `Bearer ${token}`,
      'X-QTKD-CSRF': '1', Origin: 'http://127.0.0.1:5999', 'Idempotency-Key': randomUUID(), ...(body ? { 'Content-Type': 'application/json' } : {}) },
      body: body ? JSON.stringify(body) : undefined });
    return { status: response.status, body: response.status === 204 ? null : await response.json().catch(() => null) };
  }
  const expect = (result, status, code) => {
    assert.equal(result.status, status, JSON.stringify(result.body) + '\n' + logs.slice(-3000));
    if (code) assert.equal(result.body.code, code, JSON.stringify(result.body));
    return result.body;
  };
  const sales = await login('demo.sales'), operations = await login('demo.operations.manager'), staff = await login('demo.operations');

  // Contract: drafted without an area.
  const options = expect(await call(sales, 'GET', '/contracts/form-options'), 200);
  const handling = options.services.find((s) => s.serviceName.startsWith('Nâng hạ')), storage = options.services.find((s) => s.serviceName.startsWith('Lưu bãi'));
  const draft = { customerCode: options.customers[0].code, sourceMode: 'blank', templateCode: '', title: 'Area assignment', contractType: 'Kho bãi',
    effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31', value: '0', paymentTerm: '30 ngày', content: 'Nội dung',
    services: [{ id: 'line-1', ...handling, areaCode: '', estimatedQuantity: 10 }, { id: 'line-2', ...storage, areaCode: '', estimatedQuantity: 5 }] };
  const forged = structuredClone(draft);
  forged.services[0].areaCode = 'DEMO-B01';
  assert(expect(await call(sales, 'POST', '/contracts', { draft: forged }), 422, 'VALIDATION').fieldErrors.serviceAreas['line-1']);
  let contract = expect(await call(sales, 'POST', '/contracts', { draft }), 200).contract;
  assert.deepEqual(contract.services.map((s) => s.areaCode), ['', '']);
  pass('sales drafts a contract without areas and cannot set one');

  // The price list needs no area.
  const priceOptions = expect(await call(sales, 'GET', `/contracts/${contract.code}/price-list-options`), 200);
  assert(priceOptions.items.length === 2 && priceOptions.items.every((i) => i.areaId === null));
  const id = (name) => priceOptions.items.find((i) => i.serviceName === name).serviceId;
  const line = (serviceId, unitPrice, areaId = null) => ({ serviceId, areaId, unit: '', unitPrice, taxRate: 10 });
  const period = { effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31' };
  const [block] = await rows("SELECT area_id FROM qtkd.area WHERE area_code='DEMO-B01'");
  expect(await call(sales, 'POST', `/contracts/${contract.code}/price-lists`, { ...period, lines: [line(id(handling.serviceName), 100, block.area_id)] }), 422, 'VALIDATION');
  const priced = await call(sales, 'POST', `/contracts/${contract.code}/price-lists`, { ...period, lines: [line(id(handling.serviceName), 100), line(id(storage.serviceName), 20)] });
  assert(priced.status < 300, JSON.stringify(priced.body) + logs.slice(-3000));
  assert(priced.body.priceList.lines.every((l) => l.areaId === null));
  const priceCode = priced.body.priceList.code, auth = { Authorization: `Bearer ${sales}`, 'X-QTKD-CSRF': '1', Origin: 'http://127.0.0.1:5999' };
  const exported = await fetch(`http://127.0.0.1:${apiPort}/api/v1/price-lists/${priceCode}/export?format=docx&version=1&handover=true`, { headers: auth });
  assert.equal(exported.status, 200, await exported.clone().text());
  const today = new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
  expect(await call(sales, 'POST', `/price-lists/${priceCode}/sends`, { channel: 'ExportFile', recipientName: 'Khách hàng', format: 'docx', handoverDate: today,
    handoverToken: exported.headers.get('X-QTKD-Handover'), contentVersion: 1 }), 200);
  const agreement = new FormData();
  for (const [key, value] of Object.entries({ result: 'Agreed', responseDate: today, note: 'Đồng ý' })) agreement.set(key, value);
  agreement.set('file', new Blob(['%PDF-1.7 agreement'], { type: 'application/pdf' }), 'xac-nhan.pdf');
  const agreed = await fetch(`http://127.0.0.1:${apiPort}/api/v1/price-lists/${priceCode}/responses`, { method: 'POST', headers: { ...auth, 'Idempotency-Key': randomUUID() }, body: agreement });
  assert.equal(agreed.status, 200, await agreed.clone().text());
  assert.equal(expect(await call(sales, 'GET', `/contracts/${contract.code}`), 200).value, 1210);
  pass('price list is drafted and agreed per service before any area exists and values the contract');
  assert.equal(expect(await call(sales, 'GET', `/contracts/${contract.code}/submit-check`), 409, 'MISSING').items.filter((i) => i.startsWith('Khu vực')).length, 2);

  // Queue and assignment.
  expect(await call(sales, 'GET', '/contract-areas'), 403);
  expect(await call(staff, 'GET', '/contract-areas'), 403);
  let queue = expect(await call(operations, 'GET', '/contract-areas'), 200);
  let waiting = queue.items.find((d) => d.code === contract.code);
  assert.equal(waiting.services.length, 2);
  assert.equal(waiting.services.find((s) => s.serviceCode === handling.serviceCode).estimatedQuantity, 10);
  assert(!queue.areas.some((a) => a.areaCode === 'DEMO-B02'));
  assert.deepEqual(queue.areas.filter((a) => a.serviceCode === storage.serviceCode).map((a) => a.areaCode), ['DEMO-B01', 'DEMO-CFS']);
  const item = (doc, service) => doc.services.find((s) => s.serviceCode === service.serviceCode).itemId;
  const assign = (doc, pairs, version = doc.version) => call(operations, 'PUT', `/contract-areas/${doc.code}`,
    { baseVersion: version, assignments: pairs.map(([service, areaCode]) => ({ itemId: item(doc, service), areaCode })) });
  expect(await assign(waiting, [[handling, 'DEMO-B02']]), 409, 'AREA_INACTIVE');
  expect(await assign(waiting, [[handling, 'DEMO-CFS']]), 409, 'AREA_SERVICE_UNAVAILABLE');
  expect(await assign(waiting, [[handling, 'DEMO-B01']], waiting.version + 1), 409, 'CONFLICT');
  expect(await assign(waiting, [[handling, 'DEMO-B01']]), 204);
  const first = waiting;
  waiting = expect(await call(operations, 'GET', '/contract-areas'), 200).items.find((d) => d.code === contract.code);
  assert.equal(waiting.services.length, 1);
  expect(await assign({ ...first, version: waiting.version }, [[handling, 'DEMO-B01']]), 409, 'AREA_ALREADY_ASSIGNED');
  expect(await assign(waiting, [[storage, 'DEMO-CFS']]), 204);
  contract = expect(await call(sales, 'GET', `/contracts/${contract.code}`), 200);
  assert.deepEqual(contract.services.map((s) => s.areaCode).sort(), ['DEMO-B01', 'DEMO-CFS']);
  assert(!expect(await call(sales, 'GET', `/contracts/${contract.code}/submit-check`), 409, 'MISSING').items.some((i) => i.startsWith('Khu vực')));
  const notices = (await rows(`SELECT u.username, n.content FROM qtkd.notification n JOIN qtkd.user_account u ON u.user_account_id=n.recipient_id WHERE n.record_id=$1`, [contract.id]));
  assert.equal(notices.filter((n) => n.username === 'demo.operations.manager' && n.content.startsWith('Cần gán khu vực')).length, 1);
  assert.equal(notices.filter((n) => n.username === 'demo.sales' && n.content.startsWith('Đã gán khu vực')).length, 2);
  pass('operations manager assigns areas with the right checks and both sides are notified');

  const saved = { ...draft, title: 'Renamed', services: contract.services.map(({ id, serviceCode, serviceName, unit, requiresArea, areaCode, estimatedQuantity }) => ({ id, serviceCode, serviceName, unit, requiresArea, areaCode, estimatedQuantity })) };
  contract = expect(await call(sales, 'PUT', `/contracts/${contract.code}`, { baseVersion: contract.version, draft: saved }), 200);
  const moved = structuredClone(saved);
  moved.services.find((s) => s.serviceCode === storage.serviceCode).areaCode = 'DEMO-B01';
  expect(await call(sales, 'PUT', `/contracts/${contract.code}`, { baseVersion: contract.version, draft: moved }), 422, 'VALIDATION');
  pass('sales keeps assigned areas when editing but cannot change them');

  await db.query("UPDATE qtkd.area SET status='Suspended' WHERE area_code='DEMO-CFS'");
  waiting = expect(await call(operations, 'GET', '/contract-areas'), 200).items.find((d) => d.code === contract.code);
  assert.deepEqual(waiting.services.map((s) => s.suspendedArea), ['DEMO-CFS']);
  expect(await assign(waiting, [[storage, 'DEMO-B01']]), 204);
  await db.query("UPDATE qtkd.area SET status='Active' WHERE area_code='DEMO-CFS'");
  pass('an item whose area is suspended returns to the queue');

  const areaPrices = expect(await call(operations, 'GET', '/areas/DEMO-B01/price-lists'), 200);
  assert(Array.isArray(areaPrices));
  for (const path of [`/price-lists/lookup/coverage?contract=${contract.code}&from=2027-01-01`, `/price-lists/lookup?areaId=${block.area_id}`, `/price-lists/lookup?serviceGroup=all`])
    expect(await call(sales, 'GET', path), 200);
  const [list] = await rows('SELECT price_list_id FROM qtkd.price_list WHERE price_list_code=$1', [priced.body.priceList.code]);
  await db.query("SELECT qtkd.reconcile_price_billing($1,'2027-12-31')", [list.price_list_id]);
  assert.deepEqual((await rows("SELECT action FROM qtkd.audit_log WHERE entity_id=$1 AND action LIKE 'PRICE_BILLING%'", [list.price_list_id])).map((r) => r.action), ['PRICE_BILLING_CHECKED']);
  pass('price queries accept lines without an area');

  contract = expect(await call(sales, 'GET', `/contracts/${contract.code}`), 200);
  const file = new FormData();
  file.set('baseVersion', String(contract.version));
  file.set('file', new Blob(['%PDF-1.7 contract'], { type: 'application/pdf' }), 'hop-dong.pdf');
  const uploaded = await fetch(`http://127.0.0.1:${apiPort}/api/v1/contracts/${contract.code}/attachments`, { method: 'POST', headers: { ...auth, 'Idempotency-Key': randomUUID() }, body: file });
  assert.equal(uploaded.status, 200, await uploaded.clone().text());
  contract = (await uploaded.json()).contract;
  expect(await call(sales, 'POST', `/contracts/${contract.code}/submit`, { baseVersion: contract.version }), 200);
  contract = expect(await call(sales, 'GET', `/contracts/${contract.code}`), 200);
  assert.deepEqual([contract.status, contract.value], ['submitted', 1210]);
  pass('the contract is submitted with the prices agreed before the areas were assigned');

  // Appendix of the active contract, whose seeded prices still name their area.
  const [parent] = await rows("SELECT c.contract_code code, c.version FROM qtkd.contract c JOIN qtkd.price_list p USING(contract_id) WHERE c.status='Active' AND p.status='Effective' AND p.applied_from='2026-10-01' LIMIT 1");
  const adding = (areaCode) => ({ baseVersion: parent.version, draft: { title: 'Thêm khu vực', adjustmentTypes: ['services'], effectiveFrom: '2027-02-01', reason: 'Mở rộng',
    serviceChanges: [{ serviceCode: storage.serviceCode, areaCode, operation: 'add' }] } });
  expect(await call(sales, 'POST', `/contracts/${parent.code}/appendices`, adding('DEMO-CFS')), 422, 'VALIDATION');
  let appendix = expect(await call(sales, 'POST', `/contracts/${parent.code}/appendices`, adding(null)), 200).appendix;
  assert.equal(appendix.serviceChanges[0].areaCode, null);
  expect(await call(sales, 'GET', `/appendices/${appendix.code}/submit-check`), 409, 'MISSING');
  const source = expect(await call(sales, 'GET', `/appendices/${appendix.code}/price-list-options`), 200).sources[0];
  assert.deepEqual(source.additions.map((a) => a.serviceName), [storage.serviceName]);
  const version = await call(sales, 'POST', `/appendices/${appendix.code}/price-lists`, { sourceCode: source.code, effectiveFrom: '2027-02-01', effectiveTo: source.effectiveTo,
    lines: [...source.lines.map((l) => ({ ...l, unitPrice: l.unitPrice + 1 })), line(source.additions[0].serviceId, 25)] });
  assert(version.status < 300, JSON.stringify(version.body) + logs.slice(-3000));
  waiting = expect(await call(operations, 'GET', '/contract-areas'), 200).items.find((d) => d.code === appendix.code);
  assert.equal(waiting.parentCode, parent.code);
  expect(await assign(waiting, [[storage, 'DEMO-B01']]), 409, 'SERVICE_CHANGE_CONFLICT');
  expect(await assign(waiting, [[storage, 'DEMO-CFS']]), 204);
  appendix = expect(await call(sales, 'GET', `/appendices/${appendix.code}`), 200);
  assert.equal(appendix.serviceChanges[0].areaCode, 'DEMO-CFS');
  assert.equal(appendix.version, waiting.version + 1);
  expect(await call(sales, 'PUT', `/appendices/${appendix.code}`, { version: appendix.version, draft: { ...adding('DEMO-CFS').draft, title: 'Đổi tên' } }), 200);
  pass('an appendix follows the same assignment and keeps its price list');
} catch (error) {
  console.error(error);
  process.exitCode = 1;
} finally {
  api?.kill();
  await server.stop();
  await db.close();
  await new Promise((r) => setTimeout(r, 300));
  await rm(temp, { recursive: true, force: true });
}
