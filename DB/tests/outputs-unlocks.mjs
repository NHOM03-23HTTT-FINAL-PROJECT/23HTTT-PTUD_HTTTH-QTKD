import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

export async function verifyOutputUnlocks({
  db, request, payload, login, insertFixture, tables, ids, staff, manager, accountant, sales, nativePort,
  period, manual, areaLine, areaSource, revisionPath, revision,
}) {
  const periodPath = `/outputs/periods/${period}`;
  const queue = '/outputs/unlock-requests';
  const board = await login(ids.boardMember);
  const chair = await login(ids.boardChair);
  const preview = await request(periodPath + '/unlock-preview', manager, 200);
  const original = preview.baseVersion;
  const originalQuantity = preview.lines.find(line => line.id === manual).quantity;
  const draftPath = `/drafts/${encodeURIComponent(`output-unlock:${period}`)}`;
  const draft = await request(draftPath, manager, 200, { baseVersion: original.revision, values: { reason: 'Nháp riêng' } }, 'PUT');
  assert.equal((await request(draftPath, manager, 200)).draft.values.reason, 'Nháp riêng');
  await request(draftPath, board, 403);
  assert.equal((await request(draftPath, manager, 409, { version: draft.version - 1, values: { reason: 'Cũ' } }, 'PUT')).code, 'DRAFT_CHANGED');
  await request(periodPath + '/unlock-preview', staff, 403);
  await request(queue, sales, 403);
  await request(periodPath + '/history', sales, 403);

  const impactPath = periodPath + '/unlock-impact';
  const originalSelection = { baseVersionId: original.id, lineIds: [manual] };
  assert.deepEqual((await request(impactPath, manager, 200, originalSelection)).payments, []);
  const fixturePrice = tables.price_list[0];
  await db.exec("BEGIN; SET LOCAL qtkd.history_import = 'on'");
  try {
    await insertFixture('price_list', fixturePrice);
    await insertFixture('price_list_line', tables.price_list_line[0]);
    await db.exec('COMMIT');
  } catch (failure) {
    await db.exec('ROLLBACK');
    throw failure;
  }
  const paymentId = randomUUID();
  const fixturePayment = { ...tables.payment_statement[0], payment_statement_id: paymentId,
    billing_period: '2027-03', volume_period_id: period, created_at: new Date().toISOString() };
  await insertFixture('payment_statement', fixturePayment);
  await insertFixture('payment_statement_line', { ...tables.payment_statement_line[0],
    payment_statement_line_id: randomUUID(), payment_statement_id: paymentId, volume_line_id: manual });
  const payment = (await request(impactPath, manager, 200, originalSelection)).payments.find(p => p.id === paymentId);
  assert.equal(payment.versionId, original.id);
  assert.equal(payment.status, 'Issued');
  assert.deepEqual(payment.lineIds, [manual]);

  const importedPaymentId = randomUUID();
  await db.exec("BEGIN; SET LOCAL qtkd.history_import = 'on'");
  try {
    await insertFixture('payment_statement', {
      ...fixturePayment, payment_statement_id: importedPaymentId, status: 'Cancelled', is_locked: false, issued_at: null,
    });
    await db.exec('COMMIT');
  } catch (failure) {
    await db.exec('ROLLBACK');
    throw failure;
  }
  const unknown = await request(impactPath, manager, 200, originalSelection);
  assert.equal(unknown.hasUnknownVersion, true);
  assert.equal((await request(periodPath + '/unlock-requests', manager, 409, payload({
    ...originalSelection, impactToken: unknown.token, discrepancy: 'Sai lệch', reason: 'Cần sửa', basis: 'Biên bản',
    scope: 'Một dòng', impact: 'Còn tham chiếu chưa xác minh',
  }))).code, 'OUTPUT_UNLOCK_PAY_UNKNOWN');
  await db.query('UPDATE qtkd.payment_statement SET volume_period_version_id=$1 WHERE payment_statement_id=$2', [original.id, importedPaymentId]);

  const makeForm = async (lineId, base = original.id) => {
    const selection = { baseVersionId: base, lineIds: [lineId] };
    const impact = await request(periodPath + '/unlock-impact', manager, 200, selection);
    assert.equal(impact.hasUnknownVersion, false);
    return { ...selection, impactToken: impact.token, discrepancy: 'Sai số lượng đối chiếu', reason: 'Sửa sai lệch',
      basis: 'Biên bản đối chiếu', scope: 'Điều chỉnh số lượng', impact: 'Đã kiểm tra các bảng liên quan' };
  };
  const submit = (body, expected = 200) => request(periodPath + '/unlock-requests', manager, expected, payload(body));
  const firstForm = await makeForm(manual);
  assert.equal((await submit({ ...firstForm, reason: '' }, 422)).code, 'OUTPUT_UNLOCK_FIELDS');
  assert.equal((await submit({ ...firstForm, impactToken: 'old' }, 409)).code, 'OUTPUT_UNLOCK_IMPACT_CHANGED');

  let submitted, areaRequest;
  if (nativePort) {
    const areaForm = await makeForm(areaLine);
    const [responses, independent] = await Promise.all([
      Promise.all([submit(firstForm, [200, 409]), submit(firstForm, [200, 409])]),
      submit(areaForm),
    ]);
    assert.equal(responses.filter(r => r.code === 'OUTPUT_UNLOCK_OVERLAP').length, 1);
    submitted = responses.find(r => r.request);
    areaRequest = independent;
  } else {
    submitted = await submit(firstForm);
    assert.equal((await submit(firstForm, 409)).code, 'OUTPUT_UNLOCK_OVERLAP');
    areaRequest = await submit(await makeForm(areaLine));
  }
  assert.equal(submitted.request.status, 'Pending');
  assert.equal((await request(draftPath, manager, 200)).draft, null);
  const first = `${queue}/${submitted.request.id}`;
  assert.match(submitted.request.code, /^MK-\d{4}-\d{6}$/);
  assert.match(areaRequest.request.code, /^MK-\d{4}-\d{6}$/);
  assert.notEqual(submitted.request.code, areaRequest.request.code);
  const second = `${queue}/${areaRequest.request.id}`;
  assert.equal((await request(periodPath, manager, 200)).period.status, 'Locked');
  await request(first + '/files/' + submitted.evidence[0].id, board, 200);
  await request(first + '/files/' + submitted.evidence[0].id, staff, 403);
  assert.equal((await request(first + '/open', manager, 409, {})).code, 'OUTPUT_UNLOCK_NOT_APPROVED');
  await request(first + '/decision', manager, 403, { approve: true, note: 'Đồng ý' });
  await request(first + '/decision', board, 422, { approve: false, note: '' });

  await db.exec(`
    CREATE FUNCTION qtkd.test_unlock_rollback() RETURNS trigger LANGUAGE plpgsql AS $$
    BEGIN IF NEW.action = 'OUTPUT_UNLOCK_APPROVED' THEN RAISE EXCEPTION 'test decision failure'; END IF; RETURN NEW; END $$;
    CREATE TRIGGER test_unlock_rollback BEFORE INSERT ON qtkd.audit_log FOR EACH ROW EXECUTE FUNCTION qtkd.test_unlock_rollback();
  `);
  try {
    await request(first + '/decision', board, [400, 500], { approve: true, note: 'Đồng ý' });
    assert.equal((await request(first, board, 200)).request.status, 'Pending');
  } finally {
    await db.exec('DROP TRIGGER test_unlock_rollback ON qtkd.audit_log; DROP FUNCTION qtkd.test_unlock_rollback();');
  }
  if (nativePort) {
    const responses = await Promise.all([board, chair].map(actor => request(first + '/decision', actor, 200, { approve: true, note: 'Đồng ý' })));
    assert.equal(responses[0].request.decidedBy, responses[1].request.decidedBy);
    assert.equal(responses[0].request.decidedAt, responses[1].request.decidedAt);
  } else {
    await request(first + '/decision', board, 200, { approve: true, note: 'Đồng ý' });
  }
  await request(second + '/decision', chair, 200, { approve: true, note: 'Đồng ý' });
  assert.equal((await request(periodPath, manager, 200)).period.status, 'Locked');
  if (nativePort) {
    const results = await Promise.all([first, second].map(path => request(path + '/open', manager, [200, 409], {})));
    assert.equal(results.filter(r => r.code === 'OUTPUT_UNLOCK_BUSY').length, 1);
    if (results[1].request) {
      const status = await request(second + '/relock-preview', manager, 200);
      const version = await request(second + '/relock', manager, 200, { revision: status.revision });
      assert(version.id);
      const renewed = await submit(await makeForm(manual, version.id));
      return continueWith(`${queue}/${renewed.request.id}`, version, false);
    }
  } else await request(first + '/open', manager, 200, {});
  return continueWith(first, original, true);

  async function continueWith(target, base, checkSecond) {
    const requestCode = (await request(target, manager, 200)).request.code;
    if (!checkSecond) {
      await request(target + '/decision', board, 200, { approve: true, note: 'Theo căn cứ mới' });
      await request(target + '/open', manager, 200, {});
    } else assert.equal((await request(second + '/open', manager, 409, {})).code, 'OUTPUT_UNLOCK_BUSY');
    assert.equal((await request(periodPath, accountant, 200)).period.status, 'Adjusting');
    assert.equal((await request(revisionPath, manager, 403, payload({ ...revision, revision: 2 }))).code, 'OUTPUT_UNLOCK_OUTSIDE_SCOPE');
    const oldPreview = await request(target + '/relock-preview', manager, 200);
    const current = await request(`/outputs/${manual}`, staff, 200);
    const holdPath = `/outputs/${manual}/reconciliation`;
    await request(holdPath, staff, 200, { reason: 'Đối chiếu chứng từ', reportedBy: 'Ca vận hành' });
    assert.equal((await request(holdPath, staff, 409, { reason: 'Trùng', reportedBy: 'Ca vận hành' })).code, 'OUTPUT_HOLD_EXISTS');
    assert.equal((await request(target + '/relock', manager, 409, { revision: oldPreview.revision })).code, 'OUTPUT_RELOCK_STALE');
    const blocked = await request(target + '/relock-preview', manager, 200);
    assert(blocked.blockers.some(x => x.reason === 'RECONCILIATION_OPEN'));
    await request(target + '/relock', manager, 409, { revision: blocked.revision });
    const adjusted = await request(`/outputs/${manual}/adjust`, staff, 200, payload({
      serviceId: current.serviceId, areaId: current.areaId, quantity: originalQuantity + 7, unit: current.unit,
      performedAt: current.performedAt, version: current.version, reason: 'Đối chiếu lại có biên bản',
    }));
    await request(holdPath + '/close', manager, 200, { adjusted: true, conclusion: 'Đã sửa', basis: 'Biên bản' });
    const ready = await request(target + '/relock-preview', manager, 200);
    assert.deepEqual(ready.blockers, []);
    await db.exec(`
      CREATE FUNCTION qtkd.test_relock_rollback() RETURNS trigger LANGUAGE plpgsql AS $$
      BEGIN IF NEW.action = 'OUTPUT_RELOCKED' THEN RAISE EXCEPTION 'test relock failure'; END IF; RETURN NEW; END $$;
      CREATE TRIGGER test_relock_rollback BEFORE INSERT ON qtkd.audit_log FOR EACH ROW EXECUTE FUNCTION qtkd.test_relock_rollback();
    `);
    try {
      await request(target + '/relock', manager, [400, 500], { revision: ready.revision });
      assert.equal((await request(target, manager, 200)).request.status, 'Adjusting');
      assert.equal((await request(periodPath + '/history', manager, 200)).latestVersionId, base.id);
    } finally {
      await db.exec('DROP TRIGGER test_relock_rollback ON qtkd.audit_log; DROP FUNCTION qtkd.test_relock_rollback();');
    }
    const locked = await request(target + '/relock', manager, 200, { revision: ready.revision });
    assert.notEqual(locked.id, base.id);
    assert.equal((await request(target + '/relock', manager, 200, { revision: ready.revision })).id, locked.id);
    if (checkSecond) assert.equal((await request(second, manager, 200)).request.status, 'Stale');
    const history = periodPath + '/history/detail?line=' + manual + '&version=';
    const historical = await request(history + base.id, accountant, 200);
    assert.equal(historical.lines[0].quantity, originalQuantity);
    const latest = await request(history + locked.id, manager, 200);
    assert.equal(latest.lines[0].quantity, adjusted.quantity);
    assert(latest.changes.some(item => item.unlockId === target.split('/').at(-1)));
    const used = await request(history + original.id, accountant, 200);
    assert.equal(used.payments.find(p => p.id === paymentId).versionId, original.id);
    assert.equal((await request(history + locked.id, accountant, 200)).payments.length, 0);
    assert.equal((await request(history + original.id, manager, 200)).paymentsRestricted, true);
    await assert.rejects(db.query('UPDATE qtkd.payment_statement SET volume_period_version_id=$1 WHERE payment_statement_id=$2',
      [locked.id, paymentId]), /reference is immutable/);
    const recentFile = latest.lines[0].files.at(-1).id;
    await request(`${periodPath}/history/${locked.id}/lines/${manual}/files/${recentFile}`, accountant, 200);
    await request(`${periodPath}/history/${original.id}/lines/${manual}/files/${recentFile}`, accountant, 404);
    await request(periodPath + '/history?line=' + areaSource, manager, 404);
    await request(history + locked.id, sales, 403);

    const recheck = await submit(await makeForm(areaLine, locked.id));
    const path = `${queue}/${recheck.request.id}`;
    await request(path + '/decision', board, 200, { approve: false, note: 'Cần chứng từ khác' });
    assert.equal((await request(path, manager, 200)).request.status, 'Rejected');
    assert.equal((await request(target, manager, 200)).request.code, requestCode);
    await request(path + '/open', manager, 409, {});
    const third = await submit(await makeForm(areaLine, locked.id));
    const are = `${queue}/${third.request.id}`;
    await request(are + '/decision', board, 200, { approve: true, note: 'Căn cứ hợp lệ' });
    await request(are + '/open', manager, 200, {});
    await request(revisionPath, manager, 200, payload({ ...revision, revision: 2, quantity: 91 }));
    const pending = await request(are + '/relock-preview', manager, 200);
    assert(pending.blockers.some(x => x.lineId === areaLine && x.reason === 'AREA_RECHECK_PENDING'));
    await request('/outputs/area-sources/' + areaSource + '/revise', staff, 200, {
      revision: 3, outputVersion: latest.lines.find(l => l.id === areaLine)?.version ?? 2,
    });
    const settled = await request(are + '/relock-preview', manager, 200);
    await request(are + '/relock', manager, 200, { revision: settled.revision });
    console.log('PASS OUT Sprint 3 API: draft, scope, decision, reopen, ARE-05, holds, rollback, relock retry and immutable history.');
  }
}
