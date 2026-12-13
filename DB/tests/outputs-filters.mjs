import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

// All fixtures live only in the disposable database owned by outputs-api.mjs.
export async function verifyOutputFilters({ db, ids, tables, signing, insertFixture, request, payload, entry, staff, manager, accountant, sales, password }) {
  const catalog = await request('/outputs/entry-options', staff, 200);
  assert(catalog.contracts.some(c => c.id === ids.contract && c.signedAt));
  assert(!catalog.contracts.some(c => c.id === ids.submittedContract));
  assert.deepEqual(catalog.services, []);
  await request('/outputs/entry-options', manager, 403);
  await request('/outputs/entry-options', accountant, 403);
  await request('/outputs/filter-options', sales, 403);
  await request('/outputs/filter-options?from=9999-01-01', staff, 422);
  await request('/outputs/filter-options?from=2027-02-03&to=2027-02-01', staff, 422);
  const inputPath = (contract, at) => '/outputs/entry-options?' + new URLSearchParams({ contractId: contract, performedAt: at });
  const early = await request(inputPath(ids.contract, '2026-11-06T09:29:59+07:00'), staff, 200);
  assert.equal(early.error, 'OUTPUT_BEFORE_CONTRACT_SIGNING');
  assert.deepEqual(early.pairs, []);
  assert.equal((await request(inputPath(ids.contract, '2026-11-06T09:30:00+07:00'), staff, 200)).error, 'OUTPUT_LOCKED');
  const input = await request(inputPath(ids.contract, '2027-02-01T00:00:00+07:00'), staff, 200);
  assert.equal(input.error, null);
  assert(input.pairs.some(p => p.serviceId === ids.lifting && p.areaId === ids.block));
  assert(!input.areas.some(a => a.id === ids.warehouse));

  const customerId = randomUUID();
  await insertFixture('customer', { ...tables.customer.find(c => c.customer_id === ids.customer),
    customer_id: customerId, customer_name: 'Khách hàng kiểm thử bộ lọc', tax_code: '0987654321' });
  const baseContract = tables.contract.find(c => c.contract_id === ids.contract);
  const baseItem = tables.contract_item.find(i => i.contract_id === ids.contract);
  const signedFile = tables.attachment.find(a => a.attachment_id === signing.signed_file_id);
  async function signedContract(customer, service, area, code, contractOverrides = {}) {
    const id = randomUUID(), fileId = randomUUID();
    await insertFixture('contract', { ...baseContract, contract_id: id, contract_code: code, customer_id: customer, ...contractOverrides });
    await insertFixture('contract_item', { ...baseItem, contract_item_id: randomUUID(), contract_id: id, service_id: service, area_id: area });
    await insertFixture('attachment', { ...signedFile, attachment_id: fileId, contract_id: id });
    await insertFixture('signing_session', { ...signing, signing_session_id: randomUUID(), provider_session_id: randomUUID(),
      contract_id: id, signed_file_id: fileId });
    return id;
  }
  const contractId = await signedContract(customerId, ids.storage, ids.block, 'HD-FILTER-STORAGE');
  const otherContract = await signedContract(customerId, ids.lifting, ids.block, 'HD-FILTER-LIFTING');
  const hiddenContract = await signedContract(ids.customer, ids.storage, ids.warehouse, 'HD-FILTER-OTHER-STAFF');
  async function capture(contract, token, lines) {
    return (await request('/outputs', token, 201, payload({ contractId: contract, billingPeriod: '2027-02', lines }, lines.length))).items;
  }
  await capture(ids.contract, staff, [entry('FILTER-ORIGINAL', { performedAt: '2027-02-01T12:00:00+07:00' })]);
  await capture(otherContract, staff, [entry('FILTER-OTHER-CONTRACT', { performedAt: '2027-02-01T13:00:00+07:00' })]);
  const lines = Array.from({ length: 25 }, (_, i) => entry(`FILTER-STORAGE-${i}`, { serviceId: ids.storage, unit: 'TEU-ngày', quantity: 1,
    performedAt: i === 0 ? '2027-02-01T23:59:59+07:00' : `2027-02-02T00:00:${String(i).padStart(2, '0')}+07:00` }));
  await capture(contractId, staff, lines.slice(0, 20));
  const tail = await capture(contractId, staff, lines.slice(20));

  // A peer in the same department is assigned a different area: visible to the manager, not this staff member.
  const peerId = randomUUID();
  const peer = (await db.query('SELECT to_jsonb(u) AS row FROM qtkd.user_account u WHERE user_account_id=$1', [ids.operationsStaff])).rows[0].row;
  await insertFixture('user_account', { ...peer, user_account_id: peerId, username: 'outputs-filter-peer', company_email: 'outputs-filter-peer@example.invalid' });
  await insertFixture('area_assignment', { area_assignment_id: randomUUID(), area_id: ids.warehouse,
    user_account_id: peerId, from_date: '2026-10-01T00:00:00Z' });
  const peerToken = (await request('/auth/login', null, 200, { identifier: 'outputs-filter-peer', password })).accessToken;
  await capture(hiddenContract, peerToken, [entry('FILTER-PEER', { serviceId: ids.storage, areaId: ids.warehouse, unit: 'TEU-ngày', performedAt: '2027-02-02T09:00:00+07:00' })]);
  await request(inputPath(hiddenContract, '2027-02-02T09:00:00+07:00'), staff, 404);
  const base = new URLSearchParams({ from: '2027-02-01', to: '2027-02-28' });
  const choices = await request('/outputs/filter-options?' + base, staff, 200);
  assert(choices.customers.some(c => c.id === customerId));
  assert(choices.customers.some(c => c.id === ids.customer));
  assert(!choices.contracts.some(c => c.id === hiddenContract));
  const preparations = await request('/outputs/periods?includePreparation=true', staff, 200);
  assert(!preparations.some(p => p.contractId === hiddenContract));
  assert(preparations.some(p => p.contractId === contractId && p.customerId === customerId));
  const managerChoices = await request('/outputs/filter-options?' + base, manager, 200);
  assert(managerChoices.contracts.some(c => c.id === hiddenContract));
  assert(managerChoices.areas.some(a => a.id === ids.warehouse));
  assert(!choices.areas.some(a => a.id === ids.warehouse));
  const accountChoices = await request('/outputs/filter-options?' + base, accountant, 200);
  assert.deepEqual(accountChoices.customers, []);
  assert.deepEqual(accountChoices.statuses, []);
  base.set('customerId', customerId);
  const byCustomer = await request('/outputs/filter-options?' + base, staff, 200);
  assert.deepEqual(byCustomer.contracts.map(c => c.id).sort(), [contractId, otherContract].sort());
  assert.deepEqual(byCustomer.services.map(s => s.id).sort(), [ids.storage, ids.lifting].sort());
  base.set('contractId', contractId);
  const narrowed = await request('/outputs/filter-options?' + base, staff, 200);
  assert.deepEqual(narrowed.services.map(s => s.id), [ids.storage]);
  assert.deepEqual(narrowed.areas.map(a => a.id), [ids.block]);
  assert.deepEqual(narrowed.statuses, ['Open']);
  const first = await request('/outputs?' + base, staff, 200);
  const second = await request('/outputs?' + base + '&page=2', staff, 200);
  assert.equal(first.total, 25);
  const third = await request('/outputs?' + base + '&page=3', staff, 200);
  assert.deepEqual([first, second, third].map(page => page.items.length), [10, 10, 5]);
  assert.equal(new Set([first, second, third].flatMap(page => page.items.map(x => x.id))).size, first.total);
  assert(first.items.every(x => x.files[0]?.name === 'evidence-0.pdf' || x.files[0]?.name.startsWith('evidence-')));
  assert.equal(first.items[0].contractId, contractId);
  base.set('from', '2027-02-02'); base.set('to', '2027-02-02');
  assert.equal((await request('/outputs?' + base, staff, 200)).total, 24);
  base.set('from', '2027-02-01'); base.set('to', '2027-02-01');
  assert.equal((await request('/outputs?' + base, staff, 200)).total, 1);
  base.set('from', '2028-01-01'); base.set('to', '2028-01-31');
  const empty = await request('/outputs/filter-options?' + base, staff, 200);
  assert.deepEqual(empty.customers, []); assert.deepEqual(empty.contracts, []); assert.deepEqual(empty.services, []); assert.deepEqual(empty.areas, []); assert.deepEqual(empty.statuses, []);
  const changedContract = await request(`/outputs/${tail[0].id}/entry-options?contractId=${ids.contract}`, staff, 422);
  assert.equal(changedContract.code, 'OUTPUT_INVALID');
  const editOptions = await request(`/outputs/${tail[0].id}/entry-options?performedAt=${encodeURIComponent('2027-02-02T00:00:00+07:00')}`, staff, 200);
  assert.equal(editOptions.contractId, contractId);
  assert.deepEqual(editOptions.services.map(s => s.id), [ids.storage]);
  await request(`/outputs/${tail[0].id}/entry-options`, manager, 403);

  // Signed service additions/removals apply only inside their inclusive date windows.
  const codes = (await db.query('SELECT service_id,service_code FROM qtkd.service')).rows;
  const blockCode = (await db.query('SELECT area_code FROM qtkd.area WHERE area_id=$1', [ids.block])).rows[0].area_code;
  async function appendix(operation, serviceId, date) {
    const id = randomUUID();
    await insertFixture('contract', { ...baseContract, contract_id: id, document_type: 'Appendix', parent_contract_id: contractId,
      contract_code: 'PL-FILTER-' + operation, customer_id: customerId, status: 'Draft' });
    await insertFixture('contract_appendix_detail', { contract_id: id, created_by: ids.operationsStaff, adjustment_types: ['service'],
      effective_from: date, applicable_until: '2027-02-05', service_changes: [{ operation,
        serviceCode: codes.find(s => s.service_id === serviceId).service_code, areaCode: blockCode }], reason: 'Fixture kiểm tra phạm vi' });
    await db.query("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=$1", [id]);
  }
  await appendix('add', ids.lifting, '2027-02-03');
  await appendix('remove', ids.storage, '2027-02-04');
  const before = await request(inputPath(contractId, '2027-02-02T12:00:00+07:00'), staff, 200);
  const during = await request(inputPath(contractId, '2027-02-04T12:00:00+07:00'), staff, 200);
  const restored = await request(inputPath(contractId, '2027-02-06T12:00:00+07:00'), staff, 200);
  assert.deepEqual(before.services.map(s => s.id), [ids.storage]);
  assert.deepEqual(during.services.map(s => s.id), [ids.lifting]);
  assert.deepEqual(restored.services.map(s => s.id), [ids.storage]);
  const wrongService = { contractId, billingPeriod: '2027-02', lines: [entry('FILTER-REMOVED', { serviceId: ids.storage, unit: 'TEU-ngày', performedAt: '2027-02-04T12:00:00+07:00' })] };
  assert.equal((await request('/outputs', staff, 422, payload(wrongService))).code, 'OUTPUT_OUTSIDE_SERVICE');
  assert((await request('/outputs', staff, 200)).items.length <= 10);

  // Paging & filtering on /outputs/periods?paged=true (20 periods/page): 21-period contract (20 + 1) & 45-period total (20 + 20 + 5).
  const pagingContract = await signedContract(customerId, ids.storage, ids.block, 'HD-PAGING-21', { end_date: '2029-12-31' });
  const pagingOther = await signedContract(customerId, ids.lifting, ids.block, 'HD-PAGING-24', { end_date: '2029-12-31' });
  for (let m = 1; m <= 21; m++) {
    const ym = `${2027 + Math.floor((m - 1) / 12)}-${String(((m - 1) % 12) + 1).padStart(2, '0')}`;
    await request('/outputs', staff, 201, payload({ contractId: pagingContract, billingPeriod: ym, lines: [entry(`P21-${m}`, { serviceId: ids.storage, unit: 'TEU-ngày', performedAt: `${ym}-05T10:00:00+07:00` })] }));
  }
  for (let m = 1; m <= 24; m++) {
    const ym = `${2027 + Math.floor((m - 1) / 12)}-${String(((m - 1) % 12) + 1).padStart(2, '0')}`;
    await request('/outputs', staff, 201, payload({ contractId: pagingOther, billingPeriod: ym, lines: [entry(`P24-${m}`, { serviceId: ids.lifting, performedAt: `${ym}-05T10:00:00+07:00` })] }));
  }
  const p21_1 = await request(`/outputs/periods?paged=true&includePreparation=true&contractIds=${pagingContract}&page=1`, staff, 200);
  const p21_2 = await request(`/outputs/periods?paged=true&includePreparation=true&contractIds=${pagingContract}&page=2`, staff, 200);
  assert.equal(p21_1.total, 21); assert.equal(p21_1.totalContracts, 1); assert.equal(p21_1.pageSize, 20);
  assert.equal(p21_1.items.length, 20); assert.equal(p21_2.items.length, 1);
  assert.equal(p21_1.items[0].contractTotalPeriods, 21);

  const p45_1 = await request(`/outputs/periods?paged=true&includePreparation=true&contractIds=${pagingContract}&contractIds=${pagingOther}&page=1`, staff, 200);
  const p45_2 = await request(`/outputs/periods?paged=true&includePreparation=true&contractIds=${pagingContract}&contractIds=${pagingOther}&page=2`, staff, 200);
  const p45_3 = await request(`/outputs/periods?paged=true&includePreparation=true&contractIds=${pagingContract}&contractIds=${pagingOther}&page=3`, staff, 200);
  assert.equal(p45_1.total, 45);
  assert.deepEqual([p45_1.items.length, p45_2.items.length, p45_3.items.length], [20, 20, 5]);
  assert.equal(new Set([p45_1, p45_2, p45_3].flatMap(x => x.items.map(i => i.id))).size, 45);

  const searchByCustomer = await request('/outputs/periods?paged=true&includePreparation=true&search=' + encodeURIComponent('Khách hàng kiểm thử bộ lọc'), staff, 200);
  assert(searchByCustomer.total >= 45);
  const mgrPage = await request('/outputs/periods?paged=true&status=Confirmed&page=1', manager, 200);
  assert.equal(mgrPage.pageSize, 20);

  // Concurrent submit by 2 different staff members on the same period: exactly 1 succeeds (200), 1 gets 409, and manager receives 1 notification.
  const peerSameAreaId = randomUUID();
  await insertFixture('user_account', { ...peer, user_account_id: peerSameAreaId, username: 'outputs-filter-peer-same-area', company_email: 'outputs-filter-peer-same-area@example.invalid' });
  await insertFixture('area_assignment', { area_assignment_id: randomUUID(), area_id: ids.block,
    user_account_id: peerSameAreaId, from_date: '2026-10-01T00:00:00Z' });
  const peerSameAreaToken = (await request('/auth/login', null, 200, { identifier: 'outputs-filter-peer-same-area', password })).accessToken;

  const targetPeriod = p21_1.items[0];
  const [subA, subB] = await Promise.all([
    request(`/outputs/periods/${targetPeriod.id}/submit`, staff, [200, 409], { revision: targetPeriod.revision }),
    request(`/outputs/periods/${targetPeriod.id}/submit`, peerSameAreaToken, [200, 409], { revision: targetPeriod.revision }),
  ]);
  const statuses = [subA?.period ? 200 : 409, subB?.period ? 200 : 409].sort((a, b) => a - b);
  assert.deepEqual(statuses, [200, 409]);
  const staleRes = subA?.period ? subB : subA;
  assert.equal(staleRes.code, 'OUTPUT_STALE');
  const periodRow = (await db.query('SELECT status::text AS status FROM qtkd.volume_period WHERE volume_period_id=$1', [targetPeriod.id])).rows[0];
  assert.equal(periodRow.status, 'Confirmed');
  const notifCount = (await db.query("SELECT COUNT(*)::int AS c FROM qtkd.notification WHERE record_id=$1 AND recipient_id=$2 AND source_event_key LIKE '%:submit'", [targetPeriod.id, ids.operationsManager])).rows[0].c;
  assert.equal(notifCount, 1);

  console.log('PASS dependent options: scope, customers/contracts, all pages, UTC+7 boundaries, edit context, signed appendix windows and write parity.');
  return { customerId, contractId, otherContract, hiddenContract, editLineId: tail[0].id };
}
