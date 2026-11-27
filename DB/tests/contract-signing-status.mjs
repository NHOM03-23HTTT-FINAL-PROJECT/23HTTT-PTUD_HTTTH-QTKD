// Disposable PostgreSQL/WASM. No environment files, network or shared database access.
import assert from 'node:assert/strict';
import { readFile, readdir } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { PGlite } from '@electric-sql/pglite';

const sqlDir = new URL('../../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/', import.meta.url);
const backfill = '20261127001850_BackfillContractSigningStatus.sql';
const db = await PGlite.create();
let checks = 0;
try {
  for (const name of (await readdir(sqlDir)).filter(n => n.endsWith('.sql')).sort()) {
    if (name.includes('_EfHistoryRls') || name === backfill) continue;
    await db.exec(await readFile(new URL(name, sqlDir), 'utf8'));
  }
  const fixture = JSON.parse(await readFile(new URL('../../backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json', import.meta.url), 'utf8'));
  async function insert(table, row) {
    const keys = Object.keys(row);
    await db.query(`INSERT INTO qtkd."${table}" (${keys.map(k => `"${k}"`).join(',')}) VALUES (${keys.map((_, i) => '$' + (i + 1)).join(',')})`,
      keys.map(k => typeof row[k] === 'object' && row[k] !== null ? JSON.stringify(row[k]) : row[k]));
  }
  for (const row of fixture.tables.department) await insert('department', { ...row, manager_id: null });
  for (const row of fixture.tables.user_account) await insert('user_account', row);
  for (const row of fixture.tables.customer) await insert('customer', row);
  const source = fixture.tables.contract[0];
  async function contract(overrides = {}) {
    const id = randomUUID();
    await insert('contract', { ...source, contract_id: id, contract_code: 'HD-' + id, status: 'Approved',
      start_date: '2020-01-01', end_date: '2099-12-31', ...overrides });
    return id;
  }
  async function session(contractId, { status = 'PendingSend', version = 1, expired = false, evidence = true } = {}) {
    const id = randomUUID();
    await insert('signing_session', { signing_session_id: id, record_type: 'Contract', contract_id: contractId,
      provider_session_id: 'qa:' + id, status, reason: status === 'Cancelled' ? 'QA cancellation' : null, company_signer_id: fixture.ids.boardMember,
      customer_signer_name: 'QA', customer_signer_email: 'qa@example.invalid', sent_by: source.owner_id,
      sent_at: '2026-01-01T00:00:00Z' });
    if (evidence) await insert('signing_evidence', { signing_session_id: id, document_version: version,
      request_fingerprint: randomUUID().replaceAll('-', '').repeat(2), snapshot: {},
      customer_token_hash: randomUUID().replaceAll('-', '').repeat(2), company_token_hash: randomUUID().replaceAll('-', '').repeat(2),
      company_signer_name: 'QA', company_signer_email: 'qa@example.invalid',
      created_at: '2020-01-01T00:00:00Z', expires_at: expired ? '2021-01-01T00:00:00Z' : '2099-12-31T00:00:00Z' });
    return id;
  }
  const pending = await contract(); await session(pending);
  const inProgress = await contract(); await session(inProgress, { status: 'Signing' });
  const expiredLink = await contract(); await session(expiredLink, { expired: true });
  const staleVersion = await contract(); await session(staleVersion, { version: 2 });
  const missingEvidence = await contract(); await session(missingEvidence, { evidence: false });
  const cancelledSession = await contract(); await session(cancelledSession, { status: 'Cancelled' });
  const expiredDocument = await contract({ end_date: '2021-01-01' }); await session(expiredDocument);
  const cancellation = await contract(); await session(cancellation);
  await insert('contract_cancellation_request', { contract_cancellation_request_id: randomUUID(), contract_id: cancellation,
    requested_by: source.owner_id, party: 'company', reason: 'QA pending cancellation', original_status: 'Approved',
    contract_version: 1, sales_assignee_id: fixture.ids.salesManager, board_assignee_id: fixture.ids.boardMember, status: 'pending-sales' });
  const child = await contract({ document_type: 'Appendix', parent_contract_id: pending, status: 'Draft' });
  await insert('contract_appendix_detail', { contract_id: child, created_by: source.owner_id, adjustment_types: ['terms'],
    effective_from: '2026-01-01', service_changes: [], terms_after: 'QA terms', reason: 'QA' });
  await db.query("UPDATE qtkd.contract SET status='Approved' WHERE contract_id=$1", [child]);
  await session(child);
  // A signed extension can keep a parent live after its original end date.
  const extendedParent = await contract({ end_date: '2021-01-01' });
  const extension = await contract({ document_type: 'Appendix', parent_contract_id: extendedParent, status: 'Draft' });
  await insert('contract_appendix_detail', { contract_id: extension, created_by: source.owner_id, adjustment_types: ['extension'],
    effective_from: '2021-01-01', original_end_date: '2021-01-01', new_contract_end_date: '2099-12-31',
    service_changes: [], reason: 'QA signed extension' });
  await db.query("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=$1", [extension]);
  await session(extendedParent);

  await db.exec(await readFile(new URL(backfill, sqlDir), 'utf8'));
  for (const id of [pending, inProgress, child, extendedParent]) {
    const row = (await db.query('SELECT status,version FROM qtkd.contract WHERE contract_id=$1', [id])).rows[0];
    assert.deepEqual(row, { status: 'Signing', version: 1 }); checks++;
  }
  for (const id of [expiredLink, staleVersion, missingEvidence, cancelledSession, expiredDocument, cancellation]) {
    const row = (await db.query('SELECT status,version FROM qtkd.contract WHERE contract_id=$1', [id])).rows[0];
    assert.deepEqual(row, { status: 'Approved', version: 1 }); checks++;
  }
  await db.exec(await readFile(new URL(backfill, sqlDir), 'utf8'));
  assert.equal((await db.query("SELECT count(*)::int AS count FROM qtkd.contract WHERE status='Signing'")).rows[0].count, 4); checks++;
  const declinedTarget = await contract();
  const declined = await session(declinedTarget, { status: 'Signing' });
  await assert.rejects(db.query("UPDATE qtkd.signing_session SET status='Declined', reason=' ' WHERE signing_session_id=$1", [declined]), /signing_failure_reason/); checks++;
  await db.query("UPDATE qtkd.signing_session SET status='Declined', reason='Sai giá' WHERE signing_session_id=$1", [declined]); checks++;
  console.log(`PASS ${checks} signing status/backfill SQL checks on disposable PGlite.`);
} finally { await db.close(); }
