import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFileSync, readdirSync } from 'node:fs';
import { ROLES } from '../../frontend/src/constants/roles.ts';

const text = file => readFileSync(new URL(file, import.meta.url), 'utf8');
// Identity catalog = role_definition / permission / role_permission rows of the demo fixture used by QTKD.DbTool seed.
const fixture = JSON.parse(text('../../backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json'));
const roles = fixture.tables.role_definition;
const grants = fixture.tables.role_permission;
const permissionsOf = code => grants.filter(grant => grant.role === code).map(grant => grant.permission_code).toSorted();

test('seed grants, FE role display and BE role codes match the accepted matrix', () => {
  const contracts = text('../../backend/src/QTKD.Application/Features/Identity/Contracts.cs');
  const mapping = Object.fromEntries([...contracts.matchAll(/\[UserRole\.(\w+)\] = "(\w+)"/g)].map(match => [match[1], match[2]]));
  assert.deepEqual(roles.map(role => role.role).toSorted(), Object.keys(mapping).toSorted());
  for (const role of roles) {
    const frontend = ROLES[mapping[role.role]];
    assert.equal(frontend.department, role.department_code);
    if (role.department_code === 'KTOAN')
      assert.deepEqual(frontend.permissions.toSorted(), permissionsOf(role.role));
  }
  const accountant = [
    'areas.view', 'outputs.view', 'prices.view', 'customers.billing-dossier', 'payments.view', 'payments.create',
    'payments.reconcile', 'payments.cancel', 'payments.request-revision', 'approvals.track', 'approvals.approve',
  ];
  assert.deepEqual(permissionsOf('Accountant'), accountant.toSorted());
  assert.deepEqual(permissionsOf('AccountingManager'), [...accountant, 'approvals.assign'].toSorted());
  assert.equal(mapping.AccountingManager, 'TP_KTOAN');
  assert.equal(ROLES.TP_KTOAN.name, 'Kế toán trưởng');
  assert.equal(ROLES.TP_KTOAN.department, 'KTOAN');
  const accounting = fixture.tables.department.find(d => d.code === 'KTOAN');
  const active = fixture.tables.user_account.filter(u => u.department_id === accounting.department_id && u.status === 'Active');
  assert.ok(active.filter(u => u.role === 'Accountant').length >= 2);
  assert.equal(active.find(u => u.user_account_id === accounting.manager_id)?.role, 'AccountingManager');
});
// The migrated grants are checked against live PostgreSQL in dbtool-pglite.mjs.
test('accounting grants are present in the backend and seed permission catalogs', () => {
  const policies = text('../../backend/src/QTKD.Api/Authorization/IdentityPolicies.cs');
  const codes = [...policies.match(/Codes = \[([\s\S]*?)\];/)[1].matchAll(/"([^"]+)"/g)].map(match => match[1]);
  const seedCodes = new Set(fixture.tables.permission.map(permission => permission.permission_code));
  for (const code of permissionsOf('AccountingManager')) {
    assert.ok(codes.includes(code), code + ' is missing from the backend catalog');
    assert.ok(seedCodes.has(code), code + ' is missing from the seed catalog');
  }
});
// Dictionary column coverage moved to backend DatabaseToolingTests (EF model ↔ data-dictionary/source-columns.json).
test('FE auth source contains no normal missing-role branch', () => {
  const root = new URL('../../frontend/src/', import.meta.url);
  function inspect(dir) {
    for (const entry of readdirSync(dir, { withFileTypes: true })) {
      const file = new URL(entry.name + (entry.isDirectory() ? '/' : ''), dir);
      if (entry.isDirectory()) inspect(file);
      else if (/\.tsx?$/.test(entry.name)) assert.doesNotMatch(readFileSync(file, 'utf8'), /NO_ROLE|no-role/);
    }
  }
  inspect(root);
});
