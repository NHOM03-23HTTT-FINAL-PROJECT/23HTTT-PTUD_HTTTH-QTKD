// Disposable PostgreSQL (PGlite) verification for SYS-PAY-04, SYS-PAY-05 & SYS-PAY-09 DB constraints, triggers & historical upgrade:
// 1. guard_approval_history: NotStarted (unassigned) -> Pending (assigned) -> Completed (Approve) across 2 steps
// 2. payment_statement_guard, payment_statement_line_guard & payment_issued_attachment_guard:
//    - lock figures while Submitted
//    - enforce APR-04 on Rejected
//    - require issued_by, issued_at, issued_file_id & issued_file_sha256 on new transitions to Issued
//    - enforce full immutability on payment_statement, payment_statement_line and issued attachment once Issued (PAY-05)
// 3. Upgrade from 20261209000100_PaymentStatementCreate (PAY-01):
//    - historical Issued row WITHOUT PAYMENT_ISSUED audit keeps issued_by IS NULL (never invents issued_by = created_by!)
//    - historical Issued row WITH PAYMENT_ISSUED audit backfills issued_by = audit.actor_id.
import assert from 'node:assert/strict';
import { spawn, spawnSync } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { PGlite } from '@electric-sql/pglite';
import { PGLiteSocketServer } from '@electric-sql/pglite-socket';

const repo = fileURLToPath(new URL('../..', import.meta.url));
const tool = process.env.QTKD_DBTOOL_DLL ?? join(repo, 'backend/src/QTKD.DbTool/bin/Debug/net10.0/QTKD.DbTool.dll');
const temp = await mkdtemp(join(tmpdir(), 'qtkd-pay-wf-'));
const emptyEnv = join(temp, 'empty.env');
await writeFile(emptyEnv, '');

const freePort = () => new Promise((resolve, reject) => {
  const socket = createServer();
  socket.on('error', reject);
  socket.listen(0, '127.0.0.1', () => {
    const { port } = socket.address();
    socket.close(() => resolve(port));
  });
});

const run = (port, ...args) => new Promise((resolve) => {
  const child = spawn('dotnet', [tool, ...args, '--disposable-local', '--env', emptyEnv], {
    windowsHide: true,
    env: {
      ...process.env,
      DIRECT_URL: `postgresql://postgres@127.0.0.1:${port}/postgres?schema=qtkd&sslmode=disable`,
      SEED_PASSWORD: `Aa1!${randomBytes(12).toString('hex')}`,
    },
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
  const server = new PGLiteSocketServer({ db, port, host: '127.0.0.1', maxConnections: 4 });
  await server.start();
  try {
    await body(port, db);
  } finally {
    await server.stop();
    await db.close();
  }
}

process.on('unhandledRejection', (error) => {
  console.error(error);
  process.exit(1);
});

try {
  // Scenario A: Clean migrate + seed + full 2-step approval, file-pinned issuance & immutability triggers
  await withServer(async (db) => {
    await db.exec('CREATE ROLE anon; CREATE ROLE authenticated;');
  }, async (port, db) => {
    let r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    r = await run(port, 'seed');
    assert.equal(r.code, 0, r.out);

    // Seeded historical BTT-2026-001 has no PAYMENT_ISSUED audit event -> issued_by MUST remain NULL
    const seeded = (await db.query(`
      SELECT payment_statement_code, status::text, issued_by, contract_id, volume_period_id, price_list_id,
             customer_name_snapshot, tax_code_snapshot, address_snapshot, representative_snapshot, created_by
      FROM qtkd.payment_statement
      WHERE payment_statement_code = 'BTT-2026-001'
    `)).rows[0];
    assert.ok(seeded, 'demo seed must include BTT-2026-001');
    assert.equal(seeded.status, 'Issued');
    assert.equal(seeded.issued_by, null, 'Historical demo seed without PAYMENT_ISSUED audit must keep issued_by NULL');

    const baseLine = (await db.query(`
      SELECT volume_line_id, price_list_line_id
      FROM qtkd.payment_statement_line
      LIMIT 1
    `)).rows[0];

    const accountants = (await db.query(`
      SELECT user_account_id FROM qtkd.user_account WHERE role = 'Accountant' AND status = 'Active' ORDER BY username
    `)).rows;
    const boards = (await db.query(`
      SELECT user_account_id FROM qtkd.user_account WHERE role IN ('BoardMember', 'BoardChair') AND status = 'Active' ORDER BY username
    `)).rows;

    const creatorId = accountants[0].user_account_id;
    const reviewer1Id = (accountants[1] ?? accountants[0]).user_account_id;
    const reviewer2Id = boards[0].user_account_id;

    const ops = (await db.query(`
      SELECT user_account_id FROM qtkd.user_account WHERE role = 'OperationsManager' AND status = 'Active' ORDER BY username LIMIT 1
    `)).rows[0];
    await db.query(`
      INSERT INTO qtkd.volume_period_version (volume_period_version_id, volume_period_id, revision, snapshot, locked_by, locked_at)
      SELECT $1, $2, 1, '{}'::jsonb, $3, now() - interval '1 hour'
      WHERE NOT EXISTS (SELECT 1 FROM qtkd.volume_period_version WHERE volume_period_id = $2)
    `, [randomUUID(), seeded.volume_period_id, ops?.user_account_id ?? creatorId]);

    const stmt1Id = randomUUID();
    const line1Id = randomUUID();
    await db.query(`
      INSERT INTO qtkd.payment_statement (
        payment_statement_id, payment_statement_code, contract_id, billing_period, volume_period_id, volume_revision,
        price_list_id, version, customer_name_snapshot, tax_code_snapshot, address_snapshot, representative_snapshot,
        subtotal, tax_amount, total_amount, status, is_locked, created_by
      ) VALUES (
        $1, 'BTT-2026-901', $2, '2026-12', $3, 1,
        $4, 1, $5, $6, $7, $8,
        10000000, 800000, 10800000, 'Reconciled', false, $9
      )
    `, [
      stmt1Id, seeded.contract_id, seeded.volume_period_id,
      seeded.price_list_id, seeded.customer_name_snapshot, seeded.tax_code_snapshot,
      seeded.address_snapshot, seeded.representative_snapshot, creatorId,
    ]);

    await db.query(`
      INSERT INTO qtkd.payment_statement_line (
        payment_statement_line_id, payment_statement_id, volume_line_id, price_list_line_id, quantity, unit_price, amount
      ) VALUES ($1, $2, $3, $4, 10, 1000000, 10000000)
    `, [line1Id, stmt1Id, baseLine.volume_line_id, baseLine.price_list_line_id]);

    const roundId = randomUUID();
    const step1Id = randomUUID();
    const step2Id = randomUUID();
    await db.query(`
      UPDATE qtkd.payment_statement SET status = 'Submitted', submission_note = 'Trình duyệt kỳ 12/2026'
      WHERE payment_statement_id = $1
    `, [stmt1Id]);

    await db.query(`
      INSERT INTO qtkd.approval_round (
        approval_round_id, record_type, payment_statement_id, record_version, round_no, submitted_by, result, record_snapshot
      ) VALUES ($1, 'PaymentStatement', $2, 1, 1, $3, 'Running', '{"roundNo":1}'::jsonb)
    `, [roundId, stmt1Id, creatorId]);

    await db.query(`
      INSERT INTO qtkd.approval_step (approval_step_id, approval_round_id, step_order, step_name, step_status)
      VALUES ($1, $3, 1, 'Duyệt kế toán', 'NotStarted'),
             ($2, $3, 2, 'Phê duyệt', 'NotStarted')
    `, [step1Id, step2Id, roundId]);

    // Direct figure edits or line edits while Submitted MUST be blocked
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement SET subtotal = 20000000 WHERE payment_statement_id = $1`, [stmt1Id]),
      /Payment statement figures are locked in status Submitted/,
    );
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement_line SET quantity = 20 WHERE payment_statement_line_id = $1`, [line1Id]),
      /Payment statement lines are locked in status Submitted/,
    );

    // Step 1 & Step 2 approval
    await db.query(`
      UPDATE qtkd.approval_step SET assignee_id = $2, assigned_by = $2, assigned_at = now(), step_status = 'Pending'
      WHERE approval_step_id = $1
    `, [step1Id, reviewer1Id]);
    await db.query(`
      UPDATE qtkd.approval_step SET step_status = 'Completed', decision = 'Approve', comment = 'Khớp số liệu đối soát', decided_by = $2, decided_at = now()
      WHERE approval_step_id = $1
    `, [step1Id, reviewer1Id]);
    await db.query(`
      UPDATE qtkd.approval_step SET assignee_id = $2, assigned_by = $2, assigned_at = now(), step_status = 'Pending'
      WHERE approval_step_id = $1
    `, [step2Id, reviewer2Id]);
    await db.query(`
      UPDATE qtkd.approval_step SET step_status = 'Completed', decision = 'Approve', comment = 'Đồng ý phê duyệt', decided_by = $2, decided_at = now()
      WHERE approval_step_id = $1
    `, [step2Id, reviewer2Id]);
    await db.query(`UPDATE qtkd.approval_round SET result = 'Completed', ended_at = now() WHERE approval_round_id = $1`, [roundId]);
    await db.query(`UPDATE qtkd.payment_statement SET status = 'Approved' WHERE payment_statement_id = $1`, [stmt1Id]);

    // Create signed attachment & move to Signed
    const signedAttachmentId = randomUUID();
    const sha256 = 'A'.repeat(64);
    await db.query(`
      INSERT INTO qtkd.attachment (
        attachment_id, record_type, payment_statement_id, file_name, file_path, file_size, content_type, uploaded_by
      ) VALUES ($1, 'PaymentStatement', $2, 'BTT-2026-901-signed.pdf', 'a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4', 12345, 'application/pdf', $3)
    `, [signedAttachmentId, stmt1Id, reviewer2Id]);

    await db.query(`UPDATE qtkd.payment_statement SET status = 'Signed' WHERE payment_statement_id = $1`, [stmt1Id]);

    // New issuance MUST require issued_by, issued_file_id and issued_file_sha256
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement SET status = 'Issued', is_locked = true, issued_at = now() WHERE payment_statement_id = $1`, [stmt1Id]),
      /Issuing a payment statement requires issued_by, issued_at, issued_file_id and issued_file_sha256/,
    );
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement SET status = 'Issued', is_locked = true, issued_at = now(), issued_by = $2 WHERE payment_statement_id = $1`, [stmt1Id, creatorId]),
      /Issuing a payment statement requires issued_by, issued_at, issued_file_id and issued_file_sha256/,
    );

    // Valid issuance with pinned file & SHA-256
    await db.query(`
      UPDATE qtkd.payment_statement
      SET status = 'Issued', is_locked = true, issued_at = now(), issued_by = $2, issued_file_id = $3, issued_file_sha256 = $4
      WHERE payment_statement_id = $1
    `, [stmt1Id, creatorId, signedAttachmentId, sha256]);

    // PAY-05: Once Issued, payment_statement, payment_statement_line AND the pinned attachment are completely immutable!
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement SET submission_note = 'Sửa trái phép' WHERE payment_statement_id = $1`, [stmt1Id]),
      /Issued payment statement is immutable/,
    );
    await assert.rejects(
      db.query(`DELETE FROM qtkd.payment_statement_line WHERE payment_statement_line_id = $1`, [line1Id]),
      /Payment statement lines are locked in status Issued/,
    );
    await assert.rejects(
      db.query(`UPDATE qtkd.attachment SET file_path = 'tampered-path' WHERE attachment_id = $1`, [signedAttachmentId]),
      /Attachment of an issued payment statement is immutable/,
    );
    await assert.rejects(
      db.query(`DELETE FROM qtkd.attachment WHERE attachment_id = $1`, [signedAttachmentId]),
      /Attachment of an issued payment statement is immutable/,
    );

    // APR-04: Rejected finality
    const stmt2Id = randomUUID();
    await db.query(`
      INSERT INTO qtkd.payment_statement (
        payment_statement_id, payment_statement_code, contract_id, billing_period, volume_period_id, volume_revision,
        price_list_id, version, customer_name_snapshot, tax_code_snapshot, address_snapshot, representative_snapshot,
        subtotal, tax_amount, total_amount, status, is_locked, created_by
      ) VALUES (
        $1, 'BTT-2026-902', $2, '2026-09', $3, 1,
        $4, 1, $5, $6, $7, $8,
        5000000, 400000, 5400000, 'Rejected', false, $9
      )
    `, [
      stmt2Id, seeded.contract_id, seeded.volume_period_id,
      seeded.price_list_id, seeded.customer_name_snapshot, seeded.tax_code_snapshot,
      seeded.address_snapshot, seeded.representative_snapshot, creatorId,
    ]);
    await assert.rejects(
      db.query(`UPDATE qtkd.payment_statement SET status = 'Reconciled' WHERE payment_statement_id = $1`, [stmt2Id]),
      /Rejected payment statement cannot re-enter workflow/,
    );
  });

  // Scenario B (P2 Regression): Upgrade from 20261209000100_PaymentStatementCreate (PAY-01)
  // - Historical Issued statement WITHOUT PAYMENT_ISSUED audit event MUST keep issued_by = NULL (never invent created_by!)
  // - Historical Issued statement WITH PAYMENT_ISSUED audit event backfills issued_by = audit.actor_id.
  const pay01BaselineFile = join(temp, 'pay01-baseline.sql');
  const scriptBuild = spawnSync('dotnet', [
    'ef', 'migrations', 'script', '0', '20261209000100_PaymentStatementCreate',
    '-p', 'src/QTKD.Infrastructure', '-s', 'src/QTKD.Infrastructure', '-c', 'QtkdDbContext',
    '--no-build', '--output', pay01BaselineFile,
  ], {
    cwd: join(repo, 'backend'),
    encoding: 'utf8',
    windowsHide: true,
    shell: process.platform === 'win32',
  });
  assert.equal(scriptBuild.status, 0, scriptBuild.stderr || scriptBuild.stdout);

  await withServer(async (db) => {
    await db.exec('CREATE ROLE anon; CREATE ROLE authenticated;');
    const script = (await readFile(pay01BaselineFile, 'utf8')).replace(/^\uFEFF/, '');
    for (const part of script.split(/(^START TRANSACTION;[ \t]*\r?$|^COMMIT;[ \t]*\r?$)/m)) {
      if (part.trim()) await db.exec(part);
    }
  }, async (port, db) => {
    const deptId = randomUUID();
    const creatorId = randomUUID();
    const issuerId = randomUUID();
    const customerId = randomUUID();
    const contractId = randomUUID();
    const priceListId = randomUUID();
    const volumePeriodId = randomUUID();
    const volumeVersionId = randomUUID();
    const legacyNoAuditId = randomUUID();
    const legacyAuditedId = randomUUID();

    await db.exec('BEGIN;');
    await db.exec("SET LOCAL qtkd.history_import = 'on';");
    await db.query(`INSERT INTO qtkd.department (department_id, code, department_name) VALUES ($1, 'KTOAN_T', 'Phòng Kế toán Test')`, [deptId]);
    await db.query(`
      INSERT INTO qtkd.user_account (user_account_id, username, password_hash, full_name, company_email, department_id, role, status, must_change_password)
      VALUES ($1, 'acct.creator', '$2b$12$' || repeat('a', 53), 'Người Lập', 'creator@test.invalid', $3, 'Accountant', 'Active', false),
             ($2, 'acct.issuer', '$2b$12$' || repeat('b', 53), 'Người Phát Hành', 'issuer@test.invalid', $3, 'Accountant', 'Active', false)
    `, [creatorId, issuerId, deptId]);
    await db.query(`
      INSERT INTO qtkd.customer (customer_id, customer_code, customer_name, tax_code, address, legal_representative, email, account_manager_id, status)
      VALUES ($1, 'KH-999001', 'Khách hàng Lịch sử', '0399990001', 'TP.HCM', 'Đại diện', 'kh@test.invalid', $2, 'Active')
    `, [customerId, creatorId]);
    await db.query(`
      INSERT INTO qtkd.contract (contract_id, contract_code, title, document_type, contract_type, customer_id, owning_department_id, owner_id, start_date, end_date, contract_value, payment_terms, content, status)
      VALUES ($1, 'HD-2026-991', 'Hợp đồng Lịch sử', 'Contract', 'Dịch vụ logistics', $2, $3, $4, '2026-01-01', '2026-12-31', 10000000, 'Thanh toán 30 ngày', 'Nội dung hợp đồng lịch sử', 'Active')
    `, [contractId, customerId, deptId, creatorId]);
    await db.query(`
      INSERT INTO qtkd.price_list (price_list_id, price_list_code, contract_id, version_no, version, effective_from, effective_to, applied_from, applied_to, approved_at, applied_at, status, created_by, owner_id)
      VALUES ($1, 'BG-999001', $2, 1, 1, '2026-01-01', '2026-12-31', '2026-01-01', '2026-12-31', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', 'Effective', $3, $3)
    `, [priceListId, contractId, creatorId]);
    await db.query(`
      INSERT INTO qtkd.volume_period (volume_period_id, contract_id, billing_period, status, revision, locked_by, locked_at)
      VALUES ($1, $2, '2026-10', 'Locked', 1, $3, '2026-11-01T01:00:00Z')
    `, [volumePeriodId, contractId, creatorId]);
    await db.query(`
      INSERT INTO qtkd.volume_period_version (volume_period_version_id, volume_period_id, revision, snapshot, locked_by, locked_at)
      VALUES ($1, $2, 1, '{}'::jsonb, $3, '2026-11-01T01:00:00Z')
    `, [volumeVersionId, volumePeriodId, creatorId]);

    // Insert 2 historical Issued statements at PAY-01 schema level (before issued_by existed)
    await db.query(`
      INSERT INTO qtkd.payment_statement (
        payment_statement_id, payment_statement_code, contract_id, billing_period, volume_period_id, volume_period_version_id, volume_revision,
        price_list_id, customer_name_snapshot, tax_code_snapshot, address_snapshot, representative_snapshot,
        subtotal, tax_amount, total_amount, status, issued_at, is_locked, created_by, created_at
      ) VALUES
      ($1, 'BTT-2026-001', $3, '2026-10', $4, $5, 1, $6, 'Khách hàng Lịch sử', '0399990001', 'TP.HCM', 'Đại diện', 1000000, 80000, 1080000, 'Issued', '2026-11-02T02:00:00Z', true, $7, '2026-11-01T02:00:00Z'),
      ($2, 'BTT-2026-002', $3, '2026-11', $4, $5, 1, $6, 'Khách hàng Lịch sử', '0399990001', 'TP.HCM', 'Đại diện', 2000000, 160000, 2160000, 'Issued', '2026-11-03T02:00:00Z', true, $7, '2026-11-01T03:00:00Z')
    `, [legacyNoAuditId, legacyAuditedId, contractId, volumePeriodId, volumeVersionId, priceListId, creatorId]);

    // Only BTT-2026-002 has an explicit PAYMENT_ISSUED audit event (by issuerId != creatorId); BTT-2026-001 has 0 audit events!
    await db.query(`
      INSERT INTO qtkd.audit_log (entity_type, entity_id, action, actor_id, status_before, status_after, acted_at)
      VALUES ('PaymentStatement', $1, 'PAYMENT_ISSUED', $2, 'Signed', 'Issued', '2026-11-03T02:00:00Z')
    `, [legacyAuditedId, issuerId]);
    await db.exec('COMMIT;');

    const up = await run(port, 'migrate');
    assert.equal(up.code, 0, up.out);

    const rows = (await db.query(`
      SELECT payment_statement_code, status::text, is_locked, issued_at, issued_by
      FROM qtkd.payment_statement
      ORDER BY payment_statement_code
    `)).rows;

    assert.equal(rows[0].payment_statement_code, 'BTT-2026-001');
    assert.equal(rows[0].status, 'Issued');
    assert.equal(rows[0].is_locked, true);
    assert.equal(rows[0].issued_by, null, 'P2: Historical Issued statement with 0 audit events MUST leave issued_by NULL');

    assert.equal(rows[1].payment_statement_code, 'BTT-2026-002');
    assert.equal(rows[1].issued_by, issuerId, 'Historical Issued statement with explicit PAYMENT_ISSUED audit event backfills exact actor_id');
  });

  // Scenario C: Upgrade from older 20261209000200_PaymentApprovalAndIssue (missing issued_file_id & issued_file_sha256)
  // Verifies 5 backfill cases: outbox-only, audit-only, conflicting outbox/audit, no evidence, and matching outbox+audit.
  await withServer(async (db) => {
    await db.exec('CREATE ROLE anon; CREATE ROLE authenticated;');
  }, async (port, db) => {
    let r = await run(port, 'migrate');
    assert.equal(r.code, 0, r.out);
    r = await run(port, 'seed');
    assert.equal(r.code, 0, r.out);

    // Roll back schema to older 20261209000200_PaymentApprovalAndIssue without issued_file_id / issued_file_sha256
    await db.exec(`
      DROP TRIGGER IF EXISTS payment_statement_guard ON qtkd.payment_statement;
      DROP TRIGGER IF EXISTS payment_issued_attachment_guard ON qtkd.attachment;
      ALTER TABLE qtkd.payment_statement DROP CONSTRAINT IF EXISTS payment_issued_lock;
      ALTER TABLE qtkd.payment_statement DROP COLUMN IF EXISTS issued_file_id, DROP COLUMN IF EXISTS issued_file_sha256;
    `);
    const hist = (await db.query(`SELECT table_schema, table_name FROM information_schema.tables WHERE table_name ILIKE '%migration%' LIMIT 1`)).rows[0];
    await db.query(`DELETE FROM "${hist.table_schema}"."${hist.table_name}" WHERE "MigrationId" = '20261211000100_PaymentIssuedFileIntegrity'`);

    const baseStmt = (await db.query(`
      SELECT contract_id, volume_period_id, price_list_id, created_by
      FROM qtkd.payment_statement WHERE payment_statement_code = 'BTT-2026-001'
    `)).rows[0];

    const shaA = 'AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA';
    const shaB = 'BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB';
    const shaC = 'CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC';

    const ids = {
      outboxOnly: randomUUID(),
      auditOnly: randomUUID(),
      conflict: randomUUID(),
      noEvidence: randomUUID(),
      bothMatch: randomUUID(),
    };
    const fileIds = {
      outboxOnly: randomUUID(),
      auditOnly: randomUUID(),
      conflict1: randomUUID(),
      conflict2: randomUUID(),
      bothMatch: randomUUID(),
    };

    await db.exec("BEGIN; SET LOCAL qtkd.history_import = 'on';");
    for (const [k, sid] of [
      ['BTT-2026-901', ids.outboxOnly],
      ['BTT-2026-902', ids.auditOnly],
      ['BTT-2026-903', ids.conflict],
      ['BTT-2026-904', ids.noEvidence],
      ['BTT-2026-905', ids.bothMatch],
    ]) {
      await db.query(`
        INSERT INTO qtkd.payment_statement (
          payment_statement_id, payment_statement_code, contract_id, billing_period, volume_period_id, volume_revision,
          price_list_id, customer_name_snapshot, tax_code_snapshot, address_snapshot, representative_snapshot,
          subtotal, tax_amount, total_amount, status, issued_at, issued_by, is_locked, created_by, created_at
        ) VALUES ($1, $2, $3, '2026-10', $4, 1, $5, 'KH Cũ', '0399990002', 'HCM', 'Đại diện', 1000, 100, 1100, 'Issued', '2026-11-05T02:00:00Z', $6, true, $6, '2026-11-01T02:00:00Z')
      `, [sid, k, baseStmt.contract_id, baseStmt.volume_period_id, baseStmt.price_list_id, baseStmt.created_by]);
    }

    for (const [fid, sid] of [
      [fileIds.outboxOnly, ids.outboxOnly],
      [fileIds.auditOnly, ids.auditOnly],
      [fileIds.conflict1, ids.conflict],
      [fileIds.conflict2, ids.conflict],
      [fileIds.bothMatch, ids.bothMatch],
    ]) {
      await db.query(`
        INSERT INTO qtkd.attachment (attachment_id, record_type, payment_statement_id, file_name, file_path, file_size, content_type, uploaded_by)
        VALUES ($1, 'PaymentStatement', $2, 'signed.pdf', 'payments/signed.pdf', 123, 'application/pdf', $3)
      `, [fid, sid, baseStmt.created_by]);
    }

    // 1. Outbox only
    await db.query(`
      INSERT INTO qtkd.mail_outbox (mail_outbox_id, record_type, payment_statement_id, purpose, channel, party, recipient, body, attempts, next_attempt_at, source_id, payload, state, created_by)
      VALUES ($1, 'PaymentStatement', $2, 'PaymentIssued', 'Email', 'customer', 'a@b.vn', 'Issued', 1, now(), $3, $4::jsonb, 'Sent', $5)
    `, [randomUUID(), ids.outboxOnly, fileIds.outboxOnly, JSON.stringify({ signedFileSha256: shaA }), baseStmt.created_by]);

    // 2. Audit only
    await db.query(`
      INSERT INTO qtkd.audit_log (entity_type, entity_id, action, actor_id, status_before, status_after, value_after)
      VALUES ('PaymentStatement', $1, 'PAYMENT_ISSUED', $2, 'Signed', 'Issued', $3)
    `, [ids.auditOnly, baseStmt.created_by, JSON.stringify({ signedFileId: fileIds.auditOnly, signedFileSha256: shaB })]);

    // 3. Conflicting outbox vs audit
    await db.query(`
      INSERT INTO qtkd.mail_outbox (mail_outbox_id, record_type, payment_statement_id, purpose, channel, party, recipient, body, attempts, next_attempt_at, source_id, payload, state, created_by)
      VALUES ($1, 'PaymentStatement', $2, 'PaymentIssued', 'Email', 'customer', 'a@b.vn', 'Issued', 1, now(), $3, $4::jsonb, 'Sent', $5)
    `, [randomUUID(), ids.conflict, fileIds.conflict1, JSON.stringify({ signedFileSha256: shaA }), baseStmt.created_by]);
    await db.query(`
      INSERT INTO qtkd.audit_log (entity_type, entity_id, action, actor_id, status_before, status_after, value_after)
      VALUES ('PaymentStatement', $1, 'PAYMENT_ISSUED', $2, 'Signed', 'Issued', $3)
    `, [ids.conflict, baseStmt.created_by, JSON.stringify({ signedFileId: fileIds.conflict2, signedFileSha256: shaB })]);

    // 5. Both match
    await db.query(`
      INSERT INTO qtkd.mail_outbox (mail_outbox_id, record_type, payment_statement_id, purpose, channel, party, recipient, body, attempts, next_attempt_at, source_id, payload, state, created_by)
      VALUES ($1, 'PaymentStatement', $2, 'PaymentIssued', 'Email', 'customer', 'a@b.vn', 'Issued', 1, now(), $3, $4::jsonb, 'Sent', $5)
    `, [randomUUID(), ids.bothMatch, fileIds.bothMatch, JSON.stringify({ signedFileSha256: shaC }), baseStmt.created_by]);
    await db.query(`
      INSERT INTO qtkd.audit_log (entity_type, entity_id, action, actor_id, status_before, status_after, value_after)
      VALUES ('PaymentStatement', $1, 'PAYMENT_ISSUED', $2, 'Signed', 'Issued', $3)
    `, [ids.bothMatch, baseStmt.created_by, JSON.stringify({ signedFileId: fileIds.bothMatch, signedFileSha256: shaC })]);
    await db.exec('COMMIT;');

    const up = await run(port, 'migrate');
    assert.equal(up.code, 0, up.out);
    assert.match(up.out, /20261211000100_PaymentIssuedFileIntegrity/);

    const upgraded = (await db.query(`
      SELECT payment_statement_code, issued_file_id, issued_file_sha256
      FROM qtkd.payment_statement
      WHERE payment_statement_code LIKE 'BTT-2026-90%'
      ORDER BY payment_statement_code
    `)).rows;

    assert.equal(upgraded[0].issued_file_id, fileIds.outboxOnly);
    assert.equal(upgraded[0].issued_file_sha256, shaA);

    assert.equal(upgraded[1].issued_file_id, fileIds.auditOnly);
    assert.equal(upgraded[1].issued_file_sha256, shaB);

    assert.equal(upgraded[2].issued_file_id, null, 'Conflicting outbox and audit MUST NOT backfill');
    assert.equal(upgraded[2].issued_file_sha256, null);

    assert.equal(upgraded[3].issued_file_id, null, 'No evidence MUST remain NULL');
    assert.equal(upgraded[3].issued_file_sha256, null);

    assert.equal(upgraded[4].issued_file_id, fileIds.bothMatch);
    assert.equal(upgraded[4].issued_file_sha256, shaC);

    // Immutability trigger restored
    await assert.rejects(
      () => db.query(`UPDATE qtkd.payment_statement SET submission_note = 'tamper' WHERE payment_statement_id = $1`, [ids.outboxOnly]),
      /immutable/i,
    );

    // Rerun migrate -> 0 pending
    const rerun = await run(port, 'migrate');
    assert.equal(rerun.code, 0, rerun.out);
    assert.match(rerun.out, /0 pending|Không có migration chờ/);
  });

  console.log('PASS payments-workflow: 2-step approval, Submitted lock, APR-04 Rejected finality, PAY-05 statement/line/attachment immutability, and P2 PAY-01 + PAY-09 historical upgrades verified');
} finally {
  await rm(temp, { recursive: true, force: true });
}
