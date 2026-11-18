// Disposable PostgreSQL/WASM only. Never reads .env, opens a socket, or touches Supabase.
import assert from 'node:assert/strict';
import { readFile, readdir } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { PGlite } from '@electric-sql/pglite';

const sqlDir = new URL('../../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/', import.meta.url);
const db = await PGlite.create();
let checks = 0;
try {
  for (const name of (await readdir(sqlDir)).filter(n => n.endsWith('.sql')).sort()) {
    if (name.includes('_EfHistoryRls')) continue;
    await db.exec(await readFile(new URL(name, sqlDir), 'utf8'));
  }
  const fixture = JSON.parse(await readFile(new URL('../../backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json', import.meta.url), 'utf8'));
  async function insert(table, row) {
    const columns = Object.keys(row);
    await db.query(`INSERT INTO qtkd."${table}" (${columns.map(c => `"${c}"`).join(',')}) VALUES (${columns.map((_, i) => '$' + (i + 1)).join(',')})`,
      columns.map(c => typeof row[c] === 'object' && row[c] !== null ? JSON.stringify(row[c]) : row[c]));
  }
  for (const row of fixture.tables.department) await insert('department', { ...row, manager_id: null });
  for (const row of fixture.tables.user_account) await insert('user_account', row);
  for (const row of fixture.tables.customer) await insert('customer', row);
  const source = fixture.tables.contract[0];
  const parent = randomUUID(), appendix = randomUUID();
  await insert('contract', { ...source, contract_id: parent, contract_code: 'HD-SCHEMA-QA', status: 'Approved' });
  await insert('contract', { ...source, contract_id: appendix, contract_code: 'PL-SCHEMA-QA', document_type: 'Appendix', parent_contract_id: parent, status: 'Draft' });
  const detail = { contract_id: appendix, created_by: source.owner_id, adjustment_types: ['terms'], effective_from: '2026-11-01',
    service_changes: [], terms_before: 'Trước', terms_after: 'Sau', reason: 'Kiểm tra' };
  await insert('contract_appendix_detail', detail);
  const protectedTables = await db.query("SELECT tablename FROM pg_tables WHERE schemaname='qtkd' AND rowsecurity AND tablename IN ('contract_appendix_detail','signing_evidence','signing_mail')");
  assert.equal(protectedTables.rows.length, 3); checks++;
  await assert.rejects(() => db.query('UPDATE qtkd.contract SET content=$1 WHERE contract_id=$2', ['Rewritten', parent]), /only change/); checks++;
  await assert.rejects(() => insert('contract', { ...source, contract_id: randomUUID(), document_type: 'Appendix', parent_contract_id: appendix }), /original contract/); checks++;
  await db.query("UPDATE qtkd.contract SET status='Approved' WHERE contract_id=$1", [appendix]);
  await assert.rejects(() => db.query("UPDATE qtkd.contract_appendix_detail SET terms_after='Edited' WHERE contract_id=$1", [appendix]), /editable only/); checks++;
  const session = randomUUID();
  const signing = { signing_session_id: session, record_type: 'Contract', contract_id: parent, provider_session_id: 'qa:' + session,
    status: 'PendingSend', company_signer_id: fixture.ids.boardMember, customer_signer_name: 'Khách hàng QA',
    customer_signer_email: 'qa@example.invalid', sent_by: source.owner_id, sent_at: new Date().toISOString() };
  await insert('signing_session', signing);
  await assert.rejects(() => insert('signing_session', { ...signing, signing_session_id: randomUUID(), provider_session_id: randomUUID() }), /signing_one_contract/); checks++;
  await assert.rejects(() => db.query("UPDATE qtkd.signing_session SET status='Succeeded' WHERE signing_session_id=$1", [session]), /signing_success/); checks++;
  await assert.rejects(() => insert('signing_evidence', { signing_session_id: session, document_version: 1,
    request_fingerprint: 'F'.repeat(64), snapshot: {}, customer_token_hash: 'A'.repeat(64), company_token_hash: 'B'.repeat(64),
    company_signer_name: 'QA', company_signer_email: 'qa@example.invalid', company_canvas: 'signature',
    created_at: '2026-11-01T00:00:00Z', expires_at: '2026-12-01T00:00:00Z' }), /signing_evidence_order/); checks++;
  await db.query("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=$1", [parent]);
  await db.query("UPDATE qtkd.contract SET status='Active' WHERE contract_id=$1", [parent]);
  await db.query("UPDATE qtkd.contract SET status='Expired' WHERE contract_id=$1", [parent]);
  await assert.rejects(() => db.query("UPDATE qtkd.contract SET status='Active' WHERE contract_id=$1", [parent]), /Ended contract/); checks++;
  console.log(`PASS ${checks} appendix/signing SQL checks on disposable PGlite; all migrations applied.`);
} finally { await db.close(); }
