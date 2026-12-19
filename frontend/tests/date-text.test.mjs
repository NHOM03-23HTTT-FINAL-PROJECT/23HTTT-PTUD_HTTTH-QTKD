import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import ts from 'typescript';

const source = readFileSync(new URL('../src/components/form/dateText.ts', import.meta.url), 'utf8');
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 } });
const { calendarDays, completeTyping, formatDateText, parseDateText, shiftDate } =
  await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`);

test('ISO values are shown in Vietnamese order and parsed back unchanged', () => {
  for (const [kind, iso, text] of [
    ['date', '2026-02-05', '05/02/2026'], ['month', '2026-02', '02/2026'],
    ['datetime-local', '2026-12-12T09:30', '12/12/2026 09:30'], ['datetime-local', '2026-12-12T09:30:15', '12/12/2026 09:30:15'],
  ]) {
    assert.equal(formatDateText(kind, iso), text);
    assert.equal(parseDateText(kind, text), iso);
  }
  assert.equal(formatDateText('datetime-local', '2026-12-12T09:30:00'), '12/12/2026 09:30');
});

test('incomplete or impossible dates give an empty value', () => {
  for (const [kind, text] of [['date', '31/02/2026'], ['date', '29/02/2025'], ['date', '12/13/2026'], ['date', '05/02/20'],
    ['month', '13/2026'], ['month', '00/2026'], ['datetime-local', '12/12/2026'], ['datetime-local', '12/12/2026 24:00']])
    assert.equal(parseDateText(kind, text), '', text);
  assert.equal(parseDateText('date', '29/02/2024'), '2024-02-29');
});

test('slashes are added while typing but not while deleting', () => {
  assert.equal(completeTyping('date', '0', '05'), '05/');
  assert.equal(completeTyping('date', '05/0', '05/02'), '05/02/');
  assert.equal(completeTyping('month', '0', '02'), '02/');
  assert.equal(completeTyping('date', '05/', '05'), '05');
  assert.equal(completeTyping('date', '05/', '05//'), '05/');
  assert.equal(completeTyping('date', '', '01122026'), '01/12/2026');
  assert.equal(completeTyping('month', '', '022026'), '02/2026');
  assert.equal(completeTyping('datetime-local', '', '011220260930'), '01/12/2026 09:30');
  assert.equal(completeTyping('datetime-local', '01/12/2026 0', '01/12/2026 09'), '01/12/2026 09:');
});

test('calendar weeks start on Monday and month moves keep a valid day', () => {
  const days = calendarDays('2026-02-10');
  assert.equal(days[0], '2026-01-26');
  assert.equal(days.length, 42);
  assert.equal(shiftDate('2026-01-31', { months: 1 }), '2026-02-28');
  assert.equal(shiftDate('2026-12-31', { days: 1 }), '2027-01-01');
  assert.equal(shiftDate('2026-01-15', { months: -1 }), '2025-12-15');
});
