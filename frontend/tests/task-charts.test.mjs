import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import ts from 'typescript';

const source = readFileSync(new URL('../src/features/dashboard/utils/taskCharts.ts', import.meta.url), 'utf8');
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 } });
const { typeSlices, waitBuckets, monthlyDecisions } =
  await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`);

const rows = (...types) => types.map((recordType) => ({ recordType, recordLabel: recordType.toUpperCase() }));

test('record types are counted, biggest first', () => {
  assert.deepEqual(typeSlices(rows('a', 'b', 'b')), [{ label: 'B', count: 2 }, { label: 'A', count: 1 }]);
  assert.deepEqual(typeSlices([]), []);
});

test('beyond four types the smallest are folded into one', () => {
  assert.deepEqual(typeSlices(rows('a', 'a', 'a', 'b', 'b', 'c', 'c', 'd', 'e')),
    [{ label: 'A', count: 3 }, { label: 'B', count: 2 }, { label: 'C', count: 2 }, { label: 'Khác', count: 2 }]);
});

test('waiting time splits into today, one to two days, three days or more', () => {
  assert.deepEqual(waitBuckets([0, 1, 2, 3, 40].map((waitDays) => ({ waitDays }))), [1, 2, 2]);
  assert.deepEqual(waitBuckets([]), [0, 0, 0]);
});

test('decisions are grouped over six months of Vietnam time', () => {
  const months = monthlyDecisions([
    { decision: 'Approve', decidedAt: '2026-11-30T18:00:00Z' },
    { decision: 'RequestRevision', decidedAt: '2026-11-30T16:00:00Z' },
    { decision: 'Reject', decidedAt: '2026-07-02T00:00:00Z' },
    { decision: 'Approve', decidedAt: '2026-06-01T00:00:00Z' },
  ], Date.parse('2026-12-20T00:00:00Z'));

  assert.deepEqual(months.map((m) => m.month), ['2026-07', '2026-08', '2026-09', '2026-10', '2026-11', '2026-12']);
  assert.deepEqual(months[5], { month: '2026-12', approve: 1, revise: 0, reject: 0 });
  assert.deepEqual(months[4], { month: '2026-11', approve: 0, revise: 1, reject: 0 });
  assert.equal(months[0].reject, 1);
});
