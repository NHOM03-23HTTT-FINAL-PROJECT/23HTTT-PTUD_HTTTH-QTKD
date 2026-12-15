import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

export async function verifyOutputUnlocks({
  db, request, payload, login, insertFixture, insertPaymentStatementFixture, tables, ids, staff, manager, accountant, sales, nativePort,
  period, manual, areaLine, areaSource, revisionPath, revision,
}) {
  const periodPath = `/outputs/periods/${period}`;
  const queue = '/outputs/unlock-requests';
  const board = await login(ids.boardMember);
  const chair = await login(ids.boardChair);
  const headAccountant = await login(ids.accountingReviewer);
  const preview = await request(periodPath + '/unlock-preview', manager, 200);
  const original = preview.baseVersion;
  async function assertSnapshot(version) {
    const stored = (await db.query('SELECT snapshot FROM qtkd.volume_period_version WHERE volume_period_version_id=$1', [version.id])).rows[0].snapshot;
    assert(stored.lines.length > 0);
    for (const line of stored.lines) {
      assert.equal(line.periodStatus, 'Locked');
      assert.equal(line.lockedRevision, version.revision);
    }
  }
  async function staleRecipients(id) {
    return (await db.query('SELECT recipient_id AS id FROM qtkd.notification WHERE source_event_key=$1 ORDER BY recipient_id',
      ['outputs:unlock:' + id.replaceAll('-', '') + ':stale'])).rows.map(row => row.id);
  }
  await assertSnapshot(original);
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
  let paymentSeq = 200;
  const nextPaymentCode = () => `BTT-2027-${++paymentSeq}`;
  const paymentId = await insertPaymentStatementFixture({
    code: nextPaymentCode(),
    billingPeriod: '2027-03',
    volumePeriodId: period,
    volumeLineId: manual,
    createdBy: ids.accountant,
    status: 'Issued',
  });
  const payment = (await request(impactPath, manager, 200, originalSelection)).payments.find(p => p.id === paymentId);
  assert.equal(payment.versionId, original.id);
  assert.equal(payment.status, 'Issued');
  assert.deepEqual(payment.lineIds, [manual]);

  // Verify Chief Accountant (headAccountant) receives initial :lock notification and can read locked period/line
  const initialLockRecipients = (await db.query(
    "SELECT recipient_id AS id FROM qtkd.notification WHERE record_type='VolumePeriod' AND record_id=$1 AND source_event_key LIKE '%:lock' ORDER BY recipient_id",
    [period],
  )).rows.map(row => row.id);
  assert(initialLockRecipients.includes(ids.accountant));
  assert(initialLockRecipients.includes(ids.accountingReviewer));
  assert.equal((await request(`/outputs/${manual}`, headAccountant, 200)).quantity, originalQuantity);
  assert.equal((await request(periodPath, headAccountant, 200)).period.status, 'Locked');
  await request(periodPath + '/unlock-preview', headAccountant, 403);
  await request(queue, headAccountant, 403);

  const importedPaymentId = randomUUID();
  await db.exec("BEGIN; SET LOCAL qtkd.history_import = 'on'");
  try {
    await insertFixture('payment_statement', {
      ...tables.payment_statement[0],
      payment_statement_id: importedPaymentId,
      payment_statement_code: nextPaymentCode(),
      billing_period: '2027-03',
      volume_period_id: period,
      created_at: new Date().toISOString(),
      status: 'Draft',
      is_locked: false,
      issued_at: null,
      issued_by: null,
      issued_file_id: null,
      issued_file_sha256: null,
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
  await assert.rejects(
    db.query('UPDATE qtkd.payment_statement SET volume_period_version_id=$1 WHERE payment_statement_id=$2', [randomUUID(), importedPaymentId]),
    /reference is immutable/,
  );
  await db.query("UPDATE qtkd.payment_statement SET status='Cancelled' WHERE payment_statement_id=$1", [importedPaymentId]);
  await verifyHistoryPaymentScope();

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
  let first = `${queue}/${submitted.request.id}`;
  assert.match(submitted.request.code, /^MK-\d{4}-\d{6}$/);
  assert.match(areaRequest.request.code, /^MK-\d{4}-\d{6}$/);
  assert.notEqual(submitted.request.code, areaRequest.request.code);
  const second = `${queue}/${areaRequest.request.id}`;
  const pendingQueue = await request(queue + '?status=Pending&period=' + period, board, 200);
  assert.deepEqual(pendingQueue.map(item => item.id).sort(), [submitted.request.id, areaRequest.request.id].sort());
  const queued = pendingQueue.find(item => item.id === submitted.request.id).queue;
  assert.equal(queued.lineCount, 1);
  assert.equal(queued.scope, firstForm.scope);
  assert(queued.customer && queued.payments.some(p => p.id === paymentId && p.status === 'Issued'));
  await request(queue + '?status=Completed', board, 422);
  await request(queue + '?status=Pending', sales, 403);
  assert.equal((await request(periodPath, manager, 200)).period.status, 'Locked');
  await request(first + '/files/' + submitted.evidence[0].id, board, 200);
  await request(first + '/files/' + submitted.evidence[0].id, staff, 403);
  assert.equal((await request(first + '/open', manager, 409, {})).code, 'OUTPUT_UNLOCK_NOT_APPROVED');
  await request(first + '/decision', manager, 403, { approve: true, note: 'Đồng ý' });
  await request(first + '/decision', board, 422, { approve: false, note: '' });
  const decisionState = async () => ({
    request: (await request(first, board, 200)).request,
    notices: (await db.query('SELECT count(*)::int AS count FROM qtkd.notification WHERE record_id=$1', [period])).rows[0].count,
    audits: (await db.query('SELECT count(*)::int AS count FROM qtkd.audit_log WHERE entity_id=$1', [period])).rows[0].count,
  });
  const beforeInvalidDecision = await decisionState();
  for (const invalid of [{ note: 'Thiếu lựa chọn' }, { approve: null, note: 'Chưa quyết định' }]) {
    assert.equal((await request(first + '/decision', board, 422, invalid)).code, 'VALIDATION');
    assert.deepEqual(await decisionState(), beforeInvalidDecision);
  }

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
    const responses = await Promise.all([
      request(first + '/decision', board, [200, 409], { approve: true, note: 'Đồng ý' }),
      request(first + '/decision', chair, [200, 409], { approve: false, note: 'Thiếu chứng từ' }),
    ]);
    const winner = responses.find(item => item.request);
    assert.equal(responses.filter(item => item.code === 'OUTPUT_UNLOCK_ALREADY_DECIDED').length, 1);
    assert.deepEqual((await request(first, board, 200)).request, winner.request);
    const decisions = await db.query(`SELECT count(*)::int AS count FROM qtkd.audit_log
      WHERE action IN ('OUTPUT_UNLOCK_APPROVED', 'OUTPUT_UNLOCK_REJECTED') AND value_after->>'id' = $1`, [winner.request.id]);
    const notices = await db.query('SELECT count(*)::int AS count FROM qtkd.notification WHERE source_event_key=$1',
      ['outputs:unlock:' + winner.request.id.replaceAll('-', '') + ':decide']);
    assert.equal(decisions.rows[0].count, 1);
    assert.equal(notices.rows[0].count, 1);
    if (winner.request.status === 'Rejected') {
      const replacement = await submit(await makeForm(manual));
      first = `${queue}/${replacement.request.id}`;
      await request(first + '/decision', board, 200, { approve: true, note: 'Đồng ý hồ sơ bổ sung' });
    }
  } else {
    await request(first + '/decision', board, 200, { approve: true, note: 'Đồng ý' });
    assert.equal((await request(first + '/decision', chair, 409, { approve: false, note: 'Thiếu chứng từ' })).code,
      'OUTPUT_UNLOCK_ALREADY_DECIDED');
  }
  assert(!(await request(queue + '?status=Pending&period=' + period, board, 200)).some(item => first.endsWith(item.id)));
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
    const accountingPeriod = await request(periodPath, accountant, 200);
    assert.equal(accountingPeriod.period.status, 'Adjusting');
    assert.equal(accountingPeriod.snapshotVersionId, base.id);
    await request(`/outputs/${manual}`, accountant, 404);
    const snapshotLine = await request(periodPath + '/history/detail?line=' + manual + '&version=' + accountingPeriod.snapshotVersionId, accountant, 200);
    assert.equal(snapshotLine.lines[0].quantity, originalQuantity);
    // Chief Accountant also sees locked snapshot during Adjusting, cannot open live line or working data
    const chiefAdjustingPeriod = await request(periodPath, headAccountant, 200);
    assert.equal(chiefAdjustingPeriod.period.status, 'Adjusting');
    assert.equal(chiefAdjustingPeriod.snapshotVersionId, base.id);
    await request(`/outputs/${manual}`, headAccountant, 404);
    await request(periodPath + '/history/detail?line=' + manual, headAccountant, 403);
    const chiefBaseSnapshot = await request(periodPath + '/history/detail?line=' + manual + '&version=' + chiefAdjustingPeriod.snapshotVersionId, headAccountant, 200);
    assert.equal(chiefBaseSnapshot.lines[0].quantity, originalQuantity);
    const chiefBaseFiles = chiefBaseSnapshot.lines[0].files.map(file => file.id);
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
    // Snapshot immutability: after working quantity & evidence changed, Chief Accountant still sees original locked snapshot & files
    const chiefSnapshotAfterWorkingEdit = await request(periodPath + '/history/detail?line=' + manual + '&version=' + base.id, headAccountant, 200);
    assert.equal(chiefSnapshotAfterWorkingEdit.lines[0].quantity, originalQuantity);
    assert.deepEqual(chiefSnapshotAfterWorkingEdit.lines[0].files.map(file => file.id), chiefBaseFiles);
    const chiefPeriodAfterWorkingEdit = await request(periodPath, headAccountant, 200);
    assert.equal(chiefPeriodAfterWorkingEdit.lines.find(line => line.id === manual).quantity, originalQuantity);
    await request(`${periodPath}/history/${base.id}/lines/${manual}/files/${adjusted.files.at(-1).id}`, headAccountant, 404);
    await request(target + '/relock', headAccountant, 403, { revision: current.version });
    await request(target + '/open', headAccountant, 403, {});
    await request(target + '/decision', headAccountant, 403, { approve: true, note: 'KTT' });
    await request(periodPath + '/submit', headAccountant, 403, { revision: 1 });
    await request(periodPath + '/lock', headAccountant, 403, { revision: 1 });
    await request(`/outputs/${manual}/adjust`, headAccountant, 403, payload({
      serviceId: current.serviceId, areaId: current.areaId, quantity: originalQuantity + 8, unit: current.unit,
      performedAt: current.performedAt, version: adjusted.version, reason: 'KTT sửa',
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
      if (checkSecond) {
        assert.equal((await request(second, manager, 200)).request.status, 'Approved');
        assert.deepEqual(await staleRecipients(areaRequest.request.id), []);
      }
    } finally {
      await db.exec('DROP TRIGGER test_relock_rollback ON qtkd.audit_log; DROP FUNCTION qtkd.test_relock_rollback();');
    }
    const locked = await request(target + '/relock', manager, 200, { revision: ready.revision });
    await assertSnapshot(locked);
    assert.notEqual(locked.id, base.id);
    assert.equal((await request(target + '/relock', manager, 200, { revision: ready.revision })).id, locked.id);
    // Verify relock notifications: exact recipients include all active Accountant & Chief Accountant users with outputs.view, exact source_event_key, no duplicate on retry
    const expectedAccountingRecipients = tables.user_account
      .filter(u => (u.role === 'Accountant' || u.role === 'AccountingManager') && u.status === 'Active')
      .map(u => u.user_account_id)
      .sort();
    const relockEventKey = 'outputs:unlock:' + target.split('/').at(-1).replaceAll('-', '') + ':relock';
    const relockNotices = (await db.query(
      'SELECT recipient_id AS id, count(*)::int AS count FROM qtkd.notification WHERE record_type=\'VolumePeriod\' AND record_id=$1 AND source_event_key=$2 GROUP BY recipient_id ORDER BY recipient_id',
      [period, relockEventKey],
    )).rows;
    assert(expectedAccountingRecipients.includes(ids.accountant));
    assert(expectedAccountingRecipients.includes(ids.accountingReviewer));
    assert.deepEqual(relockNotices.map(row => row.id), expectedAccountingRecipients);
    assert(relockNotices.every(row => row.count === 1));
    if (checkSecond) {
      const stale = (await request(second, manager, 200)).request;
      assert.equal(stale.status, 'Stale');
      assert(stale.decidedAt);
      assert.equal(stale.decisionNote, 'Đồng ý');
      assert.deepEqual(await staleRecipients(areaRequest.request.id), [ids.operationsManager, ids.boardChair].sort());
    }
    const managerIndex = await request(periodPath + '/history?line=' + manual, manager, 200);
    assert.equal(managerIndex.versions.find(item => item.id === locked.id).relockRequestCode, requestCode);
    const accountingIndex = await request(periodPath + '/history?line=' + manual, accountant, 200);
    assert.equal(accountingIndex.versions.find(item => item.id === locked.id).isRelock, true);
    assert.equal(accountingIndex.versions.find(item => item.id === locked.id).relockRequestCode, undefined);
    assert.equal(accountingIndex.versions.find(item => item.id === original.id).isRelock, false);
    const chiefIndex = await request(periodPath + '/history?line=' + manual, headAccountant, 200);
    assert.equal(chiefIndex.versions.find(item => item.id === locked.id).isRelock, true);
    assert.equal(chiefIndex.versions.find(item => item.id === locked.id).relockRequestCode, undefined);
    assert.equal(chiefIndex.versions.find(item => item.id === original.id).isRelock, false);
    const history = periodPath + '/history/detail?line=' + manual + '&version=';
    const historical = await request(history + base.id, accountant, 200);
    assert.equal(historical.lines[0].quantity, originalQuantity);
    const chiefLatest = await request(history + locked.id, headAccountant, 200);
    assert.equal(chiefLatest.lines[0].quantity, adjusted.quantity);
    assert.equal(chiefLatest.requests.length, 0);
    assert.equal(chiefLatest.paymentsRestricted, false);
    const latest = await request(history + locked.id, manager, 200);
    assert.equal(latest.lines[0].quantity, adjusted.quantity);
    assert(latest.changes.some(item => item.unlockId === target.split('/').at(-1)));
    assert(latest.requests.every(item => !Object.hasOwn(item, 'queue')));
    const used = await request(history + original.id, accountant, 200);
    assert.equal(used.payments.find(p => p.id === paymentId).versionId, original.id);
    const oldPayment = await request(`${periodPath}/history/${original.id}/payments/${paymentId}?line=${manual}`, accountant, 200);
    assert(oldPayment.currentRevision > oldPayment.payment.revision);
    await request(`${periodPath}/history/${locked.id}/payments/${paymentId}?line=${manual}`, headAccountant, 404);
    assert.equal((await request(history + locked.id, accountant, 200)).payments.length, 0);
    assert.equal((await request(history + original.id, manager, 200)).paymentsRestricted, true);
    await assert.rejects(db.query('UPDATE qtkd.payment_statement SET volume_period_version_id=$1 WHERE payment_statement_id=$2',
      [locked.id, paymentId]), /Issued payment statement is immutable/);
    const recentFile = latest.lines[0].files.at(-1).id;
    await request(`${periodPath}/history/${locked.id}/lines/${manual}/files/${recentFile}`, accountant, 200);
    await request(`${periodPath}/history/${original.id}/lines/${manual}/files/${recentFile}`, accountant, 404);
    await request(`${periodPath}/history/${locked.id}/lines/${manual}/files/${recentFile}`, headAccountant, 200);
    await request(`${periodPath}/history/${original.id}/lines/${manual}/files/${recentFile}`, headAccountant, 404);
    await request(periodPath + '/history?line=' + areaSource, manager, 404);
    await request(history + locked.id, sales, 403);

    const recheck = await submit(await makeForm(areaLine, locked.id));
    const path = `${queue}/${recheck.request.id}`;
    await request(path + '/decision', board, 200, { approve: false, note: 'Cần chứng từ khác' });
    assert.equal((await request(path, manager, 200)).request.status, 'Rejected');
    assert.equal((await request(target, manager, 200)).request.code, requestCode);
    await request(path + '/open', manager, 409, {});
    const waiting = await submit(await makeForm(manual, locked.id));
    const third = await submit(await makeForm(areaLine, locked.id));
    const are = `${queue}/${third.request.id}`;
    await request(are + '/decision', board, 200, { approve: true, note: 'Căn cứ hợp lệ' });
    await request(are + '/open', manager, 200, {});
    const waitingPath = `${queue}/${waiting.request.id}`;
    for (const approve of [true, false]) {
      assert.equal((await request(waitingPath + '/decision', board, 409, { approve, note: 'Kỳ đang điều chỉnh' })).code, 'OUTPUT_UNLOCK_BUSY');
    }
    await request(revisionPath, manager, 200, payload({ ...revision, revision: 2, quantity: 91 }));
    const pending = await request(are + '/relock-preview', manager, 200);
    assert(pending.blockers.some(x => x.lineId === areaLine && x.reason === 'AREA_RECHECK_PENDING'));
    await request('/outputs/area-sources/' + areaSource + '/revise', staff, 200, {
      revision: 3, outputVersion: latest.lines.find(l => l.id === areaLine)?.version ?? 2,
    });
    const settled = await request(are + '/relock-preview', manager, 200);
    await request(are + '/relock', manager, 200, { revision: settled.revision });
    assert.equal((await request(waitingPath + '/decision', board, 409, { approve: true, note: 'Đồng ý' })).code, 'OUTPUT_UNLOCK_STALE');
    assert.equal((await request(waitingPath, board, 200)).request.decidedAt, null);
    assert.deepEqual(await staleRecipients(waiting.request.id), [ids.operationsManager]);
    assert(!(await request(queue + '?status=Pending&period=' + period, board, 200)).some(item => item.id === waiting.request.id));
    assert((await request(queue + '?period=' + period, board, 200)).some(item => item.id === waiting.request.id && item.status === 'Stale'));
    console.log('PASS OUT Sprint 3 API: draft, scope, decision, reopen, ARE-05, holds, rollback, relock retry and immutable history.');
  }

  async function verifyHistoryPaymentScope() {
    async function addPayment(lineId) {
      return insertPaymentStatementFixture({
        code: nextPaymentCode(),
        billingPeriod: '2027-03',
        volumePeriodId: period,
        volumeLineId: lineId,
        volumePeriodVersionId: original.id,
        createdBy: ids.accountingReviewer,
        status: 'Cancelled',
      });
    }

    async function assign(statement, round, assignee) {
      const id = randomUUID();
      const date = new Date().toISOString();
      await insertFixture('approval_round', { approval_round_id: id, record_type: 'PaymentStatement', payment_statement_id: statement,
        record_version: 1, round_no: round, submitted_by: ids.accountingReviewer, submitted_at: date, result: 'Completed',
        ended_at: date, record_snapshot: {} });
      await insertFixture('approval_step', { approval_step_id: randomUUID(), approval_round_id: id,
        step_name: 'Duyệt kế toán', step_order: 1, assignee_id: assignee, assigned_at: date, accepted_at: date,
        step_status: 'Completed', decision: 'Approve', comment: 'Đã đối chiếu', decided_by: assignee, decided_at: date });
    }

    const assigned = await addPayment(manual);
    const outside = await addPayment(manual);
    const differentLine = await addPayment(areaLine);
    await assign(assigned, 1, ids.accountant);
    await assign(outside, 1, ids.accountant);
    await assign(outside, 2, ids.accountingReviewer);
    const historyDetail = `${periodPath}/history/detail?line=${manual}&version=${original.id}`;
    const statementPath = id => `${periodPath}/history/${original.id}/payments/${id}?line=${manual}`;
    const ordinary = (await request(historyDetail, accountant, 200)).payments.map(item => item.id);
    assert(ordinary.includes(paymentId) && ordinary.includes(assigned));
    assert(!ordinary.includes(outside) && !ordinary.includes(differentLine));
    const own = await request(statementPath(paymentId), accountant, 200);
    assert.equal(own.payment.id, paymentId);
    assert.equal(own.payment.revision, original.revision);
    assert.equal(own.currentRevision, own.payment.revision);
    await request(statementPath(assigned), accountant, 200);
    await request(statementPath(outside), accountant, 404);
    await request(statementPath(differentLine), headAccountant, 404);
    await request(statementPath(assigned), manager, 403);
    const head = (await request(historyDetail, headAccountant, 200)).payments.map(item => item.id);
    assert(head.includes(paymentId) && head.includes(assigned) && head.includes(outside) && !head.includes(differentLine));
    await request(statementPath(outside), headAccountant, 200);
    await assign(assigned, 2, ids.accountingReviewer);
    await request(statementPath(assigned), accountant, 404);
    console.log('PASS OUT history PAY: owner, latest assignment, accounting head, exact line/version and permission changes.');
  }
}
