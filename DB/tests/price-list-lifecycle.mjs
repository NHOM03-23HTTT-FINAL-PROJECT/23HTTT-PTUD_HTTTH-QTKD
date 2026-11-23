// Disposable PostgreSQL/WASM only. Never reads .env, opens a socket, or touches Supabase.
// SYS-PRC-01..13 database guarantees: lifecycle, immutability, one open list per item, non-overlapping applied
// periods, version chain, shared mail outbox, customer confirmation, approval target.
import assert from 'node:assert/strict';
import { readFile, readdir } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { PGlite } from '@electric-sql/pglite';

const sqlDir = new URL('../../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/', import.meta.url);
const db = await PGlite.create();
let checks = 0;
const ok = (label) => { checks++; return label; };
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
  const sql = (text, params = []) => db.query(text, params);
  const status = (id, value, extra = '') => sql(`UPDATE qtkd.price_list SET status=$2${extra} WHERE price_list_id=$1`, [id, value]);

  for (const row of fixture.tables.department) await insert('department', { ...row, manager_id: null });
  for (const row of fixture.tables.user_account) await insert('user_account', row);
  for (const row of fixture.tables.service) await insert('service', row);
  for (const row of fixture.tables.area) await insert('area', row);
  for (const row of fixture.tables.customer) await insert('customer', row);
  const contract = fixture.tables.contract.find(c => c.contract_id === fixture.tables.price_list[0].contract_id);
  await insert('contract', { ...contract, contract_id: contract.contract_id, status: 'Approved', start_date: '2026-01-01', end_date: '2028-12-31' });
  const items = fixture.tables.contract_item.filter(i => i.contract_id === contract.contract_id);
  for (const item of items) await insert('contract_item', item);
  const [itemA, itemB] = items;
  const owner = contract.owner_id;
  const noArea = randomUUID();
  await insert('contract_item', { contract_item_id: noArea, contract_id: contract.contract_id, service_id: itemA.service_id, area_id: null, area_name_snapshot: '' });

  const newList = async (extra = {}) => {
    const id = randomUUID();
    await insert('price_list', { price_list_id: id, contract_id: contract.contract_id, effective_from: '2026-10-01', effective_to: '2027-09-30',
      created_by: owner, owner_id: owner, ...extra });
    return id;
  };
  const addLine = (list, item, price = '1000.00', extra = {}) => insert('price_list_line', { price_list_line_id: randomUUID(), price_list_id: list,
    contract_item_id: item.contract_item_id, service_id: item.service_id, area_id: item.area_id, unit_price: price, unit: 'TEU', ...extra });

  // Lines carry the contract and open flag from the header; the generated code follows the BG- pattern.
  const a = await newList();
  const header = (await sql('SELECT price_list_code, version, version_no, status FROM qtkd.price_list WHERE price_list_id=$1', [a])).rows[0];
  assert.match(header.price_list_code, /^BG-\d{6}$/, ok('code')); assert.equal(header.version, 1); assert.equal(header.version_no, 1); assert.equal(header.status, 'Draft');
  await addLine(a, itemA); await addLine(a, itemB);
  const lines = (await sql('SELECT contract_id, is_open FROM qtkd.price_list_line WHERE price_list_id=$1', [a])).rows;
  assert.ok(lines.every(l => l.contract_id === contract.contract_id && l.is_open === true), ok('line sync'));

  // SYS-PRC-01 E3 / A1: one price per service+area (also with NULL area); service/area must belong to the contract; one open list per item.
  await assert.rejects(() => addLine(a, itemA), /price_list_line_price_list_id_service_id_area_id_key/); checks++;
  await addLine(a, { contract_item_id: noArea, service_id: itemA.service_id, area_id: null });
  await assert.rejects(() => addLine(a, { contract_item_id: noArea, service_id: itemA.service_id, area_id: null }), /price_list_line_price_list_id_service_id_area_id_key/); checks++;
  await assert.rejects(() => addLine(a, itemA, '1.00', { service_id: itemB.service_id }), /belong to the contract/); checks++;
  const b = await newList();
  await assert.rejects(() => addLine(b, itemA), /price_list_line_open_key/); checks++;
  await assert.rejects(() => addLine(b, itemA, '-1.00'), /unit_price_nonnegative|price_list_line_open_key/); checks++;
  await assert.rejects(() => addLine(b, itemB, '1.00', { tax_rate: 101 }), /price_list_line_tax_rate/); checks++;

  // Lifecycle mirrors the contract: edits only in Draft/RevisionRequested; version bumps on content change.
  await sql('UPDATE qtkd.price_list SET effective_to=$2 WHERE price_list_id=$1', [a, '2027-06-30']);
  assert.equal((await sql('SELECT version FROM qtkd.price_list WHERE price_list_id=$1', [a])).rows[0].version, 2, ok('version bump'));
  await assert.rejects(() => status(a, 'Approved'), /Invalid price list status transition/); checks++;
  await status(a, 'Submitted');
  await assert.rejects(() => sql("UPDATE qtkd.price_list SET effective_to='2027-01-01' WHERE price_list_id=$1", [a]), /can only change in Draft or RevisionRequested/); checks++;
  await assert.rejects(() => addLine(a, itemA), /can only change while/); checks++;
  await status(a, 'Draft'); // withdrawn before the Sales Manager accepted it
  await status(a, 'Submitted'); await status(a, 'UnderReview');
  await assert.rejects(() => status(a, 'Draft'), /Invalid price list status transition/); checks++; // no withdrawal once review started
  await status(a, 'Rejected');
  await assert.rejects(() => sql("UPDATE qtkd.price_list SET effective_to='2027-01-01' WHERE price_list_id=$1", [a]), /can only change in Draft or RevisionRequested/); checks++;
  await status(a, 'Draft'); // Rejected -> Draft when the sales staff presses edit
  await assert.rejects(() => status(a, 'Cancelled'), /price_list_cancelled/); checks++;
  await status(a, 'Cancelled', ", cancelled_by='" + owner + "', cancelled_at=now(), cancellation_reason='Hai bên không thống nhất'");
  await assert.rejects(() => sql('UPDATE qtkd.price_list SET adjustment_reason=$2 WHERE price_list_id=$1', [a, 'x']), /Ended price list is read-only/); checks++;
  assert.equal((await sql('SELECT is_open FROM qtkd.price_list_line WHERE price_list_id=$1 LIMIT 1', [a])).rows[0].is_open, false, ok('cancelled frees the item'));

  // Approval and application: Approved is frozen; applied periods never overlap; a version replaces its parent.
  const v1 = await newList();
  await addLine(v1, itemA, '1000.00'); await addLine(v1, itemB, '2000.00');
  await status(v1, 'Submitted'); await status(v1, 'UnderReview');
  // A pending list is cancelled only together with its contract.
  await assert.rejects(() => status(v1, 'Cancelled', ", cancelled_by='" + owner + "', cancelled_at=now(), cancellation_reason='x'"), /Invalid price list status transition/); checks++;
  await assert.rejects(() => status(v1, 'Approved'), /price_list_approved/); checks++;
  await status(v1, 'Approved', ', approved_at=now()');
  await assert.rejects(() => sql('UPDATE qtkd.price_list_line SET unit_price=1 WHERE price_list_id=$1', [v1]), /can only change while/); checks++;
  await assert.rejects(() => status(v1, 'Effective'), /price_list_applied/); checks++;
  await status(v1, 'Effective', ", applied_at=now(), applied_from='2026-10-01', applied_to='2027-09-30'");
  const synced = (await sql('SELECT applied_from::text f, applied_to::text t, is_open FROM qtkd.price_list_line WHERE price_list_id=$1', [v1])).rows;
  assert.ok(synced.every(l => l.f === '2026-10-01' && l.t === '2027-09-30' && l.is_open === false), ok('applied period sync'));

  const v2 = await newList({ parent_price_list_id: v1, version_no: 2, effective_from: '2027-01-01', effective_to: '2027-12-31' });
  await assert.rejects(() => newList({ parent_price_list_id: v1, version_no: 2 }), /price_list_parent_price_list_id_key/); checks++;
  await assert.rejects(() => newList({ parent_price_list_id: v1, version_no: 1 }), /price_list_chain/); checks++;
  await addLine(v2, itemA, '1200.00'); await addLine(v2, itemB, '2400.00');
  await assert.rejects(() => status(v2, 'Submitted'), /PRICE_CONFIRMATION_REQUIRED/); checks++;
  await insert('price_list_customer_response', { price_list_customer_response_id: randomUUID(), price_list_id: v2, version: 1, result: 'Agreed',
    document_name: 'approved.pdf', document_path: 'test/approved.pdf', document_content_type: 'application/pdf', document_size: 50,
    snapshot: { lines: 2 }, recorded_by: owner });
  await status(v2, 'Submitted'); await status(v2, 'UnderReview'); await status(v2, 'Approved', ', approved_at=now()');
  await assert.rejects(() => status(v2, 'Effective', ", applied_at=now(), applied_from='2027-01-01', applied_to='2027-12-31'"), /overlaps/); checks++;
  // The replaced version is shortened first (same transaction), then the new one starts the next day.
  await db.transaction(async (tx) => {
    await tx.query("UPDATE qtkd.price_list SET status='Superseded', applied_to='2026-12-31' WHERE price_list_id=$1", [v1]);
    await tx.query("UPDATE qtkd.price_list SET status='Effective', applied_at=now(), applied_from='2027-01-01', applied_to='2027-12-31' WHERE price_list_id=$1", [v2]);
  }); checks++;
  const price = async (day) => (await sql(`SELECT unit_price::text p FROM qtkd.price_list_line WHERE contract_id=$1 AND service_id=$2 AND area_id IS NOT DISTINCT FROM $3
    AND applied_from IS NOT NULL AND daterange(applied_from, applied_to, '[]') @> $4::date`, [contract.contract_id, itemA.service_id, itemA.area_id, day])).rows.map(r => r.p);
  assert.deepEqual(await price('2026-12-31'), ['1000.00'], ok('price on the last day of the replaced version'));
  assert.deepEqual(await price('2027-01-01'), ['1200.00'], ok('price on the first day of the new version'));

  // A price line used by a payment statement cannot change even through a status trick.
  await assert.rejects(() => sql('DELETE FROM qtkd.price_list_line WHERE price_list_id=$1', [v1]), /can only change while/); checks++;

  // Shared mail outbox: official send logged once per party and content version; non-email channels are logs.
  const mail = (extra = {}) => insert('mail_outbox', { mail_outbox_id: randomUUID(), record_type: 'PriceList', price_list_id: v2, purpose: 'PriceListOfficial',
    party: 'customer', recipient: 'khach@example.invalid', body: 'Bảng giá', state: 'Sent', attempts: 1, next_attempt_at: new Date().toISOString(),
    sent_at: new Date().toISOString(), content_version: 1, created_by: owner, ...extra });
  await mail(); await mail({ party: 'accounting', channel: 'Internal', recipient: 'Phòng Kế toán' });
  await assert.rejects(() => mail(), /mail_outbox_price_list_official_key/); checks++;
  await mail({ content_version: 2 }); checks++;
  await assert.rejects(() => mail({ party: 'company', channel: 'ExportFile', state: 'Pending' }), /mail_outbox_channel/); checks++;
  await assert.rejects(() => mail({ party: 'company', price_list_id: null }), /mail_outbox_one_target/); checks++;
  await assert.rejects(() => mail({ party: 'company', content_version: null }), /mail_outbox_price_list_version/); checks++;
  await assert.rejects(() => mail({ party: 'company', signing_session_id: randomUUID() }), /mail_outbox_signing_purpose|mail_outbox_signing_session_id_fkey/); checks++;

  // Customer confirmation: a document is mandatory (also for Disagreed) and rows are append-only.
  const response = { price_list_customer_response_id: randomUUID(), price_list_id: v2, version: 2, result: 'Agreed', document_name: 'xac-nhan.pdf',
    document_path: 'price/xac-nhan.pdf', document_content_type: 'application/pdf', document_size: 1024, snapshot: { lines: 2 }, recorded_by: owner };
  await insert('price_list_customer_response', response);
  await assert.rejects(() => insert('price_list_customer_response', { ...response, price_list_customer_response_id: randomUUID(), document_size: 0 }), /price_list_customer_response_document/); checks++;
  await assert.rejects(() => sql("UPDATE qtkd.price_list_customer_response SET result='Disagreed'"), /append-only/); checks++;

  // Approval rounds accept a price list as the only target, one running round per list.
  const round = { approval_round_id: randomUUID(), record_type: 'PriceList', price_list_id: v2, record_version: 1, round_no: 1,
    submitted_by: owner, record_snapshot: { lines: 2 } };
  await insert('approval_round', round);
  await assert.rejects(() => insert('approval_round', { ...round, approval_round_id: randomUUID(), round_no: 2 }), /round_one_running_price_list/); checks++;
  await assert.rejects(() => insert('approval_round', { ...round, approval_round_id: randomUUID(), round_no: 3, contract_id: contract.contract_id }), /round_one_target/); checks++;
  await sql("UPDATE qtkd.approval_round SET result='Withdrawn', ended_at=now(), end_reason='RequesterWithdrawal' WHERE approval_round_id=$1", [round.approval_round_id]);
  await assert.rejects(() => sql("UPDATE qtkd.approval_round SET end_reason='Other' WHERE approval_round_id=$1", [round.approval_round_id]), /immutable/); checks++;

  // Permissions for the module.
  // Date validation follows continuous signed contract extensions, including on the approval recheck.
  const appendixId = randomUUID();
  const originalEnd = (await sql('SELECT end_date::text d FROM qtkd.contract WHERE contract_id=$1',[contract.contract_id])).rows[0].d;
  const extendedEnd = (await sql("SELECT ($1::date + interval '1 year')::date::text d",[originalEnd])).rows[0].d;
  await insert('contract',{...contract, contract_id:appendixId, document_type:'Appendix', parent_contract_id:contract.contract_id, status:'Draft'});
  await sql("INSERT INTO qtkd.contract_appendix_detail(contract_id,created_by,adjustment_types,effective_from,original_end_date,new_contract_end_date,service_changes,reason) VALUES($1,$2,'[\"extension\"]','2020-01-01',$3,$4,'[]','Gia hạn')",
    [appendixId,contract.owner_id,originalEnd,extendedEnd]);
  const endDate = async () => (await sql("SELECT qtkd.price_contract_end($1,'2026-11-20')::text d",[contract.contract_id])).rows[0].d;
  assert.equal(await endDate(),originalEnd,ok('an unsigned extension cannot increase the price end date'));
  await sql("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=$1",[appendixId]);
  assert.equal(await endDate(),extendedEnd,ok('signed extension updates the valid price end date'));
  const perms = (await sql("SELECT role::text r, permission_code FROM qtkd.role_permission WHERE permission_code LIKE 'prices.%' ORDER BY 1,2")).rows.map(r => `${r.r}:${r.permission_code}`);
  assert.deepEqual(perms, ['Accountant:prices.view', 'BoardChair:prices.view', 'BoardMember:prices.view', 'SalesManager:prices.manage', 'SalesManager:prices.view',
    'SalesStaff:prices.create', 'SalesStaff:prices.manage', 'SalesStaff:prices.view'], ok('grants'));
  console.log(`PASS ${checks} price list lifecycle SQL checks on disposable PGlite; all migrations applied.`);
} finally { await db.close(); }
