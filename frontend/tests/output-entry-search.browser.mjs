// Run after npm run build with the same Playwright setup as payment-reconciliation.browser.mjs.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { test } from 'node:test';
import { preview } from 'vite';

const { chromium } = createRequire(import.meta.url)(process.env.QTKD_PLAYWRIGHT_PACKAGE || 'playwright');

test('output entry searches eligible customers and contracts without changing the selection while typing', async t => {
  const server = await preview({ configFile: false, preview: { host: '127.0.0.1', port: 0 } });
  t.after(() => server.httpServer.close());
  const browser = await chromium.launch({ executablePath: process.env.QTKD_BROWSER_PATH });
  t.after(() => browser.close());
  const page = await browser.newPage();
  page.setDefaultTimeout(6000);
  const now = new Date().toISOString();
  const expires = new Date(Date.now() + 1800000).toISOString();
  const session = {
    status: 'active', signedInAt: now, idleExpiresAt: expires, expiresAt: expires,
    accessToken: 'test', accessTokenExpiresAt: expires,
    user: { id: 'staff', username: 'staff', fullName: 'Khai thác', department: 'KT',
      roles: ['NV_KT'], permissions: ['outputs.view', 'outputs.create'] },
  };
  const ocean = 'Công ty TNHH Vận tải biển Đại Dương Việt';
  const contracts = [
    { id: 'a', code: 'HD-101', customerId: 'one', customer: ocean },
    { id: 'b', code: 'HD-102', customerId: 'one', customer: ocean },
    { id: 'c', code: 'HD-203', customerId: 'two', customer: 'Minh Phát' },
  ];
  let draft = null;
  const checks = [];
  await page.route('**/api/v1/**', route => {
    const request = route.request();
    const { pathname, searchParams } = new URL(request.url());
    if (pathname.startsWith('/api/v1/auth/')) return route.fulfill({ json: session });
    if (pathname.endsWith('/notifications/unread-count')) return route.fulfill({ json: { count: 0 } });
    if (pathname.endsWith('/drafts/output-new')) {
      if (request.method() === 'GET') return route.fulfill({ json: { draft } });
      return route.fulfill({ json: { version: 1 } });
    }
    if (pathname.endsWith('/outputs/entry-options')) {
      const contractId = searchParams.get('contractId');
      const services = contractId === 'b' ? [{ id: 's', label: 'Lưu kho', unit: 'Tấn' }] : [];
      const pairs = services.map(service => ({ serviceId: service.id, areaId: null }));
      return route.fulfill({ json: { contracts, contractId, services, areas: [], pairs } });
    }
    if (pathname.endsWith('/outputs/check')) {
      checks.push(request.postData());
      return route.fulfill({ json: { lines: [{ index: 0, error: null, missingPrice: false }] } });
    }
    return route.fulfill({ status: 404, json: { code: 'NOT_FOUND' } });
  });
  const url = 'http://127.0.0.1:' + server.httpServer.address().port + '/san-luong/ghi-nhan';
  const customer = page.getByRole('combobox', { name: 'Khách hàng', exact: true });
  const contract = page.getByRole('combobox', { name: 'Hợp đồng', exact: true });
  const options = page.getByRole('listbox').getByRole('option');
  // Open the link before editing, since a newer local draft takes precedence.
  await page.goto(url + '?contract=HD-203');
  await page.locator('input[value="HD-203"]').waitFor();
  assert.equal(await customer.inputValue(), 'Minh Phát');
  await page.goto(url);
  await customer.click();
  await customer.fill('dai DUONG');
  assert.deepEqual(await options.allTextContents(), [ocean]);
  assert.equal(await customer.evaluate(input => input.validity.valid), false);
  await customer.press('Enter');
  assert.equal(await customer.inputValue(), ocean);
  await customer.pressSequentially('minh');
  assert.deepEqual(await options.allTextContents(), ['Minh Phát']);
  await customer.press('Escape');
  await contract.click();
  assert.equal(await options.count(), 2);
  await contract.fill('203');
  await page.getByText('Không tìm thấy kết quả.').waitFor();
  await contract.press('Enter');
  await contract.fill('hd-10');
  await contract.press('ArrowDown');
  const updated = page.waitForRequest('**/outputs/entry-options?contractId=b');
  await contract.press('Enter');
  assert.equal(await contract.inputValue(), 'HD-102');
  await updated;
  await customer.click();
  await customer.fill('minh');
  await customer.press('Escape');
  assert.equal(await customer.inputValue(), ocean);
  assert.equal(await contract.inputValue(), 'HD-102');
  await customer.click();
  await customer.fill('MINH PHÁT');
  await options.click();
  assert.equal(await contract.inputValue(), '');
  await page.getByRole('button', { name: 'Xóa lựa chọn khách hàng' }).click();
  await page.setViewportSize({ width: 390, height: 844 });
  await contract.click();
  await contract.fill('đại dương');
  assert.equal(await options.count(), 2);
  await options.first().click();
  assert.equal(await customer.inputValue(), ocean);
  assert.equal(await contract.inputValue(), 'HD-101');
  await page.getByRole('button', { name: 'Xóa lựa chọn hợp đồng' }).click();
  assert.equal(await contract.inputValue(), '');
  assert.equal(await customer.inputValue(), ocean);

  await page.setViewportSize({ width: 1280, height: 800 });
  draft = { version: 1, savedAt: new Date().toISOString(), stale: false, values: { customer: 'one', contract: 'b', period: '2026-10',
    rows: [{ id: 'row', serviceId: 's', areaId: '', unit: 'Tấn', quantity: '1', performedAt: '2026-10-10T09:00', sourceKey: 'CT-1' }] } };
  await page.goto(url);
  await page.locator('input[value="HD-102"]').waitFor();
  assert.equal(await customer.inputValue(), ocean);
  await page.getByRole('button', { name: 'Đóng thông báo' }).click();
  await page.locator('input[type=file]').setInputFiles({ name: 'ct.pdf', mimeType: 'application/pdf', buffer: Buffer.from('mock') });
  const check = page.getByRole('button', { name: 'Kiểm tra dữ liệu' });
  await page.locator('#output-entry:valid').waitFor();
  await contract.click();
  await contract.fill('102');
  await contract.press('Enter');
  assert.equal(await check.isEnabled(), true);
  assert.equal(checks.length, 0);
  await check.click();
  await page.getByText('Rà soát trước khi xác nhận').waitFor();
  assert.equal(checks.length, 1);
  assert.match(checks[0], /"contractId":"b"/);
  await contract.click();
  await contract.fill('101');
  await options.click();
  await page.getByText(/Đã bỏ dịch vụ hoặc khu vực/).waitFor();
  assert.equal(await check.isDisabled(), true);
  assert.equal(await page.getByText('Rà soát trước khi xác nhận').count(), 0);
});
