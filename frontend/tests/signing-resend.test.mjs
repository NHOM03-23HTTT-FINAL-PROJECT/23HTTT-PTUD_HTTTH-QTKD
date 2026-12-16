import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const source = await readFile(new URL('../src/features/contracts/utils/signingResend.ts', import.meta.url), 'utf8');
const { canResendCustomerInvitation } = await import('data:text/javascript;base64,' + Buffer.from(
  ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext } }).outputText).toString('base64'));

const now = Date.parse('2026-12-16T13:00:00Z');
const session = (changes = {}, mail = 'Sent') => ({
  status: 'Signing', companySignerId: 'signer', expiresAt: '2026-12-23T13:00:00Z', companySignedAt: '2026-12-16T13:00:00Z', customerSignedAt: null,
  deliveries: [{ party: 'customer', state: mail }], ...changes,
});
const allowed = (value, documentStatus = 'signing', actorId = 'owner', isOwner = true) =>
  canResendCustomerInvitation(value, documentStatus, actorId, isOwner, now);

test('the customer invitation can be sent again once it was delivered or has failed', () => {
  assert.equal(allowed(session()), true);
  assert.equal(allowed(session({}, 'Failed')), true);
});

test('only the owner and the company signer may resend', () => {
  assert.equal(allowed(session(), 'signing', 'signer', false), true);
  assert.equal(allowed(session(), 'signing', 'someone-else', false), false);
});

test('there is nothing to resend before the customer turn, after signing, or once the session is over', () => {
  assert.equal(allowed(session({ companySignedAt: null }, 'Blocked')), false);
  assert.equal(allowed(session({}, 'Pending')), false);
  assert.equal(allowed(session({ customerSignedAt: '2026-12-16T13:05:00Z' })), false);
  for (const status of ['Succeeded', 'Cancelled', 'Declined', 'Failed']) assert.equal(allowed(session({ status })), false, status);
  assert.equal(allowed(session({ expiresAt: '2026-12-16T12:59:00Z' })), false);
  assert.equal(allowed(session(), 'approved'), false);
});
