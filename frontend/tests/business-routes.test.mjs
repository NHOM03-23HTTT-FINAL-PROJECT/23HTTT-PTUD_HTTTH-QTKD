import assert from 'node:assert/strict';
import { after, test } from 'node:test';
import { registerHooks } from 'node:module';
import { existsSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import React from 'react';
import { renderToString } from 'react-dom/server';
import { StaticRouter } from 'react-router-dom/server.js';

const sourceRoot = new URL('../src/', import.meta.url);
const originalWindow = globalThis.window;
const storage = () => ({ getItem: () => null, setItem() {}, removeItem() {} });
globalThis.window = Object.assign(new EventTarget(), { localStorage: storage(), sessionStorage: storage() });
after(() => { globalThis.window = originalWindow; });

// Load the actual routes/adapters; replace only the React login context with a signed-in user.
// SSR checks that blocked screens never mount.
const hooks = registerHooks({
  resolve(specifier, context, nextResolve) {
    // Route/adapter SSR tests do not mount the browser-only map; real browser tests use Leaflet itself.
    if (specifier === 'leaflet' || specifier === 'leaflet/dist/leaflet.css') {
      return { url: 'data:text/javascript,export default {}', shortCircuit: true };
    }
    const mode = new URL(context.parentURL ?? import.meta.url).searchParams.get('authMode');
    if (specifier.startsWith('@/') || (mode && specifier.startsWith('.'))) {
      const url = specifier.startsWith('@/') ? new URL(specifier.slice(2), sourceRoot) : new URL(specifier, context.parentURL);
      if (!url.pathname.endsWith('.css')) {
        const file = ['', '.ts', '.tsx', '/index.ts'].map(ext => new URL(url.href + ext)).find(candidate => existsSync(fileURLToPath(candidate)));
        if (!file) throw new Error(`Cannot resolve test import: ${specifier}`);
        url.href = file.href;
      }
      if (mode) url.searchParams.set('authMode', mode);
      return { url: url.href, shortCircuit: true };
    }
    return nextResolve(specifier, context);
  },
  load(url, context, nextLoad) {
    const parsed = new URL(url);
    if (parsed.pathname.endsWith('.css')) return { format: 'module', source: '', shortCircuit: true };
    if (!url.startsWith(sourceRoot.href)) return nextLoad(url, context);
    const source = parsed.pathname.endsWith('/app/providers/AuthProvider.tsx') ? `
      let user = null;
      export function setUser(next) { user = next; }
      export function useAuth() { return { user, loading: false, syncUser() {}, logout() {},
        can: permission => Boolean(user?.permissions.has(permission)) }; }
    ` : readFileSync(parsed, 'utf8')
      .replaceAll('import.meta.env', '({})')
      .replaceAll('import.meta.glob', '(() => ({}))'); // SVG URLs do not affect route behavior.
    return { format: 'module', shortCircuit: true, source: ts.transpileModule(source, {
      fileName: parsed.pathname, compilerOptions: { jsx: ts.JsxEmit.ReactJSX, module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
    }).outputText };
  },
});

async function harness(mode) {
  const load = path => import(new URL(`${path}?authMode=${mode}`, sourceRoot));
  const { AppRoutes } = await load('app/router/AppRouter.tsx');
  await (await load('app/router/lazyPage.tsx')).preloadPages();
  const { BusinessRoute } = await load('app/router/BusinessRoute.tsx');
  const { setUser } = await load('app/providers/AuthProvider.tsx');
  return {
    ...await load('features/contracts/utils/approvalReview.ts'),
    ...await load('features/contracts/api/approvalApi.ts'),
    ...await load('features/auth/api/authApi.ts'), ...await load('features/auth/api/passwordRecoveryApi.ts'),
    ...await load('lib/http/client.ts'), ...await load('constants/routes.ts'), ...await load('constants/navigation.ts'),
    ...await load('features/customers/api/customersApi.ts'),
    ...await load('features/customers/api/customerStatusApi.ts'),
    ...await load('features/areas/api/areasApi.ts'),
    ...await load('features/dashboard/components/RoleWorkspaces.tsx'),
    ...await load('features/notifications/utils/notificationTarget.ts'),
    ...await load('features/contracts/components/AppendixReviewComparison.tsx'),
    renderRoute(path, user) {
      setUser(user);
      return renderToString(React.createElement(StaticRouter, { location: path }, React.createElement(AppRoutes)));
    },
    renderProbe(user) {
      setUser(user);
      return renderToString(React.createElement(StaticRouter, { location: '/hop-dong' },
        React.createElement(BusinessRoute, { permission: 'contracts.view', label: 'Hợp đồng' },
          React.createElement('p', null, 'business-screen-mounted'))));
    },
  };
}

const api = await harness('api');

test('signing decline notification opens the contract or appendix signing progress for viewers only', () => {
  const viewer = { permissions: new Set(['contracts.view']) };
  const item = { kind: 'SigningDeclined', recordType: 'Contract', recordId: 'document-uuid', recordTitle: 'Title', recordCode: 'HD-000001' };
  assert.equal(api.notificationTarget(item, viewer, false)?.path, '/hop-dong/HD-000001/ky-ket');
  assert.equal(api.notificationTarget({ ...item, recordCode: 'PL-000002' }, viewer, false)?.path, '/phu-luc/PL-000002/ky-ket');
  assert.equal(api.notificationTarget(item, { permissions: new Set() }, false), null);
  assert.equal(api.notificationTarget({ ...item, recordCode: null }, viewer, false), null);
});

test('customer invitation and completed signing notifications open the signing progress', () => {
  const viewer = { permissions: new Set(['contracts.view']) };
  for (const kind of ['SigningInvited', 'SigningCompleted']) {
    const item = { kind, recordType: 'Contract', recordId: 'document-uuid', recordTitle: 'Title', recordCode: 'PL-000002' };
    assert.equal(api.notificationTarget(item, viewer, false)?.path, '/phu-luc/PL-000002/ky-ket');
  }
});

test('official price notification opens the price list for the Chief Accountant', () => {
  const item = { kind: 'Generic', recordType: 'PriceList', recordId: 'price-uuid', recordTitle: 'BG-000001' };
  const user = (code, ...permissions) => ({ primaryRole: { code }, permissions: new Set(permissions) });
  assert.equal(api.notificationTarget(item, user('TP_KTOAN', 'prices.view'), false)?.path, '/bang-gia/BG-000001');
  assert.equal(api.notificationTarget({ ...item, recordTitle: null }, user('TP_KTOAN', 'prices.view'), false), null);
  assert.equal(api.notificationTarget(item, user('TP_KTOAN'), false), null);
});

test('signing notifications open assigned signing queue and still require contract view permission', () => {
  for (const kind of ['SigningAssigned', 'SigningReady']) {
    const item = { kind, recordType: 'Contract', recordId: 'document-uuid', recordTitle: 'Title' };
    assert.equal(api.notificationTarget(item, { permissions: new Set(['contracts.view']) }, false)?.path, api.ROUTES.signingInbox);
    assert.equal(api.notificationTarget(item, { permissions: new Set() }, false), null);
  }
});

test('cancellation notifications open the request on contract or appendix details', () => {
  const viewer = { permissions: new Set(['contracts.view']) };
  const item = { kind: 'CancellationRequest', recordType: 'Contract', recordId: 'document-uuid', recordCode: 'HD-000001' };
  assert.equal(api.notificationTarget(item, viewer)?.path, '/hop-dong/HD-000001#de-nghi-huy');
  assert.equal(api.notificationTarget({ ...item, recordCode: 'PL-000002' }, viewer)?.path, '/phu-luc/PL-000002#de-nghi-huy');
  assert.equal(api.notificationTarget(item, { permissions: new Set() }), null);
});

test('price list review notifications open the shared approval screens for approvers', () => {
  const item = { kind: 'General', recordType: 'PriceList', recordId: 'price-uuid', recordTitle: 'BG-000001', recordCode: 'BG-000001' };
  const chair = { primaryRole: { code: 'TGD' }, permissions: new Set(['approvals.assign', 'approvals.approve']) };
  assert.equal(api.notificationTarget({ ...item, kind: 'ReviewAssignmentRequired' }, chair)?.path, api.ROUTES.approvalAssignments);
  assert.equal(api.notificationTarget(item, chair)?.path, api.approvalReviewPath('price-uuid', 'board'));
  const legal = { primaryRole: { code: 'NV_PC' }, permissions: new Set(['approvals.review-legal']) };
  assert.equal(api.notificationTarget(item, legal)?.path, api.approvalReviewPath('price-uuid', 'legal'));
  const sales = { primaryRole: { code: 'NV_KD' }, permissions: new Set(['prices.manage', 'contracts.view']) };
  assert.equal(api.notificationTarget(item, sales)?.path, '/bang-gia/BG-000001');
});

hooks.deregister();
const user = {
  id: 'd14a4fc3-7a75-47a1-8093-dca852923864', username: 'synthetic-manager', fullName: 'Test Manager',
  email: 'test@example.invalid', department: 'KD', roles: ['TP_KD'], mustChangePassword: false,
  primaryRole: { name: 'Trưởng phòng Kinh doanh' },
  departmentInfo: { name: 'Kinh doanh', workspace: 'kinh-doanh' },
  signedInAt: new Date().toISOString(), permissions: new Set(),
};
const authResult = {
  accessToken: 'synthetic-access-token', accessTokenExpiresAt: new Date(Date.now() + 600000).toISOString(),
  signedInAt: user.signedInAt, idleExpiresAt: new Date(Date.now() + 1800000).toISOString(),
  expiresAt: new Date(Date.now() + 28800000).toISOString(), previousLogin: null,
  user: { ...user, permissions: [] },
};
const routes = [
  ['/khach-hang', 'customers.view'], ['/khach-hang/tao-moi', 'customers.create'],
  ['/khach-hang/uy-quyen', 'customers.change-status'],
  ['/khach-hang/KH-001', 'customers.view'], ['/khach-hang/KH-001/chinh-sua', 'customers.update'],
  ['/khach-hang/KH-001/tam-ngung', 'customers.view'], ['/khach-hang/KH-001/kich-hoat-lai', 'customers.view'],
  ['/khu-vuc', 'areas.view'], ['/khu-vuc/tra-cuu', 'areas.view'], ['/khu-vuc/so-do', 'areas.view'],
  ['/khu-vuc/tao-moi', 'areas.create'], ['/khu-vuc/KV-001', 'areas.view'], ['/khu-vuc/KV-001/chinh-sua', 'areas.update'],
  ['/hop-dong', 'contracts.view'], ['/hop-dong/tao-moi', 'contracts.create'],
  ['/hop-dong/can-chinh-sua', 'contracts.create'], ['/hop-dong/HD-2026-001', 'contracts.view'],
  ['/hop-dong/HD-2026-001/chinh-sua', 'contracts.create'], ['/hop-dong/HD-2026-001/tien-do', 'contracts.view'],
  ['/phe-duyet/cho-duyet', 'approvals.approve'], ['/phe-duyet/cho-ra-soat', 'approvals.review-legal'],
  ['/phe-duyet/da-ra-soat', 'approvals.review-legal'], ['/phe-duyet/cho-phe-duyet', 'approvals.approve'],
  ['/phe-duyet/tien-do', 'approvals.track'], ['/phe-duyet/phan-cong', 'approvals.assign'],
];

test('customer notifications resolve the customer code and verify current access before opening', async t => {
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  const item = { recordType: 'Customer', recordId: 'customer-uuid', recordTitle: 'KH-000123', kind: 'General' };
  const viewer = { permissions: new Set(['customers.view']) };
  let requested;
  globalThis.fetch = async path => { requested = path;
    return new Response(JSON.stringify(path.endsWith('/auth/login') ? authResult : { code: item.recordTitle }), { status: 200 }); };
  await api.loginHttp({ identifier: 'synthetic', password: 'synthetic' });
  const target = api.notificationTarget(item, viewer);
  assert.equal(target.path, '/khach-hang/KH-000123');
  await target.verify();
  assert.equal(requested, '/api/v1/customers/KH-000123');
  assert.deepEqual(api.notificationTarget(item, { permissions: new Set() }), { path: '/phe-duyet/phoi-hop' });
  assert.equal(api.notificationTarget({ ...item, recordTitle: '../hop-dong' }, viewer), null);
  globalThis.fetch = async () => new Response(JSON.stringify({ code: 'NOT_FOUND' }), { status: 404 });
  await assert.rejects(target.verify, { code: 'NOT_FOUND' });
});

test('customer duplicate API keeps scoped reference and handles a hidden duplicate without inventing a link', async t => {
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  const taxCode = '0123456789';
  const cases = [
    { code: 'KH-000123', name: 'Visible customer', taxCode, status: 'active' },
    { code: 'KH-000124', name: 'Suspended customer', taxCode, status: 'suspended' },
    null,
  ];
  let responseExisting;
  globalThis.fetch = async path => new Response(JSON.stringify(path.endsWith('/auth/login') ? authResult
    : { code: 'DUPLICATE_TAX_CODE', existing: responseExisting }), { status: path.endsWith('/auth/login') ? 200 : 409 });
  await api.loginHttp({ identifier: 'synthetic', password: 'synthetic' });
  for (responseExisting of cases) {
    await assert.rejects(api.customersApi.create({ userId: user.id, signedInAt: user.signedInAt,
      idempotencyKey: 'duplicate-test', draft: { taxCode } }), error => {
      assert.equal(error.code, 'DUPLICATE_TAX_CODE');
      assert.deepEqual(error.existing, responseExisting ?? { taxCode });
      return true;
    });
  }
});

test('customer conflict API preserves the latest version from the shared business error response', async t => {
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  api.acceptAuth(authResult);
  const latest = { code: 'KH-000123', version: 4, createdAt: '2026-11-01T00:00:00Z',
    history: [{ by: 'Other staff', at: '2026-11-08T00:00:00Z' }] };
  globalThis.fetch = async () => new Response(JSON.stringify({ code: 'CONFLICT', latest }), { status: 409 });
  await assert.rejects(api.customersApi.update({ code: latest.code, baseVersion: 3,
    idempotencyKey: 'stale-edit', draft: {}, reason: 'Update' }), error => {
    assert.equal(error.code, 'CONFLICT');
    assert.deepEqual(error.conflict, { latest, updatedBy: 'Other staff', updatedAt: '2026-11-08T00:00:00Z' });
    return true;
  });
});

test('suspension API sends the reviewed snapshot with CSRF and never trusts browser actor or falls back on missing sources', async t => {
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  api.acceptAuth(authResult);
  const calls = [];
  globalThis.fetch = async (path, options) => {
    calls.push({ path, options });
    return new Response(JSON.stringify({ code: 'REVIEW_INCOMPLETE', sources: ['operations_jobs'] }), { status: 503 });
  };
  await assert.rejects(api.customerStatusApi.suspend({ userId: 'untrusted-actor', signedInAt: 'untrusted-time',
    idempotencyKey: 'suspend-request', code: 'KH-000123', baseVersion: 4, reasonGroup: 'KHAC', reason: 'Tạm ngưng',
    evidence: [], plan: [], coordinationNote: '', reviewToken: 'server-review-token' }), error => error.code === 'REVIEW_INCOMPLETE');
  assert.equal(calls.length, 1);
  assert.ok(calls[0].path.endsWith('/customers/KH-000123/suspend'));
  const headers = new Headers(calls[0].options.headers);
  assert.equal(headers.get('Idempotency-Key'), 'suspend-request'); assert.equal(headers.get('X-QTKD-CSRF'), '1');
  const body = JSON.parse(calls[0].options.body);
  assert.equal(body.reviewToken, 'server-review-token'); assert.equal(body.baseVersion, 4);
  assert.equal(body.userId, undefined); assert.equal(body.signedInAt, undefined);
});

function ignoreStaticRedirectWarning(t) {
  const warn = console.warn;
  t.mock.method(console, 'warn', (...args) => {
    // Static rendering cannot execute Navigate effects. These cases assert that children are blocked.
    if (String(args[0]).startsWith('<Navigate> must not be used on the initial render')) return;
    warn(...args);
  });
}

test('API identity opens customer and approval routes while business routes without an API stay blocked', t => {
  ignoreStaticRedirectWarning(t);
  api.acceptAuth(authResult);
  for (const [path, permission] of routes) {
    const html = api.renderRoute(path, { ...user, permissions: new Set([permission]) });
    if (path.startsWith('/khach-hang')) {
      assert.ok(!html.includes('Chức năng chưa sẵn sàng'), path);
      if (path.endsWith('/tam-ngung')) assert.ok(!html.includes('Chức năng tạm ngưng chưa sẵn sàng'), path);
      assert.ok(!html.includes('Vận tải Hoàng Long'), 'API route must not render the prototype customer');
    } else if (['/phe-duyet/cho-duyet', '/phe-duyet/cho-ra-soat', '/phe-duyet/da-ra-soat', '/phe-duyet/cho-phe-duyet'].includes(path)) {
      assert.ok(!html.includes('Chức năng chưa sẵn sàng'), path);
      if (path === '/phe-duyet/cho-ra-soat') {
        for (const tab of ['Chờ rà soát', 'Hủy / chấm dứt', 'Đã rà soát']) assert.ok(html.includes(tab), path);
      } else if (path !== '/phe-duyet/da-ra-soat') {
        assert.ok(html.includes('Chỉ gồm hồ sơ mà bạn là người được giao chính thức'), path);
      }
    } else if (path === '/phe-duyet/phan-cong') {
      // SYS-CTR-10 đã nối BE: render màn thật, không phải placeholder.
      assert.ok(!html.includes('Chức năng chưa sẵn sàng'), path);
      assert.ok(html.includes('Phân công người duyệt'), path);
    } else if (path.startsWith('/khu-vuc') || path.startsWith('/hop-dong') || path === '/phe-duyet/tien-do') {
      // Phân hệ Khu vực (ARE), Hợp đồng (CTR) và theo dõi tiến độ đã nối BE: render màn thật.
      assert.ok(!html.includes('Chức năng chưa sẵn sàng'), path);
    } else {
      assert.ok(html.includes('Chức năng chưa sẵn sàng'), path);
      assert.ok(html.includes('Bạn vẫn đang đăng nhập'), path);
    }
    assert.equal(api.apiAuthState().user.id, user.id);
  }
});

test('permission rejection takes precedence over unavailable content and preserves API auth', t => {
  ignoreStaticRedirectWarning(t);
  api.acceptAuth(authResult);
  for (const [path] of routes) {
    const html = api.renderRoute(path, user);
    assert.ok(!html.includes('Chức năng chưa sẵn sàng'), path);
    assert.equal(api.apiAuthState().user.id, user.id);
  }
  assert.ok(!api.renderProbe(user).includes('business-screen-mounted'));
});

test('operations sidebar shows A4 actions only to an area manager', () => {
  const groups = api.WORKSPACE_NAV['khai-thac'];
  const visibleTo = permissions => groups
    .map(group => ({ ...group, items: group.items.filter(item => !item.permission || permissions.has(item.permission)) }))
    .filter(group => group.items.length > 0);
  const staffGroups = visibleTo(new Set(['areas.view', 'areas.create', 'areas.update']));
  const managerGroups = visibleTo(new Set(['areas.view', 'areas.create', 'areas.update', 'areas.manage']));
  const staff = staffGroups.flatMap(group => group.items.map(item => item.label));
  const manager = managerGroups.flatMap(group => group.items.map(item => item.label));

  assert.ok(!staff.includes('Đổi khu vực cha'));
  assert.ok(!staff.includes('Phân công nhân sự'));
  assert.ok(manager.includes('Đổi khu vực cha'));
  assert.ok(manager.includes('Phân công nhân sự'));
  assert.deepEqual(staffGroups.map(group => group.title), ['KHU VỰC']);
  assert.deepEqual(managerGroups.map(group => group.title), ['KHU VỰC', 'QUẢN LÝ KHU VỰC']);
});

test('legal sidebar guards the assignment page with its permission', () => {
  const legalItems = api.WORKSPACE_NAV['phap-che'].flatMap(group => group.items);
  const assignment = legalItems.find(item => item.path === '/phe-duyet/phan-cong');
  assert.equal(assignment.permission, 'approvals.assign');
});

test('API session verification uses BE for a real UUID and still ends expired or disabled sessions', async t => {
  const originalFetch = globalThis.fetch;
  const originalWindow = globalThis.window;
  globalThis.window = new EventTarget();
  t.after(() => { globalThis.fetch = originalFetch; globalThis.window = originalWindow; });
  const calls = [];
  const ended = [];
  window.addEventListener('qtkd:session-ended', event => ended.push(event.detail));
  for (const status of ['active', 'disabled', 'expired']) {
    globalThis.fetch = async path => {
      calls.push(path);
      if (path.endsWith('/auth/login')) return new Response(JSON.stringify(authResult), {
        status: 200, headers: { 'Content-Type': 'application/json' },
      });
      return new Response(JSON.stringify(status === 'active' ? { ...authResult, status: 'active' } : { code: status }), {
        status: status === 'active' ? 200 : 401, headers: { 'Content-Type': 'application/json' },
      });
    };
    await api.authApi.login({ identifier: 'synthetic', password: 'synthetic' });
    const check = await api.authApi.checkSession(user.id, user.signedInAt);
    assert.equal(check.status, status);
    if (status === 'active') assert.equal(api.apiAuthState().user.id, user.id);
    else assert.equal(api.apiAuthState(), null);
  }
  assert.deepEqual(ended, ['disabled', 'expired']);
  assert.ok(calls.includes('/api/v1/auth/session'));
});

test('API login omits the remaining attempt count when the server returns null', async t => {
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  globalThis.fetch = async path => {
    assert.equal(path, '/api/v1/auth/login');
    return Response.json({ code: 'INVALID_CREDENTIALS', remainingAttempts: null, lockedUntil: null }, { status: 401 });
  };

  await assert.rejects(api.authApi.login({ identifier: 'synthetic', password: 'synthetic' }), error => {
    assert.equal(error.code, 'INVALID_CREDENTIALS');
    assert.equal(error.remainingAttempts, undefined);
    return true;
  });
});

test('API mode opens password recovery and calls the real send, verify and reset adapter', async t => {
  assert.match(api.renderRoute(api.ROUTES.forgotPassword, null), /Quên mật khẩu/);
  const originalFetch = globalThis.fetch;
  t.after(() => { globalThis.fetch = originalFetch; });
  const identifier = 'synthetic-user';
  const resetToken = 'synthetic-reset-token';
  const dispatch = { expiresAt: 1234, resendAvailableAt: 567 };
  const verified = { resetToken, accountLabel: 'test@example.invalid' };
  const requests = [
    ['send', { identifier }, 202, dispatch],
    ['verify', { identifier, code: '123456' }, 400, { code: 'INVALID_CODE' }],
    ['verify', { identifier, code: '123456' }, 200, verified],
    ['reset', { resetToken, newPassword: 'Synthetic@123' }, 200, { identifier }],
  ];
  globalThis.fetch = async (path, init) => {
    const [action, body, status, response] = requests.shift();
    assert.equal(path, `/api/v1/auth/password/recovery/${action}`);
    assert.deepEqual(JSON.parse(init.body), body);
    return new Response(JSON.stringify(response), { status });
  };

  assert.deepEqual(await api.passwordRecoveryApi.sendOtp(identifier), dispatch);
  await assert.rejects(api.passwordRecoveryApi.verifyOtp(identifier, '123456'), { name: 'RecoveryError', code: 'INVALID_CODE' });
  assert.deepEqual(await api.passwordRecoveryApi.verifyOtp(identifier, '123456'), verified);
  assert.deepEqual(await api.passwordRecoveryApi.resetPassword({ resetToken, newPassword: 'Synthetic@123' }), { identifier });
  assert.equal(requests.length, 0);
});

test('approval adapter sends snapshot and idempotency key with bearer and never sends a client actor', async t => {
  const originalFetch = globalThis.fetch;
  const previousWindow = globalThis.window;
  globalThis.window = new EventTarget();
  t.after(() => { globalThis.fetch = originalFetch; globalThis.window = previousWindow; });
  const calls = [];
  globalThis.fetch = async (path, init) => {
    if (path.endsWith('/auth/login')) return new Response(JSON.stringify(authResult), { status: 200 });
    calls.push({ path, headers: new Headers(init.headers), body: init.body ? JSON.parse(init.body) : null });
    return new Response(JSON.stringify({ document: { status: 'under-review' } }), { status: 200 });
  };
  await api.loginHttp({ identifier: 'synthetic', password: 'synthetic' });
  const expected = { roundId: 'round-1', stepId: 'step-1', viewedVersion: 3, step: 'legal' };
  await api.approvalApi.decide(user.id, { ...expected, decision: 'approve', comment: 'Valid conclusion' }, 'stable-key');
  await api.approvalApi.handoff(user.id, expected, 'handoff-key');
  await api.approvalApi.retry(user.id, 'legal', 'retry-key');
  assert.equal(calls[0].path, `/api/v1/approvals/contracts/${user.id}/decisions`);
  assert.equal(calls[0].headers.get('Idempotency-Key'), 'stable-key');
  assert.equal(calls[0].headers.get('Authorization'), 'Bearer synthetic-access-token');
  assert.equal(calls[0].headers.get('X-QTKD-CSRF'), '1');
  assert.deepEqual(calls[0].body, { ...expected, decision: 'approve', comment: 'Valid conclusion' });
  assert.equal(calls[1].path, `/api/v1/approvals/contracts/${user.id}/handoff`);
  assert.equal(calls[2].path, `/api/v1/approvals/contracts/${user.id}/pending-task/retry?step=legal`);
  for (const call of calls) assert.ok(!('userId' in call.body));
});

function reviewFixture(role = 'TP_KD') {
  const actor = { id: role, roles: [role], permissions: new Set(['approvals.approve', 'approvals.review-legal']) };
  const keys = ['sales', 'legal', 'board'];
  const assignees = ['TP_KD', 'NV_PC', 'GD'];
  const steps = keys.map((key, i) => ({ id: key, key, order: i + 1, assigneeId: assignees[i], assigneeName: assignees[i],
    state: i === 0 ? 'pending-accept' : 'waiting', decision: null, reviewedVersion: null, requiresHandoff: key === 'legal' }));
  const contract = { id: 'contract-uuid', code: 'HD-000010', status: 'submitted', version: 3,
    rounds: [{ id: 'round-1', no: 1, result: 'in-progress', contractVersion: 3, steps: structuredClone(steps) }] };
  const doc = { id: contract.id, code: contract.code, roundId: 'round-1', roundNo: 1, version: 3, submittedVersion: 3, roundResult: 'in-progress', status: 'submitted', steps };
  return { actor, contract, doc };
}

test('detail review exposes sales acceptance only for the assigned reviewer on the displayed version', () => {
  const { actor, contract, doc } = reviewFixture();
  assert.equal(api.approvalView(contract, actor, doc).kind, 'accept');
  assert.equal(api.approvalView({ ...contract, version: 2 }, actor, doc).kind, 'stale');
  assert.equal(api.approvalView(contract, actor, { ...doc, roundId: 'new-round' }).kind, 'stale');
  assert.equal(api.approvalView(contract, { ...actor, permissions: new Set() }, doc).kind, 'info');
  assert.equal(api.approvalView(contract, { ...actor, id: 'different-manager' }, doc).kind, 'info');
});

test('legal approval has no separate handoff and the board step opens directly for its approver', () => {
  const f = reviewFixture('NV_PC');
  assert.equal(api.approvalView(f.contract, f.actor, f.doc).kind, 'info');
  f.doc.status = 'under-review'; f.doc.steps[0] = { ...f.doc.steps[0], state: 'done', decision: 'approve', reviewedVersion: 3 };
  f.doc.steps[1].state = 'reviewing';
  assert.equal(api.approvalView(f.contract, f.actor, f.doc).kind, 'decide');
  f.doc.steps[1] = { ...f.doc.steps[1], state: 'done', decision: 'approve', reviewedVersion: 3 };
  assert.equal(api.approvalView(f.contract, f.actor, f.doc).kind, 'info');
  const board = { ...f.actor, id: 'GD', roles: ['GD'] };
  assert.equal(api.approvalView(f.contract, board, f.doc).kind, 'info');
  f.doc.steps[2].state = 'reviewing';
  assert.equal(api.approvalView(f.contract, board, f.doc).kind, 'decide');
  assert.ok(api.signsToApprove(f.doc, 'board'));
  assert.ok(!api.signsToApprove({ ...f.doc, documentType: 'price' }, 'board'));
  f.doc.steps[0].reviewedVersion = 2;
  assert.equal(api.approvalView(f.contract, board, f.doc).kind, 'info');
});

test('high value documents go to the deputy director first and the general director signs last', () => {
  const f = reviewFixture('GD');
  const done = { state: 'done', decision: 'approve', reviewedVersion: 3 };
  f.doc.status = 'under-review';
  f.doc.steps = [{ ...f.doc.steps[0], ...done }, { ...f.doc.steps[1], ...done },
    { ...f.doc.steps[2], id: 'deputy', state: 'reviewing' },
    { id: 'chair', key: 'board', order: 4, assigneeId: null, assigneeName: null, state: 'waiting', decision: null, reviewedVersion: null }];
  f.contract.rounds[0].steps = structuredClone(f.doc.steps);
  const deputy = { ...f.actor, id: 'GD', roles: ['GD'] };
  const chair = { ...f.actor, id: 'TGD', roles: ['TGD'] };
  assert.equal(api.approvalView(f.contract, deputy, f.doc).kind, 'decide');
  assert.ok(!api.signsToApprove(f.doc, 'deputy'));
  assert.match(api.approvalView(f.contract, chair, f.doc).message, /Chưa đến lượt Tổng Giám đốc ký duyệt/);
  assert.deepEqual(f.doc.steps.map(step => api.stepLabel(step, f.doc.steps)).slice(2), ['Phó Giám đốc duyệt', 'Tổng Giám đốc ký duyệt']);

  f.doc.steps[2] = { ...f.doc.steps[2], ...done };
  f.doc.steps[3] = { ...f.doc.steps[3], assigneeId: 'TGD', assigneeName: 'TGD', state: 'reviewing' };
  f.contract.rounds[0].steps = structuredClone(f.doc.steps);
  assert.equal(api.approvalView(f.contract, chair, f.doc).kind, 'decide');
  assert.ok(api.signsToApprove(f.doc, 'chair'));
  assert.match(api.approvalView(f.contract, deputy, f.doc).message, /Bước Tổng Giám đốc ký duyệt sẽ tiếp tục/);
});

test('unassigned, concluded and new manager roles produce explicit read-only states', () => {
  const f = reviewFixture('NV_PC');
  f.contract.rounds[0].steps[1].assigneeId = null;
  assert.match(api.approvalView(f.contract, f.actor, f.doc).message, /Chưa đến lượt/);
  f.contract.rounds[0].steps[1].state = 'unassigned';
  assert.match(api.approvalView(f.contract, f.actor, f.doc).message, /chờ phân công/);
  f.contract.rounds[0].result = 'revision';
  assert.match(api.approvalView(f.contract, f.actor, f.doc).message, /đã kết thúc/);
  assert.equal(api.approvalStepFor({ roles: ['TP_PC'] }), 'legal');
  assert.equal(api.approvalStepFor({ roles: ['TGD'] }), 'board');
  assert.equal(api.approvalStepFor({ roles: ['NV_KD'] }), undefined);
});

test('appendix review opens the appendix page and shows the parent comparison', () => {
  assert.equal(api.documentDetailPath({ code: 'PL-1', documentType: 'appendix' }), '/phu-luc/PL-1');
  assert.equal(api.documentDetailPath({ code: 'HD-1', documentType: 'contract' }), api.ROUTES.contractDetail('HD-1'));
  assert.equal(api.documentDetailPath({ code: 'HD-1' }), api.ROUTES.contractDetail('HD-1'));
  assert.match(api.approvalError(new api.ApiError(409, 'APPENDIX_PARENT_UNAVAILABLE')), /hợp đồng gốc/);
  const appendix = {
    parent: { id: 'p', code: 'HD-1', title: 'Gốc', status: 'active', startDate: '2026-01-01', endDate: '2028-12-31', value: 1000,
      content: '', services: [{ name: 'Bốc xếp', area: 'Bến 1', unit: 'tấn' }] },
    adjustmentTypes: ['terms', 'services'], effectiveFrom: '2027-01-01', applicableUntil: null, originalEndDate: null, newContractEndDate: null,
    serviceChanges: [{ operation: 'add', service: 'Lưu kho', area: 'Bến 2' }], termsBefore: 'Thanh toán 30 ngày', termsAfter: 'Thanh toán 15 ngày', otherName: null, otherBefore: null, otherAfter: null, reason: 'x',
    related: [{ code: 'PL-0', title: 'Cũ', status: 'signed', adjustmentTypes: ['terms'], effectiveFrom: '2026-06-01', appliesUntil: null, overlaps: true }],
  };
  const render = showRelated => renderToString(React.createElement(StaticRouter, { location: '/' },
    React.createElement(api.AppendixReviewComparison, { appendix, showRelated })));
  const sales = render(false);
  assert.match(sales, /Thanh toán 30 ngày/); assert.match(sales, /Thanh toán 15 ngày/);
  assert.match(sales, /Thêm: Lưu kho · Bến 2/);
  assert.doesNotMatch(sales, /PL-0/);
  const legal = render(true);
  assert.match(legal, /PL-0/); assert.match(legal, /Chồng lấn/);
});

test('every menu entry opens a real screen', async t => {
  ignoreStaticRedirectWarning(t);
  const { WORKSPACE_NAV, ACCOUNT_NAV, COORDINATION_INBOX } = await import(new URL('constants/navigation.ts?authMode=api', sourceRoot));
  api.acceptAuth(authResult);
  const items = [...Object.values(WORKSPACE_NAV).flatMap(groups => groups.flatMap(group => group.items)), ...Object.values(ACCOUNT_NAV), COORDINATION_INBOX];
  const permissions = new Set(items.flatMap(item => item.permission ?? []));
  const missing = items.map(item => item.path.split('?')[0]).filter(path =>
    api.renderRoute(path, { ...user, permissions }).includes('placeholder-page'));
  assert.deepEqual([...new Set(missing)], []);
});
