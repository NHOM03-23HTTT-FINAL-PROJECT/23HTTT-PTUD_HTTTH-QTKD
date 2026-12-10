import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

async function load(name) {
  const source = await readFile(new URL(`../src/features/outputs/utils/${name}.ts`, import.meta.url), 'utf8');
  return import('data:text/javascript;base64,' + Buffer.from(ts.transpileModule(source, {
    compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext },
  }).outputText).toString('base64'));
}
const { inUnlockTab } = await load('outputUnlockView');
const { unlockAttachment, restoreUnlockAttachments } = await load('unlockAttachments');

test('stale requests, decided or undecided, remain searchable but never count as pending or approved', () => {
  const requests = [{ status: 'Pending' }, { status: 'Approved' }, { status: 'Completed' },
    { status: 'Rejected' }, { status: 'Stale', decidedAt: null }, { status: 'Stale', decidedAt: '2026-12-09' }];
  assert.deepEqual(requests.filter(r => inUnlockTab(r, 'pending')), [requests[0]]);
  assert.deepEqual(requests.filter(r => inUnlockTab(r, 'approved')), [requests[1], requests[2]]);
  assert.equal(requests.filter(r => inUnlockTab(r, 'all')).length, 6);
  assert.deepEqual(requests.filter(r => inUnlockTab(r, 'rejected')), [requests[3]]);
});

test('attachment validation accepts the exact size limit and uppercase allowed extensions', () => {
  assert.equal(unlockAttachment({ name: 'proof.PDF', size: 20 * 1024 * 1024 }).error, undefined);
  assert.match(unlockAttachment({ name: 'proof.pdf', size: 20 * 1024 * 1024 + 1 }).error, /20 MB/);
  assert.match(unlockAttachment({ name: 'empty.pdf', size: 0 }).error, /rỗng/);
  assert.match(unlockAttachment({ name: 'proof.exe', size: 42 }).error, /Chỉ nhận/);
});

test('duplicate draft names have distinct identities and are not treated as uploaded files', () => {
  const items = restoreUnlockAttachments(['same.pdf', 'same.pdf']);
  assert.notEqual(items[0].id, items[1].id);
  assert(items.every(item => !item.file));
  const file = new File(['proof'], 'replacement.pdf');
  const replacement = unlockAttachment(file, items[1].id);
  assert.equal(replacement.id, items[1].id);
  assert.equal(replacement.file, file);
  assert.equal(replacement.name, 'replacement.pdf');
  assert.equal(items[0].file, undefined);
});
