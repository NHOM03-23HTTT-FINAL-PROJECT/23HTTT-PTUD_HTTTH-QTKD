// node extract-uc.mjs <saved Google Doc export>              list every use case with its tab
// node extract-uc.mjs <saved Google Doc export> SYS-OUT-01   print that use case from every tab
import { readFileSync } from 'node:fs';

const [file, code] = process.argv.slice(2);
if (!file) { console.error('Missing path to the file saved from the Google Doc.'); process.exit(1); }
const raw = readFileSync(file, 'utf8');
const text = raw.trimStart().startsWith('{') ? JSON.parse(raw).fileContent : raw;

const CODE = /(?:SYS-[A-Z]+|UC-CHUNG)-\d+(?:-\d+)?/;
const DEFINITION = /^\| *(?:Tên (?:Use Case|UC)|Use case ID)|^[#* ]*Đặc tả use case|^#+ *(?:SYS|UC-CHUNG)-/i;
const NOT_DEFINITION = /Nguồn:|→/;
const plain = line => line.replace(/\\/g, '').replace(/\*\*/g, '').replace(/&#10;/g, '\n').trim();

let tab = '';
let block = null;
let table = [];
const blocks = [];
for (const line of text.split('\n')) {
  const clean = plain(line);
  const isTab = /^# /.test(clean) && !CODE.test(clean) && !/Nguồn:|ĐẶC TẢ/i.test(clean);
  if (isTab) { tab = clean.slice(2).trim(); block = null; table = []; continue; }
  if (/^\|[ |]*\|$/.test(clean)) table = [];
  const found = DEFINITION.test(clean) && !NOT_DEFINITION.test(clean) && clean.match(CODE)?.[0];
  if (found && block?.code !== found) {
    // The use case name may sit in the table rows above its ID: move them out of the previous block.
    if (block && table.length) block.lines.splice(-table.length);
    block = { code: found, tab, lines: [...table] };
    blocks.push(block);
  }
  block?.lines.push(clean);
  if (clean.startsWith('|') && !/^\|[ :|-]*\|$/.test(clean)) table.push(clean); else if (!clean.startsWith('|')) table = [];
}

if (!code) {
  for (const { code: id, tab: where, lines } of blocks) console.log(`${id}\t${where}\t${lines[0].replace(/\s+/g, ' ').slice(0, 120)}`);
} else {
  const matches = blocks.filter(item => item.code === code.toUpperCase());
  if (!matches.length) { console.error(`${code} not found in the document.`); process.exit(1); }
  for (const { tab: where, lines } of matches) {
    const body = lines.filter(line => line && !/^\|[ :|-]*\|$/.test(line)).join('\n');
    console.log(`===== ${code.toUpperCase()} · tab: ${where} =====\n${body}\n`);
  }
}
