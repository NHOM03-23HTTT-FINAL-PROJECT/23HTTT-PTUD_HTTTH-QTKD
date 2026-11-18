// Disposable PostgreSQL only: no .env, network connections, or shared database changes.
import assert from 'node:assert/strict';
import { readFile, readdir } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { PGlite } from '@electric-sql/pglite';

const dir = new URL('../../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/', import.meta.url);
const migration = '20261117151031_AppendixCodeSequence.sql';
const files = (await readdir(dir)).filter(name => name.endsWith('.sql') && !name.includes('_EfHistoryRls')).sort();
const fixture = JSON.parse(await readFile(new URL('../../backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json', import.meta.url), 'utf8'));
async function scenario(existingCode, firstNumber) {
  const db = await PGlite.create();
  try {
    for (const file of files.filter(name => name !== migration)) await db.exec(await readFile(new URL(file, dir), 'utf8'));
    async function insert(table, row) {
      const columns = Object.keys(row);
      await db.query(`INSERT INTO qtkd."${table}" (${columns.map(c => `"${c}"`).join(',')}) VALUES (${columns.map((_, index) => '$' + (index + 1)).join(',')})`,
        columns.map(c => typeof row[c] === 'object' && row[c] !== null ? JSON.stringify(row[c]) : row[c]));
    }
    for (const row of fixture.tables.department) await insert('department', { ...row, manager_id: null });
    for (const row of fixture.tables.user_account) await insert('user_account', row);
    for (const row of fixture.tables.customer) await insert('customer', row);
    const source = fixture.tables.contract[0];
    const parent = randomUUID(), oldAppendix = randomUUID();
    await insert('contract', { ...source, contract_id: parent, contract_code: 'HD-CODE-TEST', status: 'Approved' });
    await insert('contract', { ...source, contract_id: oldAppendix, contract_code: existingCode, document_type: 'Appendix', parent_contract_id: parent, status: 'Draft' });
    await db.exec(await readFile(new URL(migration, dir), 'utf8'));
    assert.equal((await db.query('SELECT contract_code FROM qtkd.contract WHERE contract_id=$1', [oldAppendix])).rows[0].contract_code, existingCode);
    const issue = async () => (await db.query("SELECT nextval('qtkd.appendix_code_seq') AS number")).rows[0].number;
    const allocated = (await Promise.all(Array.from({ length: 20 }, issue))).map(Number);
    assert.equal(new Set(allocated).size, 20);
    assert.equal(Math.min(...allocated), firstNumber);
    assert.equal(Math.max(...allocated), firstNumber + 19);
    for (const number of allocated) assert.match(`PL-${String(number).padStart(6, '0')}`, /^PL-\d{6}$/);
    const sequence = (await db.query("SELECT max_value,cycle FROM pg_sequences WHERE schemaname='qtkd' AND sequencename='appendix_code_seq'")).rows[0];
    assert.equal(Number(sequence.max_value), 999999);
    assert.equal(sequence.cycle, false);
    await db.exec("SELECT setval('qtkd.appendix_code_seq',999998,true)");
    assert.equal(Number(await issue()), 999999);
    await assert.rejects(issue, /maximum value/);
    console.log(`PASS appendix code: preserved ${existingCode}, allocated 20 unique numbers from ${firstNumber}, refused overflow.`);
  } finally { await db.close(); }
}
await scenario('PL-000042', 43);
await scenario('PL-legacy-existing', 1);
