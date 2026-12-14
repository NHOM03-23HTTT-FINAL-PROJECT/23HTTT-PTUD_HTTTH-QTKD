import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFile } from 'node:fs/promises';
import ts from 'typescript';

const source = await readFile(new URL('../src/features/areas/utils/handoverProgress.ts', import.meta.url), 'utf8');
const js = ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext },
}).outputText;
const { handoverOutlook } = await import('data:text/javascript;base64,' + Buffer.from(js).toString('base64'));

const progress = { contractId: 'c', serviceId: 's', expected: 100, handedOver: 60 };

test('remaining is the expected quantity minus what was already handed over', () => {
  assert.deepEqual(handoverOutlook(progress, null, 30), { expected: 100, handedOver: 60, remaining: 40, after: 90, exceeds: false });
});

test('going above the expected quantity warns, reaching it exactly does not', () => {
  assert.equal(handoverOutlook(progress, null, 40).exceeds, false);
  assert.equal(handoverOutlook(progress, null, 41).exceeds, true);
});

test('re-confirming a document replaces its earlier quantity instead of adding to it', () => {
  const outlook = handoverOutlook(progress, 25, 30);
  assert.equal(outlook.handedOver, 35);
  assert.equal(outlook.after, 65);
  assert.equal(outlook.exceeds, false);
});

test('a contract without an expected quantity never warns', () => {
  const outlook = handoverOutlook({ ...progress, expected: null }, null, 1000);
  assert.equal(outlook.remaining, null);
  assert.equal(outlook.exceeds, false);
});

test('a line with nothing handed over yet starts from zero', () => {
  assert.deepEqual(handoverOutlook(undefined, null, null), { expected: null, handedOver: 0, remaining: null, after: 0, exceeds: false });
});
