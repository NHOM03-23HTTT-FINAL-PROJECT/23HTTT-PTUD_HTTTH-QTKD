import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const source = await readFile(new URL('../src/features/outputs/utils/outputPreparation.ts', import.meta.url), 'utf8');
const js = ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext },
}).outputText;
const {
  PERIOD_PAGE_SIZE,
  buildPeriodPageQuery,
  canRequestLock,
  canSubmitLockRequest,
  groupPagePeriods,
  normalize,
  preparationParams,
  readPreparation,
} = await import('data:text/javascript;base64,' + Buffer.from(js).toString('base64'));

const read = (query = '', defaultStatus = 'Draft') => readPreparation(new URLSearchParams(query), defaultStatus);
const period = (code, month, changes = {}) => ({
  id: `${code}-${month}`,
  contractId: code,
  contractCode: code,
  billingPeriod: month,
  customerId: 'one',
  status: 'Draft',
  canSubmit: true,
  blockerSummary: {},
  ...changes,
});

test('URL round-trip, inclusive month bounds, and page reset on filter change', () => {
  const query = 'contractIds=A&contractIds=B&customerIds=one&from=2026-12&to=2027-01';
  const params = preparationParams(read(query), 2);
  assert.deepEqual(readPreparation(params), read(query));
  assert.equal(params.get('page'), '2');

  const managerFilters = read('', 'Confirmed');
  assert.equal(managerFilters.status, 'Confirmed');
  assert.equal(preparationParams(managerFilters, 1, 'Confirmed').toString(), '');

  const paged = buildPeriodPageQuery(managerFilters, 2, { includePreparation: false });
  assert.equal(paged.get('paged'), 'true');
  assert.equal(paged.get('page'), '2');
  assert.equal(paged.get('status'), 'Confirmed');
  assert.equal(paged.get('includePreparation'), null);
});

test('blocking reasons normalize to blocked condition and reset for incompatible statuses', () => {
  const query = 'reasons=NOT_CONFIRMED&reasons=EVIDENCE_MISSING';
  assert.equal(read(query).condition, 'blocked');
  for (const status of ['Locked', 'Adjusting', 'Confirmed']) {
    assert.deepEqual(normalize({ ...read(query), status }), { ...read(), status });
  }
});

test('fixed 20-period page size and groupPagePeriods preserves backend order across contracts', () => {
  assert.equal(PERIOD_PAGE_SIZE, 20);
  const pageGroups = groupPagePeriods([
    period('A', '2026-10'),
    period('B', '2026-11'),
    period('A', '2026-12'),
  ]);
  assert.deepEqual(pageGroups.map(g => g.map(x => `${x.contractCode}:${x.billingPeriod}`)), [
    ['A:2026-10', 'A:2026-12'],
    ['B:2026-11'],
  ]);
});

test('canRequestLock enforces empty, status, blockers, and allows warnings-only Draft', () => {
  assert.deepEqual(canRequestLock(null), { allowed: false, reason: 'empty', hasWarnings: false });
  assert.deepEqual(canRequestLock({ period: { status: 'Draft' }, lines: [], blockers: [], warnings: [] }), { allowed: false, reason: 'empty', hasWarnings: false });
  assert.deepEqual(canRequestLock({ period: { status: 'Confirmed' }, lines: [{}], blockers: [], warnings: [] }), { allowed: false, reason: 'status', hasWarnings: false });
  assert.deepEqual(canRequestLock({ period: { status: 'Locked' }, lines: [{}], blockers: [], warnings: [] }), { allowed: false, reason: 'status', hasWarnings: false });
  assert.deepEqual(canRequestLock({ period: { status: 'Draft' }, lines: [{}], blockers: ['b1'], warnings: [] }), { allowed: false, reason: 'blocked', hasWarnings: false });
  assert.deepEqual(canRequestLock({ period: { status: 'Draft' }, lines: [{}], blockers: [], warnings: ['Bốc xếp'] }), { allowed: true, reason: 'ready', hasWarnings: true });
});

test('canSubmitLockRequest prevents stale detail, contract mismatch, and error states from submitting', () => {
  const matched = period('HD-1', '2028-12', { id: 'p-12' });
  const detail = { period: { id: 'p-12', status: 'Draft' }, lines: [{}], blockers: [], warnings: [] };
  const base = {
    contractId: 'HD-1',
    billingPeriod: '2028-12',
    matchedPeriod: matched,
    detail,
    busy: false,
    periodsLoading: false,
    detailLoading: false,
    optionsError: '',
    periodsError: '',
    detailError: '',
  };

  assert.equal(canSubmitLockRequest(base), true);
  // P1-01: stale detail from previous period when new period detail failed or is loading
  assert.equal(canSubmitLockRequest({ ...base, billingPeriod: '2027-02', matchedPeriod: period('HD-1', '2027-02', { id: 'p-02' }) }), false);
  assert.equal(canSubmitLockRequest({ ...base, detailError: '404' }), false);
  assert.equal(canSubmitLockRequest({ ...base, detailLoading: true }), false);
  // P1-02: contract mismatch
  assert.equal(canSubmitLockRequest({ ...base, contractId: 'HD-2' }), false);
  // P2-01 / P2-02: busy, optionsLoading, invalid selectedContract, or periodsError
  assert.equal(canSubmitLockRequest({ ...base, busy: true }), false);
  assert.equal(canSubmitLockRequest({ ...base, optionsLoading: true }), false);
  assert.equal(canSubmitLockRequest({ ...base, selectedContractValid: false }), false);
  assert.equal(canSubmitLockRequest({ ...base, periodsError: 'Network error' }), false);
});
