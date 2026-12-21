import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import ts from 'typescript';

const source = readFileSync(new URL('../src/features/contracts/utils/uploadFileName.ts', import.meta.url), 'utf8');
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 } });
const { splitFileName, validateBaseName, renamedFile } =
  await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`);

test('the extension is split off so only the base name is edited', () => {
  assert.deepEqual(splitFileName('Hop dong.v2.PDF'), { base: 'Hop dong.v2', ext: '.PDF' });
  assert.deepEqual(splitFileName('scan'), { base: 'scan', ext: '' });
  assert.deepEqual(splitFileName('.pdf'), { base: '.pdf', ext: '' });
});

test('a valid new name passes and is trimmed by the caller', () => {
  assert.equal(validateBaseName('Hợp đồng ABC', '.pdf', []), null);
});

test('empty, forbidden-character, too-long and duplicate names are rejected', () => {
  assert.match(validateBaseName('   ', '.pdf', []), /Nhập tên tệp/);
  for (const bad of ['a/b', 'a\\b', 'a:b', 'a*b', 'a?b', 'a"b', 'a<b', 'a>b', 'a|b']) {
    assert.match(validateBaseName(bad, '.pdf', []), /ký tự/, bad);
  }
  assert.match(validateBaseName('x'.repeat(252), '.pdf', []), /dài/);
  assert.equal(validateBaseName('x'.repeat(251), '.pdf', []), null);
  assert.match(validateBaseName('Hợp đồng', '.pdf', ['Hợp đồng.pdf']), /đã có/);
});

test('the renamed file keeps its content, type and last-modified time', async () => {
  const original = new File(['abc'], '4074dcad-b26c.pdf', { type: 'application/pdf', lastModified: 1700000000000 });
  const next = renamedFile(original, ' Hợp đồng ABC ');
  assert.equal(next.name, 'Hợp đồng ABC.pdf');
  assert.equal(next.type, 'application/pdf');
  assert.equal(next.lastModified, 1700000000000);
  assert.equal(await next.text(), 'abc');
  assert.equal(renamedFile(original, '4074dcad-b26c'), original);
});
