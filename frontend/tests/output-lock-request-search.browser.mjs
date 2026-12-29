// Run after npm run build with the same Playwright setup as output-entry-search.browser.mjs.
import assert from 'node:assert/strict';
import { mkdir } from 'node:fs/promises';
import { createRequire } from 'node:module';
import path from 'node:path';
import { test } from 'node:test';
import { preview } from 'vite';

const { chromium } = createRequire(import.meta.url)(process.env.QTKD_PLAYWRIGHT_PACKAGE || 'playwright');

test('lock request dialog searches customers and contracts with two-way filtering and resets period checks', async t => {
  const screenshotDir = process.env.QTKD_OUTPUTS_SCREENSHOT_DIR;
  if (screenshotDir) await mkdir(screenshotDir, { recursive: true });
  const capture = async (page, name) => {
    if (screenshotDir) await page.screenshot({ path: path.join(screenshotDir, name) });
  };

  const server = await preview({ configFile: false, preview: { host: '127.0.0.1', port: 0 } });
  t.after(() => server.httpServer.close());
  const browser = await chromium.launch({ executablePath: process.env.QTKD_BROWSER_PATH });
  t.after(() => browser.close());
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  page.setDefaultTimeout(6000);

  const now = new Date().toISOString();
  const expires = new Date(Date.now() + 1800000).toISOString();
  const session = {
    status: 'active', signedInAt: now, idleExpiresAt: expires, expiresAt: expires,
    accessToken: 'test', accessTokenExpiresAt: expires,
    user: { id: 'staff', username: 'demo.operations', fullName: 'Lê Cường Demo', department: 'KT',
      roles: ['NV_KT'], permissions: ['outputs.view', 'outputs.create', 'outputs.submit'] },
  };
  const ocean = 'Công ty TNHH Vận tải biển Đại Dương Việt';
  const minhPhat = 'Công ty Cổ phần Xuất nhập khẩu Minh Phát Á Châu';
  const contracts = [
    { id: 'a', code: 'HD-000101', customerId: 'one', customer: ocean },
    { id: 'b', code: 'HD-000102', customerId: 'one', customer: ocean },
    { id: 'c', code: 'HD-000203', customerId: 'two', customer: minhPhat },
  ];
  const customers = [
    { id: 'one', label: ocean },
    { id: 'two', label: minhPhat },
  ];
  const periodByContract = {
    a: {
      id: 'p-a', contractId: 'a', contractCode: 'HD-000101', customerId: 'one', customer: ocean,
      billingPeriod: '2026-10', revision: 1, submittedRevision: null, submittedBy: null, submittedAt: null,
      status: 'Draft', returnReason: null, lockedAt: null, lockedBy: null, lockedRevision: null,
      canSubmit: false, blockerSummary: { EVIDENCE_MISSING: 1 },
    },
    b: {
      id: 'p-b', contractId: 'b', contractCode: 'HD-000102', customerId: 'one', customer: ocean,
      billingPeriod: '2026-10', revision: 2, submittedRevision: null, submittedBy: null, submittedAt: null,
      status: 'Draft', returnReason: null, lockedAt: null, lockedBy: null, lockedRevision: null,
      canSubmit: true, blockerSummary: {},
    },
    c: {
      id: 'p-c', contractId: 'c', contractCode: 'HD-000203', customerId: 'two', customer: minhPhat,
      billingPeriod: '2026-11', revision: 1, submittedRevision: null, submittedBy: null, submittedAt: null,
      status: 'Draft', returnReason: null, lockedAt: null, lockedBy: null, lockedRevision: null,
      canSubmit: true, blockerSummary: {},
    },
  };
  const detailById = {
    'p-a': {
      period: periodByContract.a,
      lines: [{ id: 'l-a', code: 'SL-2026-000001', service: 'Bốc xếp', status: 'Confirmed', files: [] }],
      warnings: [],
      blockers: ['l-a'],
      groups: [{ serviceId: 's1', areaId: null, service: 'Bốc xếp', areaName: 'Bãi CY-01', unit: 'Container', quantity: 40, count: 1 }],
    },
    'p-b': {
      period: periodByContract.b,
      lines: [{ id: 'l-b', code: 'SL-2026-000002', service: 'Lưu kho', status: 'Confirmed', files: [{ id: 'f1', name: 'ct.pdf', size: 100, uploadedAt: now }] }],
      warnings: [],
      blockers: [],
      groups: [{ serviceId: 's2', areaId: null, service: 'Lưu kho', areaName: 'Kho CFS-02', unit: 'Tấn', quantity: 120, count: 1 }],
    },
    'p-c': {
      period: periodByContract.c,
      lines: [{ id: 'l-c', code: 'SL-2026-000003', service: 'Vận chuyển', status: 'Confirmed', files: [{ id: 'f2', name: 'vc.pdf', size: 100, uploadedAt: now }] }],
      warnings: [],
      blockers: [],
      groups: [{ serviceId: 's3', areaId: null, service: 'Vận chuyển', areaName: 'Cầu bến B1', unit: 'Chuyến', quantity: 18, count: 1 }],
    },
  };
  const submittedIds = [];

  await page.route('**/api/v1/**', route => {
    const request = route.request();
    const { pathname, searchParams } = new URL(request.url());
    if (pathname.startsWith('/api/v1/auth/')) return route.fulfill({ json: session });
    if (pathname.endsWith('/notifications/unread-count')) return route.fulfill({ json: { count: 0 } });
    if (pathname.endsWith('/outputs/options')) {
      return route.fulfill({ json: { contracts, services: [], areas: [] } });
    }
    if (pathname === '/api/v1/outputs/periods' && searchParams.get('paged') === 'true') {
      const items = Object.values(periodByContract);
      return route.fulfill({
        json: { items, total: items.length, totalContracts: contracts.length, page: 1, pageSize: 20, contracts, customers },
      });
    }
    if (pathname === '/api/v1/outputs/periods' && searchParams.get('contractId')) {
      const cid = searchParams.get('contractId');
      return route.fulfill({ json: periodByContract[cid] ? [periodByContract[cid]] : [] });
    }
    const submitMatch = pathname.match(/\/api\/v1\/outputs\/periods\/([^/]+)\/submit$/);
    if (submitMatch && request.method() === 'POST') {
      const detail = detailById[submitMatch[1]];
      submittedIds.push(submitMatch[1]);
      return route.fulfill({ json: { ...detail, period: { ...detail.period, status: 'Confirmed' } } });
    }
    const detailMatch = pathname.match(/\/api\/v1\/outputs\/periods\/([^/]+)$/);
    if (detailMatch && detailById[detailMatch[1]]) {
      return route.fulfill({ json: detailById[detailMatch[1]] });
    }
    return route.fulfill({ status: 404, json: { code: 'NOT_FOUND' } });
  });

  const url = 'http://127.0.0.1:' + server.httpServer.address().port + '/san-luong/ky';
  await page.goto(url);
  await page.getByRole('button', { name: 'Yêu cầu khóa kỳ' }).first().click();

  const dialog = page.getByRole('dialog', { name: 'Yêu cầu khóa kỳ' });
  await dialog.waitFor();
  const customer = dialog.getByRole('combobox', { name: 'Khách hàng', exact: true });
  const contract = dialog.getByRole('combobox', { name: 'Hợp đồng', exact: true });
  const options = dialog.getByRole('listbox').getByRole('option');
  const submitButton = dialog.getByRole('button', { name: 'Gửi yêu cầu khóa kỳ' });

  // 1. Gõ tìm khách hàng theo một phần tên (không dấu / hoa thường)
  await customer.click();
  await customer.fill('dai DUONG');
  assert.deepEqual(await options.allTextContents(), [ocean]);
  assert.equal(await customer.evaluate(input => input.validity.valid), false);
  assert.equal(await submitButton.isDisabled(), true);
  await capture(page, '01-lock-dialog-customer-search.png');
  await customer.press('Enter');
  assert.equal(await customer.inputValue(), ocean);

  // 2. Chọn khách hàng trước -> chỉ hiển thị hợp đồng thuộc khách hàng đó
  await contract.click();
  assert.equal(await options.count(), 2);
  assert.deepEqual(await options.allTextContents(), [`HD-000101${ocean}`, `HD-000102${ocean}`]);
  await capture(page, '02-lock-dialog-filtered-contracts.png');

  // 3. Không có kết quả -> hiển thị thông báo rõ ràng
  await contract.fill('203');
  await dialog.getByText('Không tìm thấy kết quả.').waitFor();
  await capture(page, '03-lock-dialog-no-result.png');

  // 4. Chọn hợp đồng -> tải kỳ và kiểm tra tổng hợp các dòng sản lượng
  await contract.fill('hd-00010');
  await contract.press('ArrowDown');
  await contract.press('Enter');
  assert.equal(await contract.inputValue(), 'HD-000102');
  await dialog.getByText('Lưu kho').waitFor();
  assert.equal(await submitButton.isEnabled(), true);

  // 5. Escape khi đang mở gợi ý không làm đóng hộp thoại Yêu cầu khóa kỳ
  await customer.click();
  await customer.fill('minh');
  await customer.press('Escape');
  assert.equal(await dialog.isVisible(), true);
  assert.equal(await customer.inputValue(), ocean);
  assert.equal(await contract.inputValue(), 'HD-000102');

  // 6. Đổi khách hàng -> xóa hợp đồng cũ và xóa kết quả kiểm tra kỳ/dòng sản lượng cũ
  await customer.click();
  await customer.fill('MINH PHÁT');
  await options.click();
  assert.equal(await contract.inputValue(), '');
  assert.equal(await dialog.getByText('Tổng hợp sản lượng').count(), 0);
  assert.equal(await submitButton.isDisabled(), true);

  // 7. Xóa khách hàng rồi chọn hợp đồng trước (gõ tìm theo tên KH hoặc mã HĐ) -> tự động điền khách hàng
  await dialog.getByRole('button', { name: 'Xóa lựa chọn khách hàng' }).click();
  assert.equal(await customer.inputValue(), '');
  await contract.click();
  await contract.fill('minh phát');
  assert.equal(await options.count(), 1);
  await options.first().click();
  assert.equal(await contract.inputValue(), 'HD-000203');
  assert.equal(await customer.inputValue(), minhPhat);
  await dialog.getByText('Vận chuyển').waitFor();
  assert.equal(await submitButton.isEnabled(), true);
  await capture(page, '04-lock-dialog-contract-autofill-and-summary.png');

  // Xóa lựa chọn hợp đồng vẫn giữ nguyên khách hàng đang chọn
  await dialog.getByRole('button', { name: 'Xóa lựa chọn hợp đồng' }).click();
  assert.equal(await contract.inputValue(), '');
  assert.equal(await customer.inputValue(), minhPhat);
  assert.equal(await submitButton.isDisabled(), true);
  await dialog.getByRole('button', { name: 'Hủy' }).click();
  await assert.equal(await dialog.count(), 0);

  // 8. Mở hộp thoại từ dòng hợp đồng cụ thể -> tự động điền sẵn cả Khách hàng & Hợp đồng và gửi yêu cầu
  await page.locator('summary', { hasText: 'HD-000203' }).click();
  await page.locator('details[open]').getByRole('button', { name: 'Yêu cầu khóa kỳ' }).click();
  await dialog.waitFor();
  await page.locator('input[value="HD-000203"]').waitFor();
  assert.equal(await customer.inputValue(), minhPhat);
  await dialog.getByText('Vận chuyển').waitFor();
  await submitButton.click();
  await page.getByText(/Đã gửi yêu cầu khóa kỳ HD-000203/).waitFor();
  assert.deepEqual(submittedIds, ['p-c']);
});
