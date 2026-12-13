// QTKD.DbTool against disposable PostgreSQL (PGlite over a local socket). Never reads DB/.env or a real DIRECT_URL.
//  1. Empty DB: migrate applies every EF migration; seed twice changes nothing the second time; status is clean.
// Build first: dotnet build backend/src/QTKD.DbTool
import assert from 'node:assert/strict';
import { spawn, spawnSync } from 'node:child_process';
import { mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';

const repo = fileURLToPath(new URL('../..', import.meta.url));
const sqlDir = join(repo, 'backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql');
const tool = process.env.QTKD_DBTOOL_DLL ?? join(repo, 'backend/src/QTKD.DbTool/bin/Debug/net10.0/QTKD.DbTool.dll');
const temp = await mkdtemp(join(tmpdir(), 'qtkd-dbtool-'));
const emptyEnv = join(temp, 'empty.env');
await writeFile(emptyEnv, '');

const freePort = () => new Promise((resolve, reject) => {
  const socket = createServer();
  socket.on('error', reject);
  socket.listen(0, '127.0.0.1', () => { const { port } = socket.address(); socket.close(() => resolve(port)); });
});

// Async spawn: the PGlite socket server runs in this process and must keep serving while the tool runs.
const run = (port, ...args) => new Promise((resolve) => {
  const child = spawn('dotnet', [tool, ...args, '--disposable-local', '--env', emptyEnv], {
    windowsHide: true,
    env: { ...process.env, DIRECT_URL: `postgresql://postgres@127.0.0.1:${port}/postgres?schema=qtkd&sslmode=disable`,
      SEED_PASSWORD: `Aa1!${randomBytes(12).toString('hex')}` },
  });
  let out = '';
  child.stdout.on('data', (d) => (out += d));
  child.stderr.on('data', (d) => (out += d));
  child.on('close', (code) => resolve({ code, out }));
});

async function withServer(prepare, body) {
  const db = await PGlite.create();
  await prepare(db);
  const port = await freePort();
  // EF opens a new connection right after closing one; with the default limit of 1 the old handler may not be gone yet.
  const server = new PGLiteSocketServer({ db, port, host: '127.0.0.1', maxConnections: 4 });
  await server.start();
  try { await body(port, db); } finally { await server.stop(); await db.close(); }
}

const sqlFiles = (await readdir(sqlDir)).filter(n => n.endsWith('.sql'));
const efMigrations = (await readdir(join(sqlDir, '..'))).filter(n => /^\d{14}_.+\.cs$/.test(n) && !n.endsWith('.Designer.cs')).sort().map(n => n.slice(0,-3));
const migrationCount = efMigrations.length;
const count = async (db, sql) => Number((await db.query(sql)).rows[0].n);

// The upgrade scenarios start from schemas older than RenameKeysToConvention. The demo fixture uses current column
// names, so legacy rows are inserted here with the names that migration renamed (read from its SQL), in the
// DbTool seed order, the same way the seeder does (jsonb_populate_record, ON CONFLICT DO NOTHING).
const renameSql = await readFile(join(sqlDir, sqlFiles.find(n => n.endsWith('_RenameKeysToConvention.sql'))), 'utf8');
const renamed = {};
for (const [, table, from, to] of renameSql.matchAll(/ALTER TABLE qtkd\.(\w+) RENAME COLUMN (\w+) TO (\w+);/g))
  (renamed[table] ??= {})[to] = from;
const current = (table, row) => Object.fromEntries(Object.entries(row).map(([k, v]) =>
  [Object.entries(renamed[table] ?? {}).find(([, from]) => from === k)?.[0] ?? k, v]));
const seedOrder = ['role_definition', 'permission', 'department', 'user_account', 'service', 'area', 'customer',
  'customer_status_decision', 'contract', 'area_service', 'area_assignment', 'contract_item', 'price_list',
  'price_list_line', 'volume_period', 'volume_line', 'payment_statement', 'payment_statement_line', 'reconciliation',
  'change_request', 'approval_round', 'approval_step', 'attachment', 'signing_session', 'notification',
  'login_session', 'password_otp', 'audit_log'];
const fixture = JSON.parse((await readFile(join(repo, 'backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json'), 'utf8')).replace(/^\uFEFF/, ''));
async function seedLegacy(db) {
  const legacy = (table, row) => Object.fromEntries(Object.entries(row).map(([k, v]) => [renamed[table]?.[k] ?? k,
    v === fixture.passwordHashPlaceholder ? '$2b$12$' + 'a'.repeat(53) : v]));
  for (const table of seedOrder)
    for (const source of fixture.tables[table] ?? []) {
      // These source schemas predate the separate AccountingManager enum value.
      if (table === 'role_definition' && source.role === 'AccountingManager') continue;
      const row = legacy(table, source);
      if (table === 'user_account' && row.role === 'AccountingManager') row.role = 'Accountant';
      if (table === 'department') delete row.manager_id;
      // Columns added after the legacy baseline (for example price list owner/applied period) do not exist there yet.
      const known = new Set((await db.query("SELECT column_name FROM information_schema.columns WHERE table_schema='qtkd' AND table_name=$1", [table])).rows.map(c => c.column_name));
      for (const column of Object.keys(row)) if (!known.has(column)) delete row[column];
      const columns = Object.keys(row).map(c => `"${c}"`).join(', ');
      await db.query(`INSERT INTO qtkd."${table}" (${columns}) SELECT ${columns} FROM jsonb_populate_record(NULL::qtkd."${table}", $1::jsonb) ON CONFLICT DO NOTHING`, [JSON.stringify(row)]);
      if (table === 'user_account' && source === fixture.tables.user_account.at(-1))
        for (const d of fixture.tables.department)
          await db.query('UPDATE qtkd.department SET manager_id=$1 WHERE department_id=$2 AND manager_id IS NULL', [d.manager_id ?? null, d.department_id]);
    }
}

// PGlite exits the process with code 100 on an unhandled rejection, hiding the assertion; print it first.
process.on("unhandledRejection", (error) => { console.error(error); process.exit(1); });
try {
  await withServer(async (db) => {
    await db.exec('CREATE ROLE anon; CREATE ROLE authenticated;');
  }, async (port, db) => {
    let r = await run(port, 'check');
    assert.equal(r.code, 2, r.out);
    assert.match(r.out, /pending/);
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd'"), 0, 'check must not create schema or migration history');
    r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    r = await run(port, 'status');
    assert.equal(r.code, 0, r.out);
    assert.match(r.out, new RegExp(`${migrationCount} applied, 0 pending`));
    r = await run(port, 'check');
    assert.equal(r.code, 0, r.out);
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd'"), 52);
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename IN ('customer_profile_data','customer_operation','customer_status_outbox','customer_status_delegation')"), 0);
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename IN ('contract_appendix_detail','signing_evidence','mail_outbox') AND rowsecurity"), 3, 'appendix and signing tables exist with RLS enabled');
    for (const role of ['anon', 'authenticated'])
      for (const table of ['customer', 'notification', 'idempotency_request', 'contract_appendix_detail', 'signing_evidence', 'mail_outbox',
        'area_import', 'area_output_source', 'volume_line_version', 'volume_period_version',
        'output_reconciliation_hold', 'output_unlock', 'output_unlock_evidence', 'output_unlock_line']) {
        const result = await db.query('SELECT has_table_privilege($1, $2, $3) AS allowed', [role, 'qtkd.' + table, 'SELECT,INSERT,UPDATE,DELETE']);
        assert.equal(result.rows[0].allowed, false, role + ' must not have direct access to ' + table);
      }
    const grants = (await db.query('SELECT role, permission_code FROM qtkd.role_permission')).rows;
    assert.equal(grants.filter(g => g.role !== 'AccountingManager').length, 87, 'preexisting grants bootstrapped by migration');
    const INHERITED_MAIN_SQL_SEED_DRIFT = {
      BoardChair: ['outputs.unlock.decide', 'outputs.view', 'payments.approve-revision', 'payments.cancel-approve', 'payments.view', 'prices.view'],
      BoardMember: ['outputs.unlock.decide', 'outputs.view', 'payments.approve-revision', 'payments.cancel-approve', 'payments.view', 'prices.view'],
      OperationsManager: ['payments.confirm-volume', 'payments.view'],
      OperationsStaff: ['payments.confirm-volume', 'payments.view'],
      SalesManager: ['customers.history', 'payments.view'],
      SalesStaff: ['payments.view', 'prices.create'],
      SystemAdmin: ['customers.history'],
    };
    const allRoles = [...new Set([...grants.map(g => g.role), ...fixture.tables.role_permission.map(g => g.role)])].sort();
    assert.equal(allRoles.length, 11, 'all 11 roles must be checked');
    for (const role of allRoles) {
      const codes = rows => rows.filter(g => g.role === role).map(g => g.permission_code).sort();
      const sqlCodes = codes(grants);
      const seedCodes = codes(fixture.tables.role_permission);
      if (role === 'Accountant' || role === 'AccountingManager') {
        assert.deepEqual(sqlCodes, seedCodes, role);
      } else {
        const missingInSql = seedCodes.filter(c => !sqlCodes.includes(c));
        const extraInSql = sqlCodes.filter(c => !seedCodes.includes(c));
        assert.deepEqual(missingInSql, [], `${role} missingInSql`);
        assert.deepEqual(extraInSql, INHERITED_MAIN_SQL_SEED_DRIFT[role] ?? [], `${role} extraInSql`);
      }
    }
    assert.equal(await count(db, `SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename='ef_migrations_history' AND rowsecurity`), 1);
    r = await run(port, 'seed');
    assert.equal(r.code, 0, r.out);
    const users = await count(db, 'SELECT count(*) n FROM qtkd.user_account');
    const steps = await count(db, 'SELECT count(*) n FROM qtkd.approval_step');
    const hash = (await db.query("SELECT password_hash h FROM qtkd.user_account WHERE username='demo.admin'")).rows[0].h;
    assert.match(hash, /^\$2[aby]\$12\$/);
    r = await run(port, 'seed');
    assert.equal(r.code, 0, r.out);
    assert.equal(await count(db, 'SELECT count(*) n FROM qtkd.user_account'), users);
    assert.equal(await count(db, 'SELECT count(*) n FROM qtkd.approval_step'), steps);
    assert.equal((await db.query("SELECT password_hash h FROM qtkd.user_account WHERE username='demo.admin'")).rows[0].h, hash,
      'a second seed must not reset passwords');
    const legal = (await db.query("SELECT u.username FROM qtkd.department d JOIN qtkd.user_account u ON u.user_account_id=d.manager_id WHERE d.code='PC'")).rows[0];
    assert.equal(legal.username, 'demo.legal.manager');
    console.log(`PASS empty DB: migrate ${migrationCount} migrations, seed twice (${users} users, ${steps} steps), status clean`);
  });


  // Upgrade the exact main EF schema, with legacy fixture rows already present.
  const baselineFile = join(temp, 'main-baseline.sql');
  const baseline = spawnSync('dotnet', ['ef', 'migrations', 'script', '0', '20261104154412_EfHistoryRls',
    '-p', 'src/QTKD.Infrastructure', '-s', 'src/QTKD.Infrastructure', '-c', 'QtkdDbContext',
    '--no-build', '--output', baselineFile], {
    cwd: join(repo, 'backend'), encoding: 'utf8', windowsHide: true, shell: process.platform === 'win32',
  });
  assert.equal(baseline.status, 0, baseline.stderr || baseline.stdout);
  await withServer(async (db) => {
    const script = (await readFile(baselineFile, 'utf8')).replace(/^\uFEFF/, '');
    // PGlite sends one exec as one message. Commit each EF transaction boundary separately,
    // so transaction-suppressed enum additions commit before later migrations use them.
    for (const part of script.split(/(^START TRANSACTION;[ \t]*\r?$|^COMMIT;[ \t]*\r?$)/m))
      if (part.trim()) await db.exec(part);
  }, async (port, db) => {
    await seedLegacy(db);
    // A different employee is in charge on this installation.
    await db.query("UPDATE qtkd.department SET manager_id=$1 WHERE code='KTOAN'", [fixture.ids.accountant]);
    const before = (await db.query("SELECT password_hash FROM qtkd.user_account WHERE user_id=$1", [fixture.ids.accountant])).rows[0];
    const rows = async (table, sql) => (await db.query(sql)).rows.map(r => ({ data: current(table, r.data) }));
    const customers = await rows('customer', 'SELECT to_jsonb(c) data FROM qtkd.customer c ORDER BY customer_id');
    // The latest decision per customer moves onto customer (customer_status_decision is merged into customer).
    const latestDecisions = (await db.query(`SELECT DISTINCT ON (customer_id) customer_id, decision_id, decision_type::text t, reason, basis,
      follow_up_plan, confirmed_by, decided_at::text decided_at FROM qtkd.customer_status_decision ORDER BY customer_id, decided_at DESC, decision_id DESC`)).rows;
    const audits = await rows('audit_log', 'SELECT to_jsonb(a) data FROM qtkd.audit_log a ORDER BY log_id');
    let r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    const manager = (await db.query("SELECT user_account_id, password_hash FROM qtkd.user_account WHERE role='AccountingManager'")).rows;
    assert.deepEqual(manager, [{ user_account_id: fixture.ids.accountant, password_hash: before.password_hash }]);
    assert.equal(await count(db, "SELECT count(*) n FROM qtkd.payment_statement WHERE created_by_role='Accountant'"),
      fixture.tables.payment_statement.length);
    assert(r.out.includes('Applied: ' + efMigrations.filter(n => n > '20261104154412_EfHistoryRls').join(', ')), r.out);
    assert.deepEqual((await db.query(`SELECT to_jsonb(c)-'updated_at'-'flow_revision'-'created_at'-'created_by'-'profile_updated_at'-'service_groups'
      -'status_decision_id'-'status_decision_type'-'status_reason'-'status_basis'-'status_follow_up_plan'-'status_confirmed_by'-'status_decided_at'-'status_review_metadata' data
      FROM qtkd.customer c ORDER BY customer_id`)).rows, customers, 'Moving the latest decision must not change customer version or profile');
    assert.deepEqual((await db.query(`SELECT customer_id, status_decision_id decision_id, status_decision_type::text t, status_reason reason, status_basis basis,
      status_follow_up_plan follow_up_plan, status_confirmed_by confirmed_by, status_decided_at::text decided_at FROM qtkd.customer
      WHERE status_decision_id IS NOT NULL ORDER BY customer_id`)).rows, latestDecisions, 'Latest decision moved onto customer');
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename='customer_status_decision'"), 0);
    assert.deepEqual((await db.query('SELECT to_jsonb(a) data FROM qtkd.audit_log a ORDER BY audit_log_id')).rows, audits);
    assert.equal(await count(db, "SELECT count(*) n FROM qtkd.customer WHERE created_at IS NOT NULL OR created_by IS NOT NULL OR cardinality(service_groups)>0"), 0, 'Legacy creation metadata must stay unknown');
    assert.equal(await count(db, 'SELECT count(*) n FROM qtkd.customer WHERE flow_revision<>0 OR updated_at IS NOT NULL'), 0);
    r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    assert.match(r.out, /Không có migration chờ/);
    console.log('PASS main EF upgrade: customer/decision/audit rows preserved, no invented metadata or operations, rerun unchanged');
  });

  // Upgrade the deployed customer schema, including real old receipts, routing and grants.
  const customerBaselineFile = join(temp, 'customer-before-consolidation.sql');
  const previous = efMigrations[efMigrations.findIndex(n => n.endsWith('_CustomerStorageConsolidation')) - 1];
  const customerBaseline = spawnSync('dotnet', ['ef', 'migrations', 'script', '0', previous,
    '-p', 'src/QTKD.Infrastructure', '-s', 'src/QTKD.Infrastructure', '-c', 'QtkdDbContext',
    '--no-build', '--output', customerBaselineFile], {
    cwd: join(repo, 'backend'), encoding: 'utf8', windowsHide: true, shell: process.platform === 'win32',
  });
  assert.equal(customerBaseline.status, 0, customerBaseline.stderr || customerBaseline.stdout);
  await withServer(async (db) => {
    const script = (await readFile(customerBaselineFile, 'utf8')).replace(/^\uFEFF/, '');
    for (const part of script.split(/(^START TRANSACTION;[ \t]*\r?$|^COMMIT;[ \t]*\r?$)/m))
      if (part.trim()) await db.exec(part);
  }, async (port, db) => {
    await seedLegacy(db); let r;
    const user = (await db.query("SELECT user_id,department_id FROM qtkd.user_account WHERE role='SalesStaff' AND status='Active' ORDER BY user_id LIMIT 1")).rows[0];
    const manager = (await db.query("SELECT user_id FROM qtkd.user_account WHERE role='SalesManager' AND department_id=$1 LIMIT 1", [user.department_id])).rows[0];
    const customer = (await db.query('SELECT customer_id,customer_code FROM qtkd.customer ORDER BY customer_id LIMIT 1')).rows[0];
    const oldCustomer = current('customer', (await db.query('SELECT to_jsonb(c) data FROM qtkd.customer c WHERE customer_id=$1', [customer.customer_id])).rows[0].data);
    const originalResult = { customer: { code: customer.customer_code, version: oldCustomer.version }, replayed: false };
    await db.query(`INSERT INTO qtkd.customer_profile_data(customer_id,service_groups,created_at,created_by,updated_at)
      VALUES($1,ARRAY['LUU_KHO','BOC_XEP'],'2026-01-02T03:04:05Z',$2,'2026-02-03T04:05:06Z')`, [customer.customer_id,user.user_id]);
    await db.query(`INSERT INTO qtkd.customer_operation(actor_id,operation,request_key,request_hash,customer_id,response,created_at)
      VALUES($1,'create','legacy-key',$2,$3,$4::jsonb,'2026-01-02T03:04:05Z')`,
      [user.user_id,'a'.repeat(64),customer.customer_id,JSON.stringify(originalResult)]);
    await db.query(`INSERT INTO qtkd.idempotency_request(actor_id,operation,key,fingerprint,response)
      VALUES($1,'create','legacy-key','contract-hash','{"contract":"preserved"}'::jsonb)`, [user.user_id]);
    await db.query(`INSERT INTO qtkd.customer_status_delegation(grantee_id,granted_by,department_id,action,reason)
      VALUES($1,$2,$3,'Suspend','Legacy personal grant')`,[user.user_id,manager.user_id,user.department_id]);
    const decisions = [];
    for (const [status,departments] of [['Pending',['KD','Kinh doanh']],['Failed',['Kế toán']],['Sent',['KD']],['Pending',[]]]) {
      const decision = (await db.query(`INSERT INTO qtkd.customer_status_decision(customer_id,decision_type,reason,confirmed_by)
        VALUES($1,'Suspend','Legacy notification fixture',$2) RETURNING decision_id`,[customer.customer_id,manager.user_id])).rows[0].decision_id;
      decisions.push(decision);
      await db.query('INSERT INTO qtkd.customer_status_outbox(decision_id,status,payload) VALUES($1,$2,$3::jsonb)',
        [decision,status,JSON.stringify({departments,customerCode:customer.customer_code})]);
    }
    const sentId = (await db.query(`INSERT INTO qtkd.notification(recipient_id,record_type,record_id,content,send_status,is_read)
      VALUES($1,'Customer',$2,'Already delivered fixture','Sent',true) RETURNING notification_id`,[user.user_id,customer.customer_id])).rows[0].notification_id;
    // A namespace collision must roll back all DDL/copies, not destroy old replay results.
    await db.query(`INSERT INTO qtkd.idempotency_request(actor_id,operation,key,fingerprint,response)
      VALUES($1,'customer:create','legacy-key','wrong','{}'::jsonb)`,[user.user_id]);
    r = await run(port,'migrate'); assert.notEqual(r.code,0,'Conflicting receipts must stop upgrade');
    assert.equal(await count(db,"SELECT count(*) n FROM information_schema.columns WHERE table_schema='qtkd' AND table_name='notification' AND column_name='source_event_key'"),0);
    assert.equal(await count(db,"SELECT count(*) n FROM qtkd.customer_operation"),1);
    assert.equal((await db.query("SELECT tgenabled FROM pg_trigger WHERE tgname='customer_guard'")).rows[0].tgenabled,'O');
    await db.query("DELETE FROM qtkd.idempotency_request WHERE actor_id=$1 AND operation='customer:create'",[user.user_id]);
    // Unresolvable legacy routing is also preserved for review, never silently skipped.
    await db.query(`UPDATE qtkd.customer_status_outbox SET payload='{"departments":["UNKNOWN"]}'::jsonb WHERE decision_id=$1`,[decisions[0]]);
    r=await run(port,'migrate'); assert.notEqual(r.code,0,'Unknown routing must stop upgrade');
    assert.equal(await count(db,"SELECT count(*) n FROM qtkd.idempotency_request WHERE operation LIKE 'customer:%'"),0);
    await db.query(`UPDATE qtkd.customer_status_outbox SET payload='{"departments":["KD","Kinh doanh"]}'::jsonb WHERE decision_id=$1`,[decisions[0]]);
    r=await run(port,'migrate'); assert.equal(r.code,0,r.out);
    const upgraded = (await db.query('SELECT to_jsonb(c) data FROM qtkd.customer c WHERE customer_id=$1',[customer.customer_id])).rows[0].data;
    assert.deepEqual(upgraded.service_groups,['LUU_KHO','BOC_XEP']); assert.equal(upgraded.created_by,user.user_id);
    assert.equal(Date.parse(upgraded.created_at),Date.parse('2026-01-02T03:04:05Z'));
    assert.equal(Date.parse(upgraded.profile_updated_at),Date.parse('2026-02-03T04:05:06Z'));
    for (const key of ['service_groups','created_at','created_by','profile_updated_at','status_decision_id','status_decision_type','status_reason',
      'status_basis','status_follow_up_plan','status_confirmed_by','status_decided_at','status_review_metadata']) delete upgraded[key];
    assert.deepEqual(upgraded,oldCustomer,'Storage migration must not change customer version, status or original fields');
    const receipt=(await db.query("SELECT * FROM qtkd.idempotency_request WHERE actor_id=$1 AND operation='customer:create'",[user.user_id])).rows[0];
    assert.equal(receipt.fingerprint,'a'.repeat(64)); assert.equal(receipt.response.customerId,customer.customer_id);
    assert.deepEqual(receipt.response.result,originalResult);
    assert.deepEqual((await db.query("SELECT response FROM qtkd.idempotency_request WHERE actor_id=$1 AND operation='create'",[user.user_id])).rows[0].response,{contract:'preserved'});
    assert.equal(await count(db,"SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename IN ('customer_profile_data','customer_operation','customer_status_outbox','customer_status_delegation')"),0);
    assert.equal(await count(db,"SELECT count(*) n FROM qtkd.audit_log WHERE action='CUSTOMER_DELEGATION_RETIRED'"),1);
    assert.equal(await count(db,"SELECT count(*) n FROM qtkd.audit_log WHERE action='CUSTOMER_NOTIFICATION_QUEUE_MIGRATED'"),4);
    const oldTransfer=(await db.query("SELECT value_after FROM qtkd.audit_log WHERE action='CUSTOMER_NOTIFICATION_QUEUE_MIGRATED' AND entity_id=$1",[decisions[2]])).rows[0].value_after;
    assert.equal(oldTransfer.sourceEventKey,null); assert.equal(oldTransfer.migrationDisposition,'PreviouslyTransferred');
    for (const decision of decisions.slice(0,2)) {
      const messages=(await db.query('SELECT * FROM qtkd.notification WHERE source_event_key=$1',['customer:decision:'+decision])).rows;
      assert(messages.length>0); assert(messages.every(n=>n.send_status==='Pending'));
      assert.equal(new Set(messages.map(n=>n.recipient_id)).size,messages.length);
      const existing=messages[0];
      await assert.rejects(db.query(`INSERT INTO qtkd.notification(recipient_id,record_type,record_id,content,source_event_key)
        VALUES($1,'Customer',$2,'Must not duplicate',$3)`,[existing.recipient_id,existing.record_id,existing.source_event_key]));
    }
    for (const decision of decisions.slice(2))
      assert.equal((await db.query('SELECT count(*) n FROM qtkd.notification WHERE source_event_key=$1',['customer:decision:'+decision])).rows[0].n,0,'Already transferred/empty legacy requests must not replay');
    assert.deepEqual((await db.query('SELECT send_status,is_read,source_event_key FROM qtkd.notification WHERE notification_id=$1',[sentId])).rows[0],{send_status:'Sent',is_read:true,source_event_key:null});
    const messages=await count(db,'SELECT count(*) n FROM qtkd.notification');
    r=await run(port,'migrate'); assert.equal(r.code,0,r.out);
    assert.equal(await count(db,'SELECT count(*) n FROM qtkd.notification'),messages);
    console.log('PASS customer consolidation: collision/routing rollback, profile/versions/replay/history preserved, Pending/Failed moved once, Sent not replayed, old grants retired');
  });

} catch (error) {
  console.error(error);
  process.exitCode = 1;
} finally {
  await rm(temp, { recursive: true, force: true });
}
