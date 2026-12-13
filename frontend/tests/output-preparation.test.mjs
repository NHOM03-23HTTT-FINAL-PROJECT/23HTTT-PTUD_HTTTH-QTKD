import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const source = await readFile(new URL('../src/features/outputs/utils/outputPreparation.ts', import.meta.url), 'utf8');
const js = ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext },
}).outputText;
const { groupPeriods, normalize, preparationParams, readPreparation } =
  await import('data:text/javascript;base64,' + Buffer.from(js).toString('base64'));

const read = (query = '') => readPreparation(new URLSearchParams(query));
const period = (code, month, changes = {}) => ({
  contractId: code, contractCode: code, billingPeriod: month, customerId: 'one', status: 'Draft',
  canSubmit: true, blockerSummary: {}, ...changes,
});
const data = [
  period('A', '2027-01'), period('B', '2026-10', { customerId: 'two' }),
  period('A', '2026-12', { returnReason: 'Kiểm tra lại' }),
  period('C', '2027-02', { canSubmit: false, blockerSummary: { NOT_CONFIRMED: 1, EVIDENCE_MISSING: 1 } }),
  period('D', '2026-10', { status: 'Locked', canSubmit: false }),
  period('E', '2026-11', { status: 'Confirmed', canSubmit: false }),
  period('F', '2026-11', { status: 'Adjusting', canSubmit: false }),
];
const selected = query => groupPeriods(data, read(query)).flat();
test('dashboard and default filters keep returned drafts independently of readiness', () => {
  assert.deepEqual(groupPeriods(data, read()), [[data[2], data[0]], [data[3]], [data[1]]]);
  assert.deepEqual(selected('trang-thai=Draft'), selected());
  assert.deepEqual(selected('trang-thai=returned&condition=ready'), [data[2]]);
  assert.deepEqual(selected('trang-thai=Confirmed'), [data[5]]);
  assert.equal(selected('trang-thai=all').length, 7);
  assert.deepEqual(selected('trang-thai=all&condition=ready'), [data[2], data[0], data[1]]);
});
test('inclusive month bounds and OR within choices, AND between fields, round-trip with pagination', () => {
  const query = 'contractIds=A&contractIds=B&customerIds=one&from=2026-12&to=2027-01';
  assert.deepEqual(selected(query), [data[2], data[0]]);
  assert.deepEqual(selected('from=2027-02'), [data[3]]);
  assert.deepEqual(selected('to=2026-10'), [data[1]]);
  const params = preparationParams(read(query), 2);
  assert.deepEqual(readPreparation(params), read(query));
  assert.equal(params.get('page'), '2');
});
test('blocking reasons select drafts only, count each period once and reset for incompatible statuses', () => {
  const query = 'reasons=NOT_CONFIRMED&reasons=EVIDENCE_MISSING';
  assert.equal(read(query).condition, 'blocked');
  assert.deepEqual(selected(query), [data[3]]);
  for (const status of ['Locked', 'Adjusting', 'Confirmed']) {
    assert.deepEqual(normalize({ ...read(query), status }), { ...read(), status });
  }
});
test('contracts of the same priority are ordered by oldest relevant month then code', () => {
  const groups = groupPeriods([period('HD-10', '2027-01'), period('HD-2', '2027-01'), period('HD-3', '2026-12')], read());
  assert.deepEqual(groups.map(g => g[0].contractCode), ['HD-3', 'HD-2', 'HD-10']);
});
