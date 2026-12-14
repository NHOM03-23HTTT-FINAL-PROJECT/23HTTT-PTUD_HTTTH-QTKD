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

const {
  isAccountingOutputViewer,
  resolveHistoryVersionId,
  resolveSelectedHistoryVersion,
  canOpenLiveOutputLine,
} = await load('outputHistoryView');

test('Chief Accountant (TP_KTOAN) and Accountant (NV_KTOAN) are recognized as read-only accounting output viewers', () => {
  assert.equal(isAccountingOutputViewer(['TP_KTOAN']), true);
  assert.equal(isAccountingOutputViewer(['NV_KTOAN']), true);
  assert.equal(isAccountingOutputViewer(['TP_KT']), false);
  assert.equal(isAccountingOutputViewer(['NV_KT']), false);
  assert.equal(isAccountingOutputViewer(['GD']), false);
  assert.equal(isAccountingOutputViewer(undefined), false);
});

test('direct ?version=working URL falls back to latest locked version for TP_KTOAN and NV_KTOAN', () => {
  const chief = isAccountingOutputViewer(['TP_KTOAN']);
  const accountant = isAccountingOutputViewer(['NV_KTOAN']);
  const opsManager = isAccountingOutputViewer(['TP_KT']);

  assert.equal(resolveHistoryVersionId('working', 'ver-2', chief), 'ver-2');
  assert.equal(resolveSelectedHistoryVersion('working', 'ver-2', chief), 'ver-2');
  assert.equal(resolveHistoryVersionId('working', 'ver-2', accountant), 'ver-2');
  assert.equal(resolveSelectedHistoryVersion('working', 'ver-2', accountant), 'ver-2');
  assert.equal(resolveHistoryVersionId('working', null, chief), '');

  // Explicit locked version ID is preserved for TP_KTOAN
  assert.equal(resolveHistoryVersionId('ver-1', 'ver-2', chief), 'ver-1');
  assert.equal(resolveSelectedHistoryVersion('ver-1', 'ver-2', chief), 'ver-1');

  // Operations roles may still inspect working data
  assert.equal(resolveHistoryVersionId('working', 'ver-2', opsManager), '');
  assert.equal(resolveSelectedHistoryVersion('working', 'ver-2', opsManager), 'working');
});

test('TP_KTOAN cannot navigate to live working line while period is Adjusting', () => {
  const chief = isAccountingOutputViewer(['TP_KTOAN']);
  const ops = isAccountingOutputViewer(['NV_KT']);

  assert.equal(canOpenLiveOutputLine('line-1', 'Adjusting', chief), false);
  assert.equal(canOpenLiveOutputLine('line-1', 'Locked', chief), true);
  assert.equal(canOpenLiveOutputLine('', 'Locked', chief), false);
  assert.equal(canOpenLiveOutputLine('line-1', 'Adjusting', ops), true);
});
