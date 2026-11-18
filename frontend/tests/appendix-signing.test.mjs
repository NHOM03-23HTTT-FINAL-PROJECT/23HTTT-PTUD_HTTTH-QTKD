import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const moduleUrl = source => 'data:text/javascript;base64,' + Buffer.from(source).toString('base64');
async function load(path, replacements = {}) {
  let source = await readFile(new URL(`../src/features/contracts/${path}.ts`, import.meta.url), 'utf8');
  for (const [from, to] of Object.entries(replacements)) source = source.replaceAll(`'${from}'`, JSON.stringify(to));
  return import(moduleUrl(ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext } }).outputText));
}
const http = moduleUrl('export const json = JSON.stringify;');
const document = moduleUrl(`export async function documentRequest(path, init = {}) { globalThis.__documentCalls.push({path,init}); return globalThis.__documentReply; }
export function queryString(q) { return new URLSearchParams(Object.entries(q).filter(([,v]) => v !== '' && v != null)).toString(); }
export function downloadDocumentFile() {}`);

test('appendix options, detail and replayed writes keep one parent date model; writes preserve versions and keys', async () => {
  const { appendicesApi } = await load('api/appendicesApi', { './contractHttp': http, './documentApi': document });
  globalThis.__documentCalls = [];
  const parent = { code: 'HD/1', startDate: '2026-01-01', endDate: '2026-12-31' };
  globalThis.__documentReply = { parent };
  assert.equal((await appendicesApi.options('HD/1')).parent.effectiveTo, '2026-12-31');
  assert.equal((await appendicesApi.get('PL/1')).parent.effectiveFrom, '2026-01-01');
  const draft = { title: 'Điều chỉnh', adjustmentTypes: ['terms'] };
  globalThis.__documentReply = { appendix: { parent }, replayed: true };
  assert.equal((await appendicesApi.create('HD/1', 7, draft, 'same-request')).replayed, true);
  await appendicesApi.update('PL/1', 8, draft, 'edit-request');
  await appendicesApi.cancel('PL/1', 9, 'Trùng hồ sơ', 'cancel-request');
  const calls = globalThis.__documentCalls;
  assert.equal(calls[2].path, '/contracts/HD%2F1/appendices');
  assert.deepEqual(JSON.parse(calls[2].init.body), { baseVersion: 7, draft });
  assert.equal(calls[2].init.headers['Idempotency-Key'], 'same-request');
  assert.deepEqual(JSON.parse(calls[3].init.body), { version: 8, draft });
  assert.deepEqual(JSON.parse(calls[4].init.body), { version: 9, reason: 'Trùng hồ sơ' });
  const result = await appendicesApi.upload('PL/1', 10, new File(['content'], 'annex.pdf'), 'file-request');
  assert.equal(result.appendix.parent.effectiveTo, '2026-12-31');
  const upload = globalThis.__documentCalls[5].init;
  assert.equal(upload.body.get('baseVersion'), '10');
  assert.equal(upload.body.get('file').name, 'annex.pdf');
  assert.equal(upload.headers['Content-Type'], undefined);
});

test('both document kinds use real signing endpoint and never submit a client actor', async () => {
  const { signingApi } = await load('api/signingApi', { './contractHttp': http, './documentApi': document });
  globalThis.__documentCalls = []; globalThis.__documentReply = {};
  const request = { baseVersion: 3, companySignerId: 'board-user', customerSignerName: 'Nguyễn A', customerSignerTitle: 'Giám đốc', customerSignerEmail: 'a@example.test' };
  for (const code of ['HD/1', 'PL/1']) await signingApi.start(code, request, 'stable-key');
  for (const [index, code] of ['HD%2F1', 'PL%2F1'].entries()) {
    const call = globalThis.__documentCalls[index];
    assert.equal(call.path, `/contracts/${code}/signing-sessions`);
    assert.deepEqual(JSON.parse(call.init.body), request);
    assert.equal(call.init.headers['Idempotency-Key'], 'stable-key');
  }
});

test('service projection sends the selected appendix date and preserves cancellation', async () => {
  const { appendicesApi } = await load('api/appendicesApi', { './contractHttp': http, './documentApi': document });
  globalThis.__documentCalls = []; globalThis.__documentReply = { services: [] };
  const controller = new AbortController();
  await appendicesApi.effective('HD/1', controller.signal, '2027-01-15');
  const call = globalThis.__documentCalls[0];
  assert.equal(call.path, '/contracts/HD%2F1/effective?at=2027-01-15');
  assert.equal(call.init.signal, controller.signal);
});

test('snapshot parser handles persisted PascalCase evidence and avoids exposing private storage fields', async () => {
  const { readSigningSnapshot } = await load('utils/signingSnapshot');
  const preview = readSigningSnapshot(JSON.stringify({ document: { ContractCode: 'PL-1', OwnerId: 'owner', CustomerSnapshot: JSON.stringify({ Name: 'Khách hàng' }), EndDate: '2026-12-31' }, appendix: { EffectiveFrom: '2026-11-01', Reason: 'Bổ sung' }, resolvedApplicableUntil: '2026-12-20', parentCode: 'HD-1', adjustmentServices: [{ serviceCode: 'S1', operation: 'remove' }], attachments: [{ AttachmentId: 'f1', FileName: 'phu-luc.pdf', FileSize: 123, FilePath: 'private/object/key' }] }));
  assert.equal(preview.ownerId, 'owner');
  assert.equal(preview.customer.name, 'Khách hàng');
  assert.equal(preview.effectiveTo, '2026-12-20');
  assert.equal(preview.services[0].operation, 'remove');
  assert.deepEqual(preview.attachments, [{ id: 'f1', name: 'phu-luc.pdf', size: 123 }]);
  assert(!JSON.stringify(preview).includes('private/object/key'));
  assert.equal(readSigningSnapshot('invalid-json').code, '');
});

test('switching adjustment types clears hidden payload fields without losing editor contents', async () => {
  const { EMPTY_APPENDIX_DRAFT, normalizeAppendixDraft, validateAppendixDraft } = await load('utils/appendixValidation');
  const draft = { ...EMPTY_APPENDIX_DRAFT, title: 'Điều khoản mới', reason: 'Thay đổi', effectiveFrom: '2026-11-17', adjustmentTypes: ['terms'], termsBefore: 'A', termsAfter: 'B', newContractEndDate: '2027-12-31', serviceChanges: [{ serviceCode: 'S1', areaCode: null, operation: 'remove' }] };
  const normalized = normalizeAppendixDraft(draft);
  assert.equal(normalized.newContractEndDate, null);
  assert.deepEqual(normalized.serviceChanges, []);
  assert.equal(draft.serviceChanges.length, 1);
  assert.deepEqual(validateAppendixDraft(draft), {});
  assert(validateAppendixDraft({ ...draft, effectiveFrom: '2026-02-30' }).effectiveFrom);
  assert(validateAppendixDraft({ ...draft, applicableUntil: '2026-11-16' }).applicableUntil);
  assert(validateAppendixDraft({ ...draft, adjustmentTypes: ['services'], serviceChanges: [draft.serviceChanges[0], draft.serviceChanges[0]] }).serviceChanges);
});

test('extension editor follows a continuous draft reservation chain and excludes its own edge', async () => {
  const { appendixExtensionBase } = await load('utils/appendixValidation');
  const a = { code: 'PL-A', status: 'Draft', originalEndDate: '2026-12-31', newContractEndDate: '2027-06-30' };
  const b = { code: 'PL-B', status: 'Draft', originalEndDate: '2027-06-30', newContractEndDate: '2027-12-31' };
  const options = { currentEffectiveEndDate: '2026-12-31', extensionReservations: [b, a] };
  assert.deepEqual(appendixExtensionBase(options), { value: '2027-12-31', reservationCode: 'PL-B' });
  assert.equal(appendixExtensionBase(options, 'PL-A').value, '2026-12-31');
  assert.equal(appendixExtensionBase(options, 'PL-B').value, '2027-06-30');
  assert.equal(appendixExtensionBase({ ...options, extensionReservations: [b] }).value, '2026-12-31');
  assert.equal(appendixExtensionBase({ ...options, extensionReservations: [{ ...a, status: 'Cancelled' }, b] }).value, '2026-12-31');
});
