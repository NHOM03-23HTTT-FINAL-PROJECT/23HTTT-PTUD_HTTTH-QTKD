import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const compile = async (path, replace = (s) => s) => 'data:text/javascript;base64,' + Buffer.from(ts.transpileModule(
  replace(await readFile(new URL(`../src/${path}`, import.meta.url), 'utf8')),
  { compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext } }).outputText).toString('base64');
const rules = await compile('utils/contactRules.ts');
const load = async (path) => import(await compile(path, (s) => s.replace("'@/utils/contactRules'", `'${rules}'`)));
const { isEmail, isPhone, normalizeTaxCode } = await import(rules);
const { EMPTY_CUSTOMER_DRAFT, touchedErrors, validateCustomerDraft } = await load('features/customers/utils/customerValidation.ts');
const { validatePerson } = await load('features/customers/utils/contactPersonValidation.ts');

test('email accepts deliverable addresses only, with the same samples as the backend', () => {
  for (const value of ['a.nguyen+kd@cong-ty.com.vn', 'test@example.invalid']) assert.equal(isEmail(value), true, value);
  for (const value of ['abc@congty..vn', '.abc@congty.vn', 'a..b@congty.vn', 'a@b.c', 'abc@congty', 'abc@-congty.vn', 'đạt@congty.vn', '234234234', 'a b@congty.vn'])
    assert.equal(isEmail(value), false, value);
});

test('phone rejects letters, spaces and a plus sign anywhere but the start', () => {
  for (const value of ['0901234567', '+84901234567']) assert.equal(isPhone(value), true, value);
  for (const value of ['09012abc67', '0901 234 567', '090-123-4567', '84+901', '+']) assert.equal(isPhone(value), false, value);
});

test('tax code drops the branch dash and rejects other lengths', () => {
  assert.equal(normalizeTaxCode(' 0123456789-001 '), '0123456789001');
  assert.equal(normalizeTaxCode('0123456789'), '0123456789');
  for (const value of ['34234234243', '01234-56789', '']) assert.equal(normalizeTaxCode(value), null, value);
});

test('only fields already left show errors, and a missing contact waits for both channels', () => {
  const errors = validateCustomerDraft(EMPTY_CUSTOMER_DRAFT);
  assert.deepEqual(Object.keys(touchedErrors(errors, new Set(['name', 'phone']))), ['name']);
  assert.deepEqual(Object.keys(touchedErrors(errors, new Set(['phone', 'email']))).sort(), ['email', 'phone']);
  const typed = validateCustomerDraft({ ...EMPTY_CUSTOMER_DRAFT, phone: '09abc' });
  assert.deepEqual(Object.keys(touchedErrors(typed, new Set(['phone']))), ['phone']);
});

test('a contact person reports every invalid field at once', () => {
  assert.deepEqual(Object.keys(validatePerson({ name: '', title: '', role: '', email: 'abc@congty..vn', phone: '09abc' })).sort(), ['email', 'name', 'phone']);
  assert.deepEqual(validatePerson({ name: 'An', title: '', role: '', email: '', phone: '0901234567' }), {});
});
