// QTKD.DbTool against disposable PostgreSQL (PGlite over a local socket). Never reads DB/.env or a real DIRECT_URL.
//  1. Empty DB: migrate applies every EF migration; seed twice changes nothing the second time; status is clean.
//  2. DB built the Prisma way (SQL files + _prisma_migrations): migrate refuses, adopt records the baseline
//     without DDL, then migrate applies only the EF-native migrations.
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

const sqlFiles = (await readdir(sqlDir)).filter((n) => n.endsWith('.sql')).sort();
const efMigrations = (await readdir(join(sqlDir, '..'))).filter(n => /^\d{14}_.+\.cs$/.test(n) && !n.endsWith('.Designer.cs')).sort().map(n => n.slice(0,-3));
const migrationCount = efMigrations.length;
const prismaFiles = sqlFiles.filter(n => efMigrations.some(m => m.includes('_Prisma') && n.startsWith(m.slice(0,12) + '_')));
const count = async (db, sql) => Number((await db.query(sql)).rows[0].n);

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
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd'"), 36); // 32 consolidated application tables + 3 appendix/signing tables + EF history
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename IN ('customer_profile_data','customer_operation','customer_status_outbox','customer_status_delegation')"), 0);
    assert.equal(await count(db, "SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename IN ('contract_appendix_detail','signing_evidence','signing_mail') AND rowsecurity"), 3, 'appendix and signing tables exist with RLS enabled');
    for (const role of ['anon', 'authenticated'])
      for (const table of ['customer', 'notification', 'idempotency_request', 'contract_appendix_detail', 'signing_evidence', 'signing_mail']) {
        const result = await db.query('SELECT has_table_privilege($1, $2, $3) AS allowed', [role, 'qtkd.' + table, 'SELECT,INSERT,UPDATE,DELETE']);
        assert.equal(result.rows[0].allowed, false, role + ' must not have direct access to ' + table);
      }
    assert.equal(await count(db, "SELECT count(*) n FROM qtkd.role_permission"), 42, 'grants bootstrapped by migration');
    assert.equal(await count(db, `SELECT count(*) n FROM pg_tables WHERE schemaname='qtkd' AND tablename='__EFMigrationsHistory' AND rowsecurity`), 1);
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
    const legal = (await db.query("SELECT u.username FROM qtkd.department d JOIN qtkd.user_account u ON u.user_id=d.manager_id WHERE d.code='PC'")).rows[0];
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
    let r = await run(port, 'seed');
    assert.equal(r.code, 0, r.out);
    const customers = (await db.query('SELECT to_jsonb(c) data FROM qtkd.customer c ORDER BY customer_id')).rows;
    const decisions = (await db.query('SELECT to_jsonb(d) data FROM qtkd.customer_status_decision d ORDER BY decision_id')).rows;
    const audits = (await db.query('SELECT to_jsonb(a) data FROM qtkd.audit_log a ORDER BY log_id')).rows;
    r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    assert(r.out.includes('Applied: ' + efMigrations.filter(n => n > '20261104154412_EfHistoryRls').join(', ')), r.out);
    assert.deepEqual((await db.query("SELECT to_jsonb(c)-'customer_updated_at'-'flow_revision'-'created_at'-'created_by'-'profile_updated_at'-'service_groups' data FROM qtkd.customer c ORDER BY customer_id")).rows, customers);
    assert.deepEqual((await db.query("SELECT to_jsonb(d)-'review_metadata' data FROM qtkd.customer_status_decision d ORDER BY decision_id")).rows, decisions);
    assert.deepEqual((await db.query('SELECT to_jsonb(a) data FROM qtkd.audit_log a ORDER BY log_id')).rows, audits);
    assert.equal(await count(db, "SELECT count(*) n FROM qtkd.customer WHERE created_at IS NOT NULL OR created_by IS NOT NULL OR cardinality(service_groups)>0"), 0, 'Legacy creation metadata must stay unknown');
    assert.equal(await count(db, 'SELECT count(*) n FROM qtkd.customer WHERE flow_revision<>0 OR customer_updated_at IS NOT NULL'), 0);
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
    let r = await run(port, 'seed'); assert.equal(r.code, 0, r.out);
    const user = (await db.query("SELECT user_id,department_id FROM qtkd.user_account WHERE role='SalesStaff' AND status='Active' ORDER BY user_id LIMIT 1")).rows[0];
    const manager = (await db.query("SELECT user_id FROM qtkd.user_account WHERE role='SalesManager' AND department_id=$1 LIMIT 1", [user.department_id])).rows[0];
    const customer = (await db.query('SELECT customer_id,customer_code FROM qtkd.customer ORDER BY customer_id LIMIT 1')).rows[0];
    const oldCustomer = (await db.query('SELECT to_jsonb(c) data FROM qtkd.customer c WHERE customer_id=$1', [customer.customer_id])).rows[0].data;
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
    for (const key of ['service_groups','created_at','created_by','profile_updated_at']) delete upgraded[key];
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

  await withServer(async (db) => {
    for (const name of prismaFiles) await db.exec(await readFile(join(sqlDir, name), 'utf8'));
    await db.exec(`CREATE TABLE qtkd._prisma_migrations (id varchar(36) PRIMARY KEY, checksum varchar(64) NOT NULL,
      finished_at timestamptz, migration_name varchar(255) NOT NULL, logs text, rolled_back_at timestamptz,
      started_at timestamptz NOT NULL DEFAULT now(), applied_steps_count int NOT NULL DEFAULT 0)`);
    for (const [i, name] of prismaFiles.entries())
      await db.query("INSERT INTO qtkd._prisma_migrations(id, checksum, finished_at, migration_name) VALUES ($1, 'x', now(), $2)",
        [String(i), name.replace(/\.sql$/, '')]);
  }, async (port, db) => {
    let r = await run(port, 'check');
    assert.equal(r.code, 2, r.out);
    assert.match(r.out, /adopt/);
    r = await run(port, 'migrate');
    assert.equal(r.code, 1, 'migrate must refuse a Prisma DB that was not adopted');
    assert.match(r.out, /adopt/);
    r = await run(port, 'adopt');
    assert.equal(r.code, 0, r.out);
    assert.match(r.out, new RegExp(`Adopted: ${prismaFiles.length} baseline`));
    r = await run(port, 'adopt');
    assert.equal(r.code, 0, r.out);
    assert.match(r.out, /adopt từ trước/);
    r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    assert(r.out.includes('Applied: ' + efMigrations.filter(n => !n.includes('_Prisma')).join(', ')), r.out);
    r = await run(port, 'status');
    assert.match(r.out, new RegExp(`${migrationCount} applied, 0 pending`));
    assert.equal(await count(db, 'SELECT count(*) n FROM qtkd._prisma_migrations'), prismaFiles.length, 'Prisma history is kept');
    console.log('PASS Prisma DB: migrate refused before adopt, adopt idempotent, then only EF-native migrations ran');
  });
} catch (error) {
  console.error(error);
  process.exitCode = 1;
} finally {
  await rm(temp, { recursive: true, force: true });
}
