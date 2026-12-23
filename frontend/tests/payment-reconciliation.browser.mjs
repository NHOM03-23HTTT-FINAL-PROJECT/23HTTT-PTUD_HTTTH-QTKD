// Run from frontend after npm run build: node --test tests/payment-reconciliation.browser.mjs
// QTKD_PLAYWRIGHT_PACKAGE and QTKD_BROWSER_PATH follow the existing browser test scripts.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { test } from 'node:test';
import { preview } from 'vite';

const { chromium } = createRequire(import.meta.url)(process.env.QTKD_PLAYWRIGHT_PACKAGE || 'playwright');

test('reconciliation failure stays on the form, then success opens the creator’s submit action', async t => {
  const server = await preview({ configFile: false, preview: { host: '127.0.0.1', port: 0 } });
  t.after(() => server.httpServer.close());
  const browser = await chromium.launch({ executablePath: process.env.QTKD_BROWSER_PATH });
  t.after(() => browser.close());
  const page = await browser.newPage();
  page.setDefaultTimeout(6000);
  const user = {
    id: 'creator', username: 'accountant', fullName: 'Kế toán', department: 'KTOAN',
    roles: ['NV_KTOAN'], permissions: ['payments.view', 'payments.create', 'payments.reconcile'],
  };
  const now = new Date().toISOString();
  const expires = new Date(Date.now() + 1800000).toISOString();
  const session = {
    status: 'active', user, signedInAt: now, idleExpiresAt: expires, expiresAt: expires,
    accessToken: 'test', accessTokenExpiresAt: expires,
  };
  const statement = {
    id: 'statement', code: 'BTT-2026-001', contractCode: 'HD-001', billingPeriod: '2026-10',
    status: 'Reconciled', customerName: 'Khách hàng', lines: [], subtotal: 100, taxAmount: 0, totalAmount: 100,
    createdBy: user.fullName, createdById: user.id, createdAt: now, checks: [], warnings: [],
    source: { volumeRevision: 1, priceList: 'BG-001', priceListFrom: '2026-01-01' },
    reconciliation: { volume: null, priceConfirmedAt: now, sentToCustomerAt: now, customerResult: 'Agreed' },
    approval: { canSubmit: true, rounds: [], submitBlockers: [] },
  };
  const form = {
    ...statement, status: 'Calculated', priceList: 'BG-001', price: { status: 'Matched', at: now },
    customer: { result: 'Agreed', sentAt: now }, contacts: [], missing: [], history: [],
  };
  const api = '/api/v1/payments/' + statement.code;
  const detail = '/bang-thanh-toan/' + statement.code;
  let submissions = 0;
  await page.route('**/api/v1/**', route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (path.startsWith('/api/v1/auth/')) return route.fulfill({ json: session });
    if (path === '/api/v1/notifications/unread-count') return route.fulfill({ json: { count: 0 } });
    if (path === api + '/reconciliation') return route.fulfill({ json: form });
    if (path === api + '/reconciliation/complete' && request.method() === 'POST') {
      if (++submissions === 1) return route.fulfill({ status: 409, json: { code: 'CONFLICT' } });
      return route.fulfill({ json: { ...form, status: 'Reconciled' } });
    }
    if (path === api) return route.fulfill({ json: statement });
    return route.fulfill({ status: 404, json: { code: 'NOT_FOUND' } });
  });

  const origin = 'http://127.0.0.1:' + server.httpServer.address().port;
  await page.goto(origin + detail + '/doi-soat');
  const complete = page.getByRole('button', { name: 'Hoàn tất đối soát', exact: true });
  await complete.click();
  await page.getByText('Chưa lưu được kết quả đối soát').waitFor();
  assert.equal(page.url(), origin + detail + '/doi-soat');
  await complete.click();
  await page.waitForURL(origin + detail);
  const submit = page.getByRole('button', { name: 'Trình duyệt', exact: true });
  await submit.waitFor();
  assert.equal(await submit.isEnabled(), true);
  assert.equal(submissions, 2);
});
