import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

async function load(name) {
  const source = await readFile(new URL(`../src/features/contracts/utils/${name}.ts`, import.meta.url), 'utf8');
  return import('data:text/javascript;base64,' + Buffer.from(ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext } }).outputText).toString('base64'));
}
const { getAppendixServiceChoices, validateAppendixServiceChanges, buildAppendixServicePreview } = await load('appendixServiceChoices');
const baseline = [
  { serviceCode: 'S1', serviceName: 'Vận chuyển', areaCode: 'A1', areaName: 'Khu một', unit: 'chuyến' },
  { serviceCode: 'OLD', serviceName: 'Dịch vụ cũ', areaCode: 'OLD-A', areaName: 'Khu vực cũ', unit: 'lượt' },
];
const options = {
  parent: { effectiveTo: '2027-12-31' }, currentEffectiveEndDate: '2027-12-31', extensionReservations: [], serviceReservations: [],
  services: [{ serviceCode: 'S1', serviceName: 'Vận chuyển', requiresArea: true, unit: 'chuyến' }, { serviceCode: 'S2', serviceName: 'Hỗ trợ', requiresArea: false, unit: 'lượt' }],
  serviceAreas: [{ serviceCode: 'S1', areaCode: 'A1', areaName: 'Khu một' }, { serviceCode: 'S1', areaCode: 'A2', areaName: 'Khu hai' }, { serviceCode: 'S2', areaCode: 'A2', areaName: 'Khu hai' }],
};
const add = (serviceCode, areaCode) => ({ serviceCode, areaCode, operation: 'add' });
const remove = (serviceCode, areaCode) => ({ serviceCode, areaCode, operation: 'remove' });

test('add permits the same service at a different area and filters exact baseline/draft pairs', () => {
  const rows = [add('S1', null), add('S2', 'A2')];
  const choices = getAppendixServiceChoices(0, rows, baseline, options);
  assert(choices.services.some(item => item.value === 'S1'));
  assert.deepEqual(choices.areas.map(item => item.value), ['A2']);
  assert.equal(validateAppendixServiceChanges([add('S1', 'A2')], baseline, options), undefined);
  assert.match(validateAppendixServiceChanges([add('S1', 'A1')], baseline, options), /đã có/);
  assert.match(validateAppendixServiceChanges([add('S1', 'A2'), add('S1', 'A2')], baseline, options), /Không lặp/);
});

test('remove uses exact baseline pairs, including historical services absent from the catalogue', () => {
  const rows = [remove('OLD', 'OLD-A')];
  const choices = getAppendixServiceChoices(0, rows, baseline, options);
  assert.deepEqual(choices.services.map(item => item.label), ['Vận chuyển', 'Dịch vụ cũ']);
  assert.deepEqual(choices.areas, [{ value: 'OLD-A', label: 'OLD-A · Khu vực cũ' }]);
  assert.equal(validateAppendixServiceChanges(rows, baseline, options), undefined);
  assert.match(validateAppendixServiceChanges([remove('S1', 'A2')], baseline, options), /chỉ được loại bỏ/);
});

test('optional-area service supports both null and mapped areas', () => {
  const choices = getAppendixServiceChoices(0, [add('S2', null)], baseline, options);
  assert.equal(choices.allowNoArea, true);
  assert.equal(choices.areas[0].value, 'A2');
  assert.equal(validateAppendixServiceChanges([add('S2', null)], baseline, options), undefined);
  assert.equal(validateAppendixServiceChanges([add('S2', 'A2')], baseline, options), undefined);
  assert.match(validateAppendixServiceChanges([add('S1', null)], baseline, options), /được phép bổ sung/);
  assert.match(validateAppendixServiceChanges([], null, options), /Chưa tải được/);
});

test('draft reservations block same operation/pair only during inclusive overlapping windows', () => {
  const reservation = { code: 'PL-DRAFT', status: 'Draft', effectiveFrom: '2027-03-01', applicableUntil: '2027-06-30', serviceChanges: [add('S1', 'A2')] };
  const reservedOptions = { ...options, serviceReservations: [reservation] };
  const context = { effectiveFrom: '2027-06-30', applicableUntil: '2027-07-31' };
  assert.match(validateAppendixServiceChanges([add('S1', 'A2')], baseline, reservedOptions, context), /PL-DRAFT.*giữ chỗ/);
  assert(!getAppendixServiceChoices(0, [add('S1', 'A2')], baseline, reservedOptions, context).areas.some(area => area.value === 'A2'));
  assert.equal(validateAppendixServiceChanges([add('S1', 'A2')], baseline, reservedOptions, { ...context, effectiveFrom: '2027-07-01' }), undefined);
  assert.equal(validateAppendixServiceChanges([add('S1', 'A2')], baseline, reservedOptions, { ...context, editingCode: 'PL-DRAFT' }), undefined);
  assert.equal(validateAppendixServiceChanges([add('S2', 'A2')], baseline, reservedOptions, context), undefined);
  assert.equal(validateAppendixServiceChanges([add('S1', 'A2')], baseline, { ...reservedOptions, serviceReservations: [{ ...reservation, status: 'Cancelled' }] }, context), undefined);
});

test('null-end reservations use the reserved contract end and opposite operations remain BE decisions', () => {
  const reservation = { code: 'PL-DRAFT', status: 'Draft', effectiveFrom: '2027-01-01', applicableUntil: null, serviceChanges: [add('S1', 'A2')] };
  const reservedOptions = { ...options, extensionReservations: [{ newContractEndDate: '2028-12-31' }], serviceReservations: [reservation] };
  assert.match(validateAppendixServiceChanges([add('S1', 'A2')], baseline, reservedOptions, { effectiveFrom: '2028-01-01', applicableUntil: null }), /giữ chỗ/);
  assert.equal(validateAppendixServiceChanges([remove('S1', 'A2')], [...baseline, { ...baseline[0], areaCode: 'A2' }], reservedOptions, { effectiveFrom: '2028-01-01', applicableUntil: null }), undefined);
});

test('preview keeps baseline unchanged rows and marks removal/addition without replacing names', () => {
  const preview = buildAppendixServicePreview(baseline, [remove('S1', 'A1'), add('S2', 'A2')], options);
  assert.deepEqual(preview.map(item => item.operation), ['remove', 'unchanged', 'add']);
  assert.deepEqual(preview.map(item => item.serviceName), ['Vận chuyển', 'Dịch vụ cũ', 'Hỗ trợ']);
  assert.equal(preview[2].areaName, 'Khu hai');
});

test('before text is optional while after text and other name stay required and maximums apply', async () => {
  const { EMPTY_APPENDIX_DRAFT, validateAppendixDraft } = await load('appendixValidation');
  const draft = { ...EMPTY_APPENDIX_DRAFT, title: 'Phụ lục', reason: 'Bổ sung', effectiveFrom: '2027-01-01', adjustmentTypes: ['terms', 'other'], termsBefore: null, termsAfter: 'Điều khoản mới', otherName: 'Mục khác', otherBefore: '', otherAfter: 'Nội dung mới' };
  assert.deepEqual(validateAppendixDraft(draft), {});
  const errors = validateAppendixDraft({ ...draft, termsAfter: '', otherName: '', otherAfter: '', termsBefore: 'x'.repeat(100001), otherBefore: 'x'.repeat(100001) });
  for (const field of ['termsAfter', 'otherName', 'otherAfter', 'termsBefore', 'otherBefore']) assert(errors[field]);
  assert(validateAppendixDraft({ ...draft, termsBefore: ' '.repeat(100001) }).termsBefore);
});
