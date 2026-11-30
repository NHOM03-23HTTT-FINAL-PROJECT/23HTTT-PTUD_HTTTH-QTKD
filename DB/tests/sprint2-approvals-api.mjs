// Isolated PostgreSQL/WASM + the real .NET API. Never reads .env or connects to a shared database.
import assert from 'node:assert/strict';
import { readFile, readdir, mkdtemp, rm } from 'node:fs/promises';
import { resolve, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { tmpdir } from 'node:os';
import { createHmac, randomBytes, randomUUID } from 'node:crypto';
import { spawn } from 'node:child_process';
import { createServer } from 'node:net';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';

const repo = resolve(fileURLToPath(new URL('../..', import.meta.url)));
const db = await PGlite.create();
const root = await mkdtemp(join(tmpdir(), 'qtkd-sprint2-'));
let socket, api, logs = '', checks = 0;
const key = randomBytes(48).toString('hex');
const freePort = () => new Promise((res, rej) => { const s = createServer(); s.on('error', rej); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => res(p)); }); });
const pass = name => { checks++; console.log('PASS ' + name); };
const sql = (q, p = []) => db.query(q, p);
const fixture = JSON.parse(await readFile(join(repo, 'backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json'), 'utf8'));
async function insert(table, row) {
  const cols = Object.keys(row).map(c => `"${c}"`).join(',');
  await sql(`INSERT INTO qtkd."${table}" (${cols}) SELECT ${cols} FROM jsonb_populate_record(NULL::qtkd."${table}",$1::jsonb) ON CONFLICT DO NOTHING`, [JSON.stringify(row)]);
}
try {
  const dir = join(repo, 'backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql');
  for (const name of (await readdir(dir)).filter(n => n.endsWith('.sql') && !n.includes('_EfHistoryRls')).sort()) await db.exec(await readFile(join(dir, name), 'utf8'));
  for (const table of ['role_definition', 'permission', 'role_permission', 'department', 'user_account', 'service', 'area', 'customer'])
    for (const source of fixture.tables[table]) await insert(table, table === 'department' ? { ...source, manager_id: null } : table === 'user_account' ? { ...source, must_change_password: false } : source);
  for (const d of fixture.tables.department) await sql('UPDATE qtkd.department SET manager_id=$2 WHERE department_id=$1', [d.department_id, d.manager_id]);
  const users = fixture.tables.user_account;
  const staff = users.find(u => u.username === 'demo.sales'), manager = users.find(u => u.username === 'demo.sales.manager'), board = users.find(u => u.username === 'demo.board.chair');
  const legal = users.find(u => u.username === 'demo.legal'), legalManager = users.find(u => u.username === 'demo.legal.manager');
  const other = { ...staff, user_account_id: randomUUID(), username: 'isolated.other', company_email: 'other@example.invalid', must_change_password: false }; await insert('user_account', other);
  const wrongBoard = { ...other, user_account_id: randomUUID(), username: 'isolated.wrong-department', company_email: 'wrong-department@example.invalid', role: 'BoardMember' };
  await insert('user_account', wrongBoard);
  const source = fixture.tables.contract.find(c => c.document_type === 'Contract' && c.owner_id === staff.user_account_id && fixture.tables.contract_item.some(i => i.contract_id === c.contract_id));
  let number = 0;
  async function contract(status = 'Signed', appendix = false) {
    const id = randomUUID(), code = `ISO-${++number}`;
    await insert('contract', { ...source, contract_id: id, contract_code: code, status, version: 1, start_date: '2026-01-01', end_date: '2035-12-31',
      document_type: appendix ? 'Appendix' : 'Contract', parent_contract_id: appendix ? main.id : null, owning_department_id: staff.department_id });
    for (const i of fixture.tables.contract_item.filter(i => i.contract_id === source.contract_id))
      await insert('contract_item', { ...i, contract_item_id: randomUUID(), contract_id: id });
    return { id, code };
  }
  const main = await contract();
  const sessions = new Map();
  for (const u of [staff, manager, board, other, legal, legalManager]) {
    const sid = randomUUID(); sessions.set(u.user_account_id, sid);
    await sql("INSERT INTO qtkd.login_session(login_session_id,user_account_id,refresh_token_hash,logout_token_hash,expires_at,last_activity_at) VALUES($1,$2,$3,$4,now()+interval '1 hour',now())", [sid, u.user_account_id, randomBytes(32).toString('hex'), randomBytes(32).toString('hex')]);
  }
  function token(user) {
    const b64 = v => Buffer.from(JSON.stringify(v)).toString('base64url');
    const value = `${b64({ alg: 'HS256', typ: 'JWT' })}.${b64({ sub: user.user_account_id, sid: sessions.get(user.user_account_id), iss: 'sprint2-test', aud: 'sprint2-api', exp: Math.floor(Date.now() / 1000) + 3600 })}`;
    return `${value}.${createHmac('sha256', key).update(value).digest('base64url')}`;
  }
  const port = await freePort(), apiPort = await freePort(), uiPort = await freePort(), origin = 'http://localhost:5173';
  socket = new PGLiteSocketServer({ db, host: '127.0.0.1', port }); await socket.start();
  api = spawn('dotnet', [join(repo, 'backend/src/QTKD.Api/bin/Debug/net10.0/QTKD.Api.dll'), '--urls', `http://127.0.0.1:${apiPort}`], {
    cwd: join(repo, 'backend/src/QTKD.Api'), windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'], env: {
      ...process.env, ASPNETCORE_ENVIRONMENT: 'Testing', Notifications__Delivery__Enabled: 'false', Storage__Root: root,
      ConnectionStrings__Identity: `Host=127.0.0.1;Port=${port};Database=postgres;Username=postgres;SSL Mode=Disable;Pooling=false;Timeout=5;Command Timeout=10`,
      Jwt__SigningKey: key, Jwt__Issuer: 'sprint2-test', Jwt__Audience: 'sprint2-api', Cors__Origins__0: origin, Cors__Origins__1: `http://127.0.0.1:${uiPort}`,
    },
  });
  api.stdout.on('data', c => { logs += c; }); api.stderr.on('data', c => { logs += c; });
  for (let n = 0; n < 100; n++) {
    try { if ((await fetch(`http://127.0.0.1:${apiPort}/api/health`)).ok) break; } catch {}
    if (api.exitCode !== null) throw new Error('API exited');
    await new Promise(r => setTimeout(r, 100));
  }
  async function call(path, user = staff, method = 'GET', body, requestKey, csrf = true) {
    const headers = { ...(user ? { Authorization: `Bearer ${token(user)}` } : {}), ...(csrf ? { Origin: origin, 'X-QTKD-CSRF': '1' } : {}),
      ...(requestKey ? { 'Idempotency-Key': requestKey } : {}), ...(body && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}) };
    const r = await fetch(`http://127.0.0.1:${apiPort}/api/v1${path}`, { method, headers, body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined });
    return { status: r.status, body: await r.json().catch(() => null) };
  }
  async function success(path, user, method, body, requestKey = randomUUID()) {
    const r = await call(path, user, method, body, requestKey); assert.equal(r.status, 200, `${path}: ${JSON.stringify(r.body)}`); return r.body;
  }
  const item = (await sql('SELECT * FROM qtkd.contract_item WHERE contract_id=$1 LIMIT 1', [main.id])).rows[0];
  const created = await success(`/contracts/${main.code}/price-lists`, staff, 'POST', { effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31', lines: [{ serviceId: item.service_id, areaId: item.area_id, unit: 'container', unitPrice: 1200, taxRate: 8 }] });
  const code = created.priceList.code, path = `/price-lists/${code}/approval`;
  assert.equal((await call(path, null)).status, 401);
  assert.equal((await call(path, other)).status, 404);
  assert.equal((await call(path, board)).status, 404);
  const previewPath = path + '/submit-preview?version=1';
  assert.equal((await call(previewPath, other)).status, 404);
  assert.equal((await call(previewPath)).body.code, 'CUSTOMER_CONFIRMATION_REQUIRED');
  assert.equal((await call(path + '/submit', staff, 'POST', { baseVersion: 1 }, randomUUID(), false)).status, 403);
  assert.equal((await call(path + '/submit', staff, 'POST', { baseVersion: 1 }, randomUUID())).body.code, 'CUSTOMER_CONFIRMATION_REQUIRED');
  pass('price scope, authentication, CSRF and mandatory customer confirmation');
  const today = new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
  async function handover(priceCode) {
    const detail = await success(`/price-lists/${priceCode}`, staff);
    const contentVersion = detail.priceList.version;
    const downloaded = await fetch(`http://127.0.0.1:${apiPort}/api/v1/price-lists/${priceCode}/export?format=docx&handover=true&version=${contentVersion}`,
      {headers:{Authorization:`Bearer ${token(staff)}`}});
    assert.equal(downloaded.status, 200);
    const bytes = Buffer.from(await downloaded.arrayBuffer());
    assert.equal(bytes.subarray(0,2).toString(), 'PK');
    const handoverToken = downloaded.headers.get('X-QTKD-Handover');
    assert(handoverToken);
    await success(`/price-lists/${priceCode}/sends`, staff, 'POST', { channel: 'ExportFile', recipientName: 'Isolated recipient', format: 'docx',
      handoverDate: today, contentVersion, handoverToken });
  }
  await handover(code);
  const form = new FormData(); form.set('result', 'Agreed'); form.set('responseDate', today); form.set('note', 'Test only'); form.set('file', new Blob(['%PDF-1.4\nfixture'], { type: 'application/pdf' }), 'confirmation.pdf');
  await success(`/price-lists/${code}/responses`, staff, 'POST', form);
  const preview = await success(previewPath);
  assert.equal(preview.version, 1);
  assert.equal(preview.roundNo, 1);
  assert.deepEqual(preview.firstApprover, { id: manager.user_account_id, name: manager.full_name });
  assert.equal(preview.confirmation.documentName, 'confirmation.pdf');
  assert.equal((await success(path)).rounds.length, 0, 'Preview must never start a round');
  const expected = { roundNo: preview.roundNo, firstApproverId: preview.firstApprover.id, confirmationId: preview.confirmation.id };
  const stalePreview = await call(path + '/submit', staff, 'POST',
    { baseVersion: 1, expected: { ...expected, firstApproverId: other.user_account_id } }, randomUUID());
  assert.equal(stalePreview.status, 409);
  assert.equal(stalePreview.body.code, 'SUBMISSION_PREVIEW_CHANGED');
  assert.equal((await success(path)).rounds.length, 0);
  pass('submission preview resolves the actual reviewer without writing and refuses an outdated routing preview');
  const request = { baseVersion: 1, expected };
  let submitted = await success(path + '/submit', staff, 'POST', request, 'submit-once');
  assert.equal(submitted.progress.status, 'Submitted'); assert.equal(submitted.progress.rounds.length, 1);
  assert.equal(submitted.progress.rounds[0].steps.length, 2);
  assert.equal(submitted.progress.rounds[0].steps[0].assigneeId, preview.firstApprover.id);
  assert.equal(submitted.progress.rounds[0].snapshot.confirmation.id, preview.confirmation.id);
  assert(!JSON.stringify(submitted).includes('documentPath'));
  assert.equal((await success(path + '/submit', staff, 'POST', request, 'submit-once')).replayed, true);
  assert.equal((await call(path + '/submit', staff, 'POST', { baseVersion: 1 }, 'another-submit')).status, 409);
  pass('price submission creates exactly one immutable two-step round and replays safely');
  const firstRound = submitted.progress.rounds[0];
  const wrong = await call(path + '/decisions', board, 'POST', { roundId: firstRound.id, stepId: firstRound.steps[1].id, baseVersion: 1, action: 'approve', comment: 'Skip' }, randomUUID());
  assert(wrong.status === 403 || wrong.status === 404);
  const withdrawn = await success(path + '/withdraw', staff, 'POST', { roundId: firstRound.id, baseVersion: 1, reason: 'Need correction' });
  assert.equal(withdrawn.progress.status, 'Draft'); assert.equal(withdrawn.progress.rounds[0].result, 'Withdrawn');
  assert(withdrawn.progress.rounds[0].steps.every(s => s.status === 'Skipped'));
  assert.equal((await success(`/price-lists/${code}`, staff)).confirmation.state, 'Agreed');
  pass('withdrawal closes tasks, preserves confirmation, and rejects a skipped board step');
  submitted = await success(path + '/submit', staff, 'POST', { baseVersion: 1 });
  let round = submitted.progress.rounds[0];
  assert.equal(round.no, 2);
  const decision = { roundId: round.id, stepId: round.steps[0].id, baseVersion: 1, action: 'approve', comment: 'Sales approves' };
  assert.equal((await call(path + '/decisions', manager, 'POST', { ...decision, comment: '' }, randomUUID())).status, 422);
  let next = await success(path + '/decisions', manager, 'POST', decision, 'sales-decision');
  assert.equal(next.progress.status, 'UnderReview'); assert.equal(next.progress.rounds[0].steps[1].assigneeId, null);
  assert.equal((await success(path + '/decisions', manager, 'POST', decision, 'sales-decision')).replayed, true);
  assert.equal((await call(path + '/withdraw', staff, 'POST', { roundId: round.id, baseVersion: 1, reason: 'Too late' }, randomUUID())).status, 409);
  assert.equal((await call(path + '/decisions', manager, 'POST', decision, randomUUID())).status, 409);
  pass('sales decision requires comment, cannot repeat, and makes withdrawal unavailable');
  const boardView = await success(path, board);
  assert.equal(boardView.canAssign, true);
  assert(!boardView.candidates.some(c => c.id === wrongBoard.user_account_id));
  assert.equal((await call(path + '/assign', board, 'POST', { roundId: round.id, stepId: round.steps[1].id, baseVersion: 1, assigneeId: wrongBoard.user_account_id }, randomUUID())).body.code, 'INVALID_ASSIGNEE');
  await success(path + '/assign', board, 'POST', { roundId: round.id, stepId: round.steps[1].id, baseVersion: 1, assigneeId: board.user_account_id });
  next = await success(path + '/decisions', board, 'POST', { roundId: round.id, stepId: round.steps[1].id, baseVersion: 1, action: 'revision', comment: 'Please revise' });
  assert.equal(next.progress.status, 'RevisionRequested'); assert.equal(next.progress.rounds[0].result, 'RevisionRequested');
  submitted = await success(path + '/submit', staff, 'POST', { baseVersion: 1 }); round = submitted.progress.rounds[0];
  await success(path + '/decisions', manager, 'POST', { ...decision, roundId: round.id, stepId: round.steps[0].id });
  await success(path + '/assign', board, 'POST', { roundId: round.id, stepId: round.steps[1].id, baseVersion: 1, assigneeId: board.user_account_id });
  next = await success(path + '/decisions', board, 'POST', { roundId: round.id, stepId: round.steps[1].id, baseVersion: 1, action: 'approve', comment: 'Approved internally' });
  assert.equal(next.progress.status, 'Approved'); assert.equal(next.progress.rounds[0].result, 'Completed');
  assert.equal(next.progress.rounds.length, 3); assert.equal(next.progress.rounds[2].result, 'Withdrawn');
  assert.equal((await sql('SELECT applied_at FROM qtkd.price_list WHERE price_list_code=$1', [code])).rows[0].applied_at, null);
  pass('board assignment, revision/resubmission, history preservation and Approved without automatic application');
  // A competing approved price is imported only into this isolated fixture to emulate a conflict arriving while waiting.
  const conflictDoc = await contract();
  const conflictItem = (await sql('SELECT * FROM qtkd.contract_item WHERE contract_id=$1 LIMIT 1', [conflictDoc.id])).rows[0];
  const conflictPrice = (await success(`/contracts/${conflictDoc.code}/price-lists`, staff, 'POST', { effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31',
    lines: [{ serviceId: conflictItem.service_id, areaId: conflictItem.area_id, unit: 'container', unitPrice: 1000, taxRate: 8 }] })).priceList;
  const conflictPath = `/price-lists/${conflictPrice.code}/approval`;
  async function confirmPrice(priceCode) {
    await handover(priceCode);
    const f = new FormData(); f.set('result', 'Agreed'); f.set('responseDate', today); f.set('note', 'Test only'); f.set('file', new Blob(['%PDF-1.4\ntest'], { type: 'application/pdf' }), 'confirmation.pdf');
    await success(`/price-lists/${priceCode}/responses`, staff, 'POST', f);
  }
  await confirmPrice(conflictPrice.code);
  let conflictProgress = (await success(conflictPath + '/submit', staff, 'POST', { baseVersion: 1 })).progress;
  const collisionId = randomUUID();
  await insert('price_list', { price_list_id: collisionId, contract_id: conflictDoc.id, created_by: staff.user_account_id, owner_id: staff.user_account_id,
    status: 'Approved', approved_at: new Date().toISOString(), effective_from: '2027-06-01', effective_to: '2027-06-30' });
  await sql("SELECT set_config('qtkd.history_import','on',false)");
  await insert('price_list_line', { price_list_line_id: randomUUID(), price_list_id: collisionId, contract_item_id: conflictItem.contract_item_id,
    contract_id: conflictDoc.id, service_id: conflictItem.service_id, area_id: conflictItem.area_id, unit: 'container', unit_price: 2000, tax_rate: 8 });
  await sql("SELECT set_config('qtkd.history_import','off',false)");
  const conflictRound = conflictProgress.rounds[0];
  const conflictDecision = { roundId: conflictRound.id, stepId: conflictRound.steps[0].id, baseVersion: 1, action: 'approve', comment: 'Check overlap' };
  const overlap = await call(conflictPath + '/decisions', manager, 'POST', conflictDecision, randomUUID());
  assert.equal(overlap.body.code, 'PRICE_OVERLAP'); assert(overlap.body.conflicts[0].service);
  assert.equal(overlap.body.conflicts[0].from, '2027-06-01');
  conflictProgress = (await success(conflictPath + '/decisions', manager, 'POST', { ...conflictDecision, action: 'reject', comment: 'Conflicting approved price' })).progress;
  assert.equal(conflictProgress.status, 'Rejected');
  await sql("UPDATE qtkd.price_list SET status='Expired' WHERE price_list_id=$1", [collisionId]);
  await sql('UPDATE qtkd.price_list SET version=version+1 WHERE price_list_id=$1', [conflictPrice.id]);
  assert.equal((await call(conflictPath + '/submit', staff, 'POST', { baseVersion: 1 }, randomUUID())).body.code, 'CONFLICT');
  assert.equal((await call(conflictPath + '/submit', staff, 'POST', { baseVersion: 2 }, randomUUID())).body.code, 'CUSTOMER_CONFIRMATION_REQUIRED');
  await confirmPrice(conflictPrice.code);
  conflictProgress = (await success(conflictPath + '/submit', staff, 'POST', { baseVersion: 2 })).progress;
  assert.equal(conflictProgress.status, 'Submitted'); assert.equal(conflictProgress.rounds.length, 2);
  assert.equal(conflictProgress.rounds[1].result, 'Rejected');
  pass('late price overlap blocks approval, rejection is retained, and changed content needs a fresh customer confirmation');
  await sql("DELETE FROM qtkd.role_permission WHERE role='SalesManager' AND permission_code='approvals.approve'");
  assert.equal((await call(conflictPath + '/decisions', manager, 'POST', { ...conflictDecision, roundId: conflictProgress.rounds[0].id, stepId: conflictProgress.rounds[0].steps[0].id, baseVersion: 2 }, randomUUID())).status, 403);
  await sql("INSERT INTO qtkd.role_permission(role,permission_code) VALUES('SalesManager','approvals.approve')");
  pass('revoked reviewer permissions cannot execute a decision');
  // Version dates must be rechecked at the final decision; rejected/cancelled statements do not reserve a period.
  const versionId = randomUUID();
  await insert('price_list', { price_list_id: versionId, contract_id: main.id, parent_price_list_id: created.priceList.id, version_no: 2,
    created_by: staff.user_account_id, owner_id: staff.user_account_id, status: 'Draft', effective_from: '2027-02-01', effective_to: '2027-12-31', adjustment_reason: 'Isolated price revision' });
  await insert('price_list_line', { price_list_line_id: randomUUID(), price_list_id: versionId, contract_item_id: item.contract_item_id,
    contract_id: main.id, service_id: item.service_id, area_id: item.area_id, unit: 'container', unit_price: 1500, tax_rate: 8 });
  const versionCode = (await sql('SELECT price_list_code FROM qtkd.price_list WHERE price_list_id=$1', [versionId])).rows[0].price_list_code;
  const volumeId = randomUUID(), paymentId = randomUUID();
  await sql("SELECT set_config('qtkd.history_import','on',false)");
  await insert('volume_period', { ...fixture.tables.volume_period[0], volume_period_id: volumeId, contract_id: main.id, billing_period: '2027-02' });
  await insert('payment_statement', { ...fixture.tables.payment_statement[0], payment_statement_id: paymentId, contract_id: main.id, price_list_id: created.priceList.id,
    volume_period_id: volumeId, billing_period: '2027-02', status: 'Rejected', issued_at: null, is_locked: false });
  await sql("UPDATE qtkd.payment_statement SET status='Draft' WHERE payment_statement_id=$1", [paymentId]);
  await confirmPrice(versionCode);
  const versionPath = `/price-lists/${versionCode}/approval`;
  const versionProgress = (await success(versionPath + '/submit', staff, 'POST', { baseVersion: 1 })).progress;
  const versionRound = versionProgress.rounds[0];
  await success(versionPath + '/decisions', manager, 'POST', { roundId: versionRound.id, stepId: versionRound.steps[0].id, baseVersion: 1, action: 'approve', comment: 'Version checked' });
  await success(versionPath + '/assign', board, 'POST', { roundId: versionRound.id, stepId: versionRound.steps[1].id, baseVersion: 1, assigneeId: board.user_account_id });
  await sql("UPDATE qtkd.payment_statement SET status='Draft' WHERE payment_statement_id=$1", [paymentId]);
  const usageId = randomUUID();
  await insert('volume_line', { volume_line_id: usageId, volume_period_id: volumeId, service_id: item.service_id, area_id: item.area_id, quantity: 1 });
  await sql("SELECT set_config('qtkd.history_import','off',false)");
  const originalLine = (await sql('SELECT price_list_line_id FROM qtkd.price_list_line WHERE price_list_id=$1 AND service_id=$2',
    [created.priceList.id, item.service_id])).rows[0].price_list_line_id;
  await insert('payment_statement_line', { payment_statement_line_id: randomUUID(), payment_statement_id: paymentId, price_list_line_id: originalLine,
    volume_line_id: usageId, quantity: 1, unit_price: 1000, amount: 1000, is_mandatory: true });
  assert.equal((await call(versionPath + '/decisions', board, 'POST', { roundId: versionRound.id, stepId: versionRound.steps[1].id, baseVersion: 1, action: 'approve', comment: 'Recheck billed period' }, randomUUID())).body.code, 'PRICE_VERSION_DATE_INVALID');
  assert.equal((await success(versionPath, board)).status, 'UnderReview');
  pass('new versions retain their original scope and final approval rechecks newly billed periods');
  async function submittedDocument(appendix = false) {
    const doc = await contract('Submitted', appendix), roundId = randomUUID();
    await insert('approval_round', { approval_round_id: roundId, record_type: 'Contract', contract_id: doc.id, record_version: 1, round_no: 1,
      submitted_by: staff.user_account_id, result: 'Running', record_snapshot: { workflow: { version: 1, stages: ['SalesManager'] } } });
    await insert('approval_step', { approval_step_id: randomUUID(), approval_round_id: roundId, step_name: 'Sales', step_order: 1, assignee_id: manager.user_account_id, assigned_at: new Date().toISOString(), step_status: 'Pending' });
    return { ...doc, roundId };
  }
  for (const appendix of [false, true]) {
    const doc = await submittedDocument(appendix), p = `/documents/${doc.code}`;
    assert.equal((await success(p + '/withdrawals')).canRequest, true);
    const request = await success(p + '/withdrawals', staff, 'POST', { baseVersion: 1, reason: '' }, 'request-withdraw');
    assert.equal((await sql('SELECT status FROM qtkd.contract WHERE contract_id=$1', [doc.id])).rows[0].status, 'Submitted');
    await success(p + `/withdrawals/${request.requestId}/decision`, manager, 'POST', { roundId: doc.roundId, baseVersion: 1, approve: true, comment: 'Returned' });
    assert.equal((await sql('SELECT status FROM qtkd.contract WHERE contract_id=$1', [doc.id])).rows[0].status, 'Draft');
    assert.equal((await sql('SELECT result FROM qtkd.approval_round WHERE approval_round_id=$1', [doc.roundId])).rows[0].result, 'Withdrawn');
    pass(`contract withdrawal requires manager return (${appendix ? 'appendix' : 'contract'})`);
  }
  const late = await submittedDocument();
  await sql("UPDATE qtkd.approval_step SET step_status='Reviewing',accepted_at=now() WHERE approval_round_id=$1", [late.roundId]);
  assert.equal((await call(`/documents/${late.code}/withdrawals`, staff, 'POST', { baseVersion: 1 }, randomUUID())).body.code, 'WITHDRAWAL_TOO_LATE');
  pass('contract cannot be withdrawn after review starts');
  for (const appendix of [false, true]) {
    const doc = await submittedDocument(appendix), p = `/documents/${doc.code}`;
    const cancel = await success(p + '/cancellation-requests', staff, 'POST', { baseVersion: 1, party: 'customer', reason: 'Stop processing' });
    const request = cancel.contract.cancellationRequests[0];
    assert([403, 404].includes((await call(p + `/cancellation-requests/${request.id}/decision`, board, 'POST', { baseVersion: 1, approve: true }, randomUUID())).status));
    const done = await success(p + `/cancellation-requests/${request.id}/decision`, manager, 'POST', { baseVersion: 1, approve: true, reason: 'Confirmed' });
    assert.equal(done.contract.status, 'cancelled');
    assert.equal((await sql('SELECT end_reason FROM qtkd.approval_round WHERE approval_round_id=$1', [doc.roundId])).rows[0].end_reason, 'DocumentCancelled');
    assert.equal(Number((await sql('SELECT count(*) FROM qtkd.contract_delivery WHERE contract_id=$1', [doc.id])).rows[0].count), 1);
    pass(`unsigned cancellation closes approval and queues customer notice (${appendix ? 'appendix' : 'contract'})`);
  }
  const approved = await contract('Approved');
  const signingId = randomUUID();
  await insert('signing_session', { signing_session_id: signingId, record_type: 'Contract', contract_id: approved.id, status: 'Signing', sent_at: new Date().toISOString(),
    provider_session_id: randomUUID(), company_signer_id: board.user_account_id, customer_signer_name: 'Isolated recipient', customer_signer_email: 'recipient@example.invalid', sent_by: staff.user_account_id });
  let cancellation = await success(`/documents/${approved.code}/cancellation-requests`, staff, 'POST', { baseVersion: 1, party: 'company', reason: 'Cancel before signing' });
  let req = cancellation.contract.cancellationRequests[0];
  cancellation = await success(`/documents/${approved.code}/cancellation-requests/${req.id}/decision`, manager, 'POST', { baseVersion: req.version, approve: true });
  req = cancellation.contract.cancellationRequests[0]; assert.equal(req.status, 'pending-board');
  cancellation = await success(`/documents/${approved.code}/cancellation-requests/${req.id}/decision`, board, 'POST', { baseVersion: req.version, approve: true });
  assert.equal(cancellation.contract.status, 'cancelled');
  assert.equal((await sql('SELECT status FROM qtkd.signing_session WHERE signing_session_id=$1', [signingId])).rows[0].status, 'Cancelled');
  pass('Approved cancellation requires both decisions and atomically stops unsigned signing');
  const closing = await contract('Approved');
  const [closingA, closingB] = (await sql('SELECT * FROM qtkd.contract_item WHERE contract_id=$1 ORDER BY contract_item_id', [closing.id])).rows;
  assert(closingB, 'fixture contract needs two items');
  const priceOn = async line => (await success(`/contracts/${closing.code}/price-lists`, staff, 'POST', { effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31',
    lines: [{ serviceId: line.service_id, areaId: line.area_id, unit: 'container', unitPrice: 900, taxRate: 8 }] })).priceList.code;
  const draftCode = await priceOn(closingA), pendingCode = await priceOn(closingB);
  await handover(draftCode);
  await confirmPrice(pendingCode);
  await success(`/price-lists/${pendingCode}/approval/submit`, staff, 'POST', { baseVersion: (await success(`/price-lists/${pendingCode}`, staff)).priceList.version });
  let closingCancel = await success(`/documents/${closing.code}/cancellation-requests`, staff, 'POST', { baseVersion: 1, party: 'customer', reason: 'Customer stops' });
  let closingReq = closingCancel.contract.cancellationRequests[0];
  closingCancel = await success(`/documents/${closing.code}/cancellation-requests/${closingReq.id}/decision`, manager, 'POST', { baseVersion: closingReq.version, approve: true });
  closingReq = closingCancel.contract.cancellationRequests[0];
  closingCancel = await success(`/documents/${closing.code}/cancellation-requests/${closingReq.id}/decision`, board, 'POST', { baseVersion: closingReq.version, approve: true });
  assert.equal(closingCancel.contract.status, 'cancelled');
  for (const priceCode of [draftCode, pendingCode]) {
    const view = await success(`/price-lists/${priceCode}`, staff);
    assert.equal(view.priceList.status, 'Cancelled', priceCode);
    assert.equal(view.priceList.cancellation.reason, 'Hợp đồng bị hủy/chấm dứt');
    assert.equal(view.priceList.cancellation.noticeState, 'Pending');
  }
  const closedRound = (await sql('SELECT r.result, r.end_reason FROM qtkd.approval_round r JOIN qtkd.price_list p ON p.price_list_id=r.price_list_id WHERE p.price_list_code=$1', [pendingCode])).rows;
  assert.deepEqual(closedRound, [{ result: 'Withdrawn', end_reason: 'DocumentCancelled' }]);
  const told = (await sql("SELECT n.recipient_id, p.price_list_code FROM qtkd.notification n JOIN qtkd.price_list p ON p.price_list_id=n.record_id WHERE p.contract_id=$1 AND n.content LIKE '%bị hủy%'", [closing.id])).rows;
  assert.equal(told.filter(n => n.recipient_id === staff.user_account_id).length, 2);
  assert(told.some(n => n.recipient_id === manager.user_account_id && n.price_list_code === pendingCode));
  assert.equal(Number((await sql("SELECT count(*) FROM qtkd.audit_log a JOIN qtkd.price_list p ON p.price_list_id=a.entity_id WHERE p.contract_id=$1 AND a.action='PRICE_CANCELLED'", [closing.id])).rows[0].count), 2);
  pass('cancelling a contract cancels its unapproved price lists, stops their approval and notifies the owner, approvers and customer');
  const appendixParent = await contract();
  let actualAppendix = (await success(`/contracts/${appendixParent.code}/appendices`, staff, 'POST', { baseVersion: 1,
    draft: { title: 'Isolated terms appendix', reason: 'Terms update', effectiveFrom: '2027-01-01', applicableUntil: null,
      adjustmentTypes: ['terms'], serviceChanges: [], termsBefore: '', termsAfter: 'Updated terms for isolated test' } })).appendix;
  const attachment = new FormData(); attachment.set('baseVersion', String(actualAppendix.version));
  attachment.set('file', new Blob(['%PDF-1.4\nappendix fixture'], { type: 'application/pdf' }), 'appendix.pdf');
  actualAppendix = (await success(`/appendices/${actualAppendix.code}/attachments`, staff, 'POST', attachment)).appendix;
  const previousRound = randomUUID();
  await sql("UPDATE qtkd.contract SET status='Submitted' WHERE contract_id=$1", [actualAppendix.id]);
  await insert('approval_round', { approval_round_id: previousRound, record_type: 'Contract', contract_id: actualAppendix.id, record_version: actualAppendix.version,
    round_no: 1, submitted_by: staff.user_account_id, result: 'Running', record_snapshot: { content: 'Previously submitted terms', workflow: { version: 1, stages: ['SalesManager', 'LegalStaff', 'BoardMember'] } } });
  await insert('approval_step', { approval_step_id: randomUUID(), approval_round_id: previousRound, step_name: 'Sales', step_order: 1,
    assignee_id: manager.user_account_id, assigned_at: new Date().toISOString(), step_status: 'Pending' });
  const actualWithdrawal = await success(`/documents/${actualAppendix.code}/withdrawals`, staff, 'POST', { baseVersion: actualAppendix.version, reason: 'Correct the appendix' });
  await success(`/documents/${actualAppendix.code}/withdrawals/${actualWithdrawal.requestId}/decision`, manager, 'POST', { roundId: previousRound, baseVersion: actualAppendix.version, approve: true });
  assert.equal((await success(`/appendices/${actualAppendix.code}`)).availableActions.resubmitWithdrawn, true);
  actualAppendix = (await success(`/appendices/${actualAppendix.code}`, staff, 'PUT', { version: actualAppendix.version,
    draft: { title: 'Isolated terms appendix', reason: 'Corrected after withdrawal', effectiveFrom: '2027-01-01', applicableUntil: null,
      adjustmentTypes: ['terms'], serviceChanges: [], termsBefore: '', termsAfter: 'Updated terms for isolated test after withdrawal' } })).appendix;
  const resubmitPath = `/appendices/${actualAppendix.code}/resubmit-withdrawn`;
  assert.equal((await call(resubmitPath, staff, 'POST', { baseVersion: 1 }, randomUUID())).body.code, 'CONFLICT');
  const resubmitted = await success(resubmitPath, staff, 'POST', { baseVersion: actualAppendix.version }, 'resubmit-appendix');
  assert.equal(resubmitted.appendix.status, 'submitted'); assert.equal(resubmitted.appendix.approvalProgress.length, 2);
  assert.equal((await success(resubmitPath, staff, 'POST', { baseVersion: actualAppendix.version }, 'resubmit-appendix')).replayed, true);
  const snapshots = (await sql('SELECT record_snapshot FROM qtkd.approval_round WHERE contract_id=$1 ORDER BY round_no', [actualAppendix.id])).rows;
  assert.equal(snapshots[0].record_snapshot.content, 'Previously submitted terms');
  assert(snapshots[1].record_snapshot.content.includes('Updated terms for isolated test'));
  pass('a real appendix can be withdrawn, edited and resubmitted through the existing approval workflow without overwriting its old snapshot');

  async function reviewAppendix(status, effectiveFrom, endDate, withDetails = true) {
    const doc = await contract('Draft', true);
    if (withDetails) await insert('contract_appendix_detail', { contract_id: doc.id, created_by: staff.user_account_id, adjustment_types: ['terms'],
      effective_from: effectiveFrom, service_changes: [], terms_before: 'Old terms', terms_after: 'New terms', reason: 'Isolated review fixture' });
    await sql('UPDATE qtkd.contract SET end_date=$2 WHERE contract_id=$1', [doc.id, endDate]);
    await sql('UPDATE qtkd.contract SET status=$2 WHERE contract_id=$1', [doc.id, status]);
    return { ...doc, version: (await sql('SELECT version FROM qtkd.contract WHERE contract_id=$1', [doc.id])).rows[0].version };
  }
  async function threeStepRound(doc) {
    const roundId = randomUUID(), steps = [randomUUID(), randomUUID(), randomUUID()];
    await insert('approval_round', { approval_round_id: roundId, record_type: 'Contract', contract_id: doc.id, record_version: doc.version, round_no: 1,
      submitted_by: staff.user_account_id, result: 'Running', record_snapshot: { workflow: { version: 1, stages: ['SalesManager', 'LegalStaff', 'BoardMember'] } } });
    await insert('approval_step', { approval_step_id: steps[0], approval_round_id: roundId, step_name: 'Sales', step_order: 1,
      assignee_id: manager.user_account_id, assigned_at: new Date().toISOString(), step_status: 'Pending' });
    await insert('approval_step', { approval_step_id: steps[1], approval_round_id: roundId, step_name: 'Legal', step_order: 2, step_status: 'NotStarted' });
    await insert('approval_step', { approval_step_id: steps[2], approval_round_id: roundId, step_name: 'Board', step_order: 3, step_status: 'NotStarted' });
    const expected = (step, i) => ({ roundId, stepId: steps[i], viewedVersion: doc.version, step });
    return { roundId, steps, sales: expected('sales', 0), legal: expected('legal', 1), path: `/approvals/contracts/${doc.id}` };
  }
  const overlapping = await reviewAppendix('Signed', '2028-01-01', '2035-12-31');
  const earlier = await reviewAppendix('Signed', '2026-02-01', '2026-06-30');
  await reviewAppendix('Draft', '2027-03-01', '2035-12-31');
  const reviewed = await reviewAppendix('Submitted', '2027-01-01', '2035-12-31'), review = await threeStepRound(reviewed);
  const salesItem = (await success('/approvals/inbox?step=sales', manager)).find(d => d.id === reviewed.id);
  assert.equal(salesItem.documentType, 'appendix'); assert.equal(salesItem.appendix.parent.code, main.code);
  assert(salesItem.appendix.parent.services.length > 0); assert.deepEqual(salesItem.appendix.adjustmentTypes, ['terms']);
  assert.equal(salesItem.appendix.termsAfter, 'New terms'); assert.equal(salesItem.appendix.effectiveFrom, '2027-01-01');
  assert.deepEqual(salesItem.appendix.related.map(r => `${r.code}:${r.overlaps}`).sort(), [`${overlapping.code}:true`, `${earlier.code}:false`].sort());
  const detailRound = (await success(`/appendices/${reviewed.code}`, manager)).rounds.at(-1);
  assert.equal(detailRound.id, review.roundId); assert.equal(detailRound.steps[0].key, 'sales'); assert.equal(detailRound.steps[0].assigneeId, manager.user_account_id);
  assert.equal((await call(review.path + '/accept', other, 'POST', review.sales, randomUUID())).status, 403);
  assert.equal((await success(review.path + '/accept', manager, 'POST', review.sales)).document.status, 'under-review');
  assert.equal((await call(review.path + '/decisions', manager, 'POST', { ...review.sales, viewedVersion: reviewed.version + 1, decision: 'approve', comment: 'Phù hợp' }, randomUUID())).body.code, 'VERSION_MISMATCH');
  let reviewOutcome = await success(review.path + '/decisions', manager, 'POST', { ...review.sales, decision: 'approve', comment: 'Phù hợp nhu cầu kinh doanh' });
  assert.equal(reviewOutcome.document.status, 'under-review'); assert.equal(reviewOutcome.document.steps.find(s => s.key === 'legal').state, 'unassigned');
  pass('sales manager reviews an appendix beside its parent contract with the contract workflow');

  assert.equal((await call(`/appendices/${overlapping.code}`, legal)).status, 404);
  await success(review.path + '/assignment', legalManager, 'POST', { roundId: review.roundId, stepId: review.steps[1], viewedVersion: reviewed.version, assigneeId: legal.user_account_id });
  const legalItem = (await success('/approvals/inbox?step=legal', legal)).find(d => d.id === reviewed.id);
  assert.equal((await success(`/appendices/${overlapping.code}`, legal)).code, overlapping.code);
  assert.equal(legalItem.documentType, 'appendix'); assert.equal(legalItem.appendix.related.filter(r => r.overlaps).length, 1);
  await success(review.path + '/accept', legal, 'POST', review.legal);
  reviewOutcome = await success(review.path + '/decisions', legal, 'POST', { ...review.legal, decision: 'approve', comment: `Đã đối chiếu ${main.code}; chồng lấn với ${overlapping.code} không mâu thuẫn` });
  assert.equal(reviewOutcome.document.status, 'under-review'); assert.equal(reviewOutcome.document.steps.find(s => s.key === 'board').state, 'unassigned');
  pass('legal reviews an appendix against its parent and overlapping sibling appendices, then hands it to the board');
  const boardStep = { ...review.legal, stepId: review.steps[2], step: 'board' };
  await success(review.path + '/assignment', board, 'POST', { roundId: review.roundId, stepId: review.steps[2], viewedVersion: reviewed.version, assigneeId: board.user_account_id });
  const boardItem = (await success('/approvals/inbox?step=board', board)).find(d => d.id === reviewed.id);
  assert.equal(boardItem.documentType, 'appendix'); assert.equal(boardItem.appendix.parent.code, main.code);
  assert(boardItem.steps.find(s => s.key === 'legal').comment.includes(main.code));
  await success(review.path + '/accept', board, 'POST', boardStep);
  reviewOutcome = await success(review.path + '/decisions', board, 'POST', { ...boardStep, decision: 'approve', comment: 'Phê duyệt phụ lục' });
  assert.equal(reviewOutcome.document.status, 'approved'); assert.equal(reviewOutcome.document.roundResult, 'completed');
  const approvedAppendix = await success(`/appendices/${reviewed.code}`, staff);
  assert.equal(approvedAppendix.status, 'approved'); assert.equal(approvedAppendix.availableActions.sendSigning, true);
  pass('the board approves an appendix with the contract workflow and it becomes ready for signing');

  const legacy = await reviewAppendix('Submitted', '2027-01-01', '2035-12-31', false), legacyReview = await threeStepRound(legacy);
  assert.equal((await success(`${legacyReview.path}?step=sales`, manager)).appendix, null);
  await success(legacyReview.path + '/accept', manager, 'POST', legacyReview.sales);
  const blocked = await call(legacyReview.path + '/decisions', manager, 'POST', { ...legacyReview.sales, decision: 'approve', comment: 'Thiếu dữ liệu' }, randomUUID());
  assert.equal(blocked.status, 409); assert.equal(blocked.body.code, 'APPENDIX_PARENT_UNAVAILABLE');
  pass('an appendix without comparable adjustment data can be accepted but not decided');
  const submitParent = await contract();
  const submitDraft = (title, terms) => ({ title, reason: 'Submit flow', effectiveFrom: '2027-01-01', applicableUntil: null,
    adjustmentTypes: ['terms'], serviceChanges: [], termsBefore: '', termsAfter: terms });
  async function appendixWithFile(title, beforeFile = 'MISSING') {
    const created = (await success(`/contracts/${submitParent.code}/appendices`, staff, 'POST', { baseVersion: 1, draft: submitDraft(title, `${title} terms`) })).appendix;
    assert.equal((await call(`/appendices/${created.code}/submit-check`, staff)).body.code, beforeFile);
    const file = new FormData(); file.set('baseVersion', String(created.version));
    file.set('file', new Blob(['%PDF-1.4\nsubmit fixture'], { type: 'application/pdf' }), 'appendix.pdf');
    return (await success(`/appendices/${created.code}/attachments`, staff, 'POST', file)).appendix;
  }
  let flow = await appendixWithFile('Submit flow appendix');
  assert.equal(flow.availableActions.submit, true);
  assert.equal((await call(`/appendices/${flow.code}/submit-check`, manager)).status, 403);
  let check = await success(`/appendices/${flow.code}/submit-check`, staff);
  assert.equal(check.salesReviewer, manager.full_name); assert.equal(check.resubmit, false);
  let appendixSubmit = await success(`/appendices/${flow.code}/submit`, staff, 'POST', { baseVersion: flow.version }, 'submit-flow-1');
  assert.equal(appendixSubmit.appendix.status, 'submitted'); assert.equal(appendixSubmit.appendix.availableActions.submit, false);
  assert.equal((await success(`/appendices/${flow.code}/submit`, staff, 'POST', { baseVersion: flow.version }, 'submit-flow-1')).replayed, true);
  const second = await appendixWithFile('Second appendix of the same contract', 'APPENDIX_REVIEW_RUNNING');
  assert.equal((await call(`/appendices/${second.code}/submit`, staff, 'POST', { baseVersion: second.version }, randomUUID())).body.code, 'APPENDIX_REVIEW_RUNNING');
  let appendixRound = appendixSubmit.appendix.rounds.at(-1);
  const salesStep = { roundId: appendixRound.id, stepId: appendixRound.steps[0].id, viewedVersion: appendixSubmit.appendix.version, step: 'sales' };
  await success(`/approvals/contracts/${flow.id}/accept`, manager, 'POST', salesStep);
  await success(`/approvals/contracts/${flow.id}/decisions`, manager, 'POST', { ...salesStep, decision: 'revision', comment: 'Bổ sung căn cứ điều chỉnh' });
  flow = await success(`/appendices/${flow.code}`, staff);
  assert.equal(flow.status, 'revision-requested'); assert.equal(flow.availableActions.submit, true);
  flow = (await success(`/appendices/${flow.code}`, staff, 'PUT', { version: flow.version, draft: submitDraft('Submit flow appendix', 'Revised terms') })).appendix;
  check = await success(`/appendices/${flow.code}/submit-check`, staff); assert.equal(check.resubmit, true);
  appendixSubmit = await success(`/appendices/${flow.code}/submit`, staff, 'POST', { baseVersion: flow.version }, 'submit-flow-2');
  assert.equal(appendixSubmit.appendix.status, 'submitted'); assert.equal(appendixSubmit.appendix.rounds.length, 2);
  appendixRound = appendixSubmit.appendix.rounds.at(-1);
  assert.equal(appendixRound.steps[0].key, 'sales'); assert.equal(appendixRound.steps[0].assigneeId, manager.user_account_id); assert.equal(appendixRound.steps[0].state, 'pending-accept');
  pass('an appendix is submitted, returned for revision and resubmitted from the sales manager like a contract');
  const draftOn = async target => (await success(`/contracts/${target.code}/price-lists`, staff, 'POST', { effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31',
    lines: [{ serviceId: item.service_id, areaId: item.area_id, unit: 'container', unitPrice: 1500, taxRate: 8 }] }).then(c => success(`/price-lists/${c.priceList.code}`, staff))).priceList;
  const cancelTarget = await contract(), unsent = await draftOn(cancelTarget), cancelPath = `/price-lists/${unsent.code}/cancel`;
  assert.equal((await call(cancelPath, staff, 'POST', { baseVersion: unsent.version, reason: 'x' }, undefined, false)).status, 403);
  assert.equal((await success(`/price-lists/${unsent.code}`, staff)).confirmation.canCancel, true);
  const managerView = await success(`/price-lists/${unsent.code}`, manager);
  assert.equal(managerView.confirmation.canCancel, false); assert.equal(managerView.confirmation.isOwner, false);
  assert.equal((await call(cancelPath, other, 'POST', { baseVersion: unsent.version, reason: 'x' })).status, 404);
  assert.equal((await call(cancelPath, staff, 'POST', { baseVersion: unsent.version, reason: '  ' })).body.code, 'VALIDATION');
  assert.equal((await call(cancelPath, staff, 'POST', { baseVersion: unsent.version + 1, reason: 'x' })).body.code, 'PRICE_LIST_CHANGED');
  assert.equal((await sql('SELECT status FROM qtkd.price_list WHERE price_list_code=$1', [unsent.code])).rows[0].status, 'Draft');
  const cancelled = await success(cancelPath, staff, 'POST', { baseVersion: unsent.version, reason: '  Hai bên không thống nhất giá  ' });
  assert.equal(cancelled.customerNotified, false); assert.equal(cancelled.detail.priceList.status, 'Cancelled');
  assert.equal(cancelled.detail.confirmation.canCancel, false);
  assert.equal(cancelled.detail.priceList.cancellation.reason, 'Hai bên không thống nhất giá'); assert.equal(cancelled.detail.priceList.cancellation.by, staff.full_name);
  assert.equal(cancelled.detail.priceList.cancellation.noticeState, null);
  const stored = (await sql('SELECT price_list_id, cancelled_by, cancellation_reason, cancelled_at FROM qtkd.price_list WHERE price_list_code=$1', [unsent.code])).rows[0];
  assert.equal(stored.cancelled_by, staff.user_account_id); assert.equal(stored.cancellation_reason, 'Hai bên không thống nhất giá'); assert(stored.cancelled_at);
  assert.equal((await sql("SELECT count(*)::int AS n FROM qtkd.audit_log WHERE entity_id=$1 AND action='PRICE_CANCELLED'", [stored.price_list_id])).rows[0].n, 1);
  assert.equal((await sql("SELECT count(*)::int AS n FROM qtkd.mail_outbox WHERE price_list_id=$1 AND purpose='PriceListCancelled'", [stored.price_list_id])).rows[0].n, 0);
  const again = await call(cancelPath, staff, 'POST', { baseVersion: cancelled.detail.priceList.version, reason: 'x' });
  assert.equal(again.status, 409); assert.equal(again.body.code, 'PRICE_LIST_CLOSED');
  assert.equal((await call(`/price-lists/${unsent.code}`, staff, 'PUT', { baseVersion: cancelled.detail.priceList.version, effectiveFrom: '2027-01-01', effectiveTo: '2027-12-31',
    reason: 'x', lines: [{ serviceId: item.service_id, areaId: item.area_id, unit: 'container', unitPrice: 1, taxRate: 8 }] })).body.code, 'PRICE_LIST_CLOSED');
  await draftOn(cancelTarget);
  pass('an unsent draft price list is cancelled by its owner with a reason, stays read-only and frees its scope');
  const sent = await draftOn(await contract());
  await handover(sent.code);
  assert.equal((await success(`/price-lists/${sent.code}/cancel`, staff, 'POST', { baseVersion: sent.version, reason: 'Khách không đồng ý' })).customerNotified, true);
  const notice = (await sql("SELECT m.state, m.channel, m.party, m.body FROM qtkd.mail_outbox m JOIN qtkd.price_list p ON p.price_list_id=m.price_list_id WHERE p.price_list_code=$1 AND m.purpose='PriceListCancelled'", [sent.code])).rows;
  assert.equal(notice.length, 1); assert.equal(notice[0].state, 'Pending');
  assert.equal((await success(`/price-lists/${sent.code}`, staff)).priceList.cancellation.noticeState, 'Pending'); assert.equal(notice[0].party, 'customer'); assert.match(notice[0].body, /Khách không đồng ý/);
  pass('cancelling a price list the customer received queues one cancellation notice');
  const rejectable = await draftOn(await contract());
  await confirmPrice(rejectable.code);
  const rejectablePath = `/price-lists/${rejectable.code}/approval`, rejectableCancel = `/price-lists/${rejectable.code}/cancel`;
  let rejectableProgress = (await success(rejectablePath + '/submit', staff, 'POST', { baseVersion: rejectable.version })).progress;
  const pending = await call(rejectableCancel, staff, 'POST', { baseVersion: rejectable.version, reason: 'x' });
  assert.equal(pending.status, 409); assert.equal(pending.body.code, 'PRICE_LIST_PENDING_APPROVAL');
  assert.equal((await success(`/price-lists/${rejectable.code}`, staff)).confirmation.canCancel, false);
  const rejectableRound = rejectableProgress.rounds[0];
  rejectableProgress = (await success(rejectablePath + '/decisions', manager, 'POST', { roundId: rejectableRound.id, stepId: rejectableRound.steps[0].id,
    baseVersion: rejectable.version, action: 'reject', comment: 'Giá chưa phù hợp' })).progress;
  assert.equal(rejectableProgress.status, 'Rejected');
  const rejectedView = await success(`/price-lists/${rejectable.code}`, staff);
  assert.equal(rejectedView.confirmation.canCancel, true);
  const closed = await success(rejectableCancel, staff, 'POST', { baseVersion: rejectedView.priceList.version, reason: 'Không trình lại' });
  assert.equal(closed.detail.priceList.status, 'Cancelled'); assert.equal(closed.customerNotified, true);
  pass('a price list waiting for approval cannot be cancelled; once rejected its owner cancels it to close the file');
  if (process.env.QTKD_PLAYWRIGHT_MODULE) {
    const doc = await submittedDocument();
    const cancellationDoc = await submittedDocument();
    const { browserCheck } = await import('./sprint2-approvals-browser.mjs');
    await browserCheck({ repo, apiPort, uiPort, priceCode: conflictPrice.code, documentCode: doc.code, cancellationCode: cancellationDoc.code, appendixCode: actualAppendix.code, users: [staff, manager, board],
      tokens: [token(staff), token(manager), token(board)], screenshot: process.env.QTKD_SPRINT2_SCREENSHOT ?? join(root, 'sprint2.png') });
  }
  assert((await sql("SELECT count(*) FROM qtkd.audit_log WHERE entity_type='PriceListApproval'")).rows[0].count >= 10);
  console.log(`PASS ${checks} Sprint 2 API/PostgreSQL scenarios. Shared DB unchanged.`);
} catch (error) {
  console.error(logs.slice(-16000));
  if (error.code && /^\d{5}$/.test(error.code)) throw new Error(`${error.code}: ${error.message} (${error.constraint ?? ''})`);
  throw error;
} finally {
  if (api && api.exitCode === null) { api.kill(); await new Promise(r => { api.once('exit', r); setTimeout(r, 3000); }); }
  if (socket) await socket.stop(); await db.close(); await rm(root, { recursive: true, force: true });
}
