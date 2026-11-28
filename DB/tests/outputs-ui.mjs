import assert from 'node:assert/strict';
import { mkdir } from 'node:fs/promises';
import { join } from 'node:path';

export async function captureOutputUi(page, name) {
  const directory = process.env.QTKD_OUTPUTS_SCREENSHOT_DIR;
  if (!directory) return;
  await mkdir(directory, { recursive: true });
  await page.screenshot({ path: join(directory, name + '.png'), fullPage: true });
}

export async function verifyOutputsUi({ page, manager, url, fixtures, ids }) {
  // Revalidate a draft against signed appendix windows without losing quantity, source or evidence.
  await page.goto(url + '/san-luong/ghi-nhan');
  await page.getByRole('combobox', { name: /^Hợp đồng/ }).selectOption(fixtures.contractId);
  assert.equal(await page.getByRole('combobox', { name: /^Khách hàng/ }).inputValue(), fixtures.customerId);
  await page.getByLabel('Kỳ ghi nhận *').fill('2027-02');
  await page.getByLabel('Thời điểm phát sinh (UTC+7) *').fill('2027-02-02T10:00:00');
  await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).selectOption(ids.storage);
  await page.getByRole('combobox', { name: /^Khu vực/ }).selectOption(ids.block);
  await page.getByLabel('Số lượng *').fill('2');
  await page.getByLabel('Mã dòng chứng từ *').fill('REVALIDATION-DRAFT');
  await page.getByLabel('Đính kèm chứng từ *').setInputFiles({ name: 'draft-proof.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\nDraft') });
  await page.getByLabel('Thời điểm phát sinh (UTC+7) *').fill('2027-02-04T10:00:00');
  await page.getByText(/Đã bỏ dịch vụ hoặc khu vực không còn phù hợp/).waitFor();
  assert.equal(await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).inputValue(), '');
  assert.equal(await page.getByRole('combobox', { name: /^Khu vực/ }).inputValue(), '');
  assert.equal(await page.getByLabel('Số lượng *').inputValue(), '2');
  assert.equal(await page.getByLabel('Mã dòng chứng từ *').inputValue(), 'REVALIDATION-DRAFT');
  assert.equal(await page.getByLabel('Đính kèm chứng từ *').evaluate(input => input.files[0].name), 'draft-proof.pdf');
  assert(await page.getByRole('button', { name: 'Kiểm tra dữ liệu', exact: true }).isDisabled());
  await captureOutputUi(page, 'entry-revalidation');
  await page.setViewportSize({ width: 768, height: 1024 });
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'entry fields must fit tablet layout');
  await captureOutputUi(page, 'entry-tablet');
  await page.setViewportSize({ width: 1440, height: 1080 });
  await page.getByLabel('Thời điểm phát sinh (UTC+7) *').fill('2027-02-06T10:00:00');
  await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).selectOption(ids.storage);
  await page.getByRole('combobox', { name: /^Khu vực/ }).selectOption(ids.block);
  await page.getByRole('combobox', { name: /^Hợp đồng/ }).selectOption(fixtures.otherContract);
  await page.getByText(/Đã bỏ dịch vụ hoặc khu vực không còn phù hợp/).waitFor();
  assert.equal(await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).inputValue(), '');
  await page.goto(url + '/san-luong/' + fixtures.editLineId);
  await page.getByRole('link', { name: 'Điều chỉnh', exact: true }).click();
  await page.getByLabel('Thời điểm phát sinh (UTC+7) *').fill('2027-02-04T10:00:00');
  await page.getByText(/Đã bỏ dịch vụ hoặc khu vực không còn phù hợp/).waitFor();
  assert.equal(await page.getByRole('combobox', { name: /^Loại dịch vụ/ }).inputValue(), '');
  assert(await page.getByRole('button', { name: 'Rà soát điều chỉnh', exact: true }).isDisabled());
  await captureOutputUi(page, 'adjustment-revalidation');
  await page.setViewportSize({ width: 768, height: 1024 });
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'adjustment fields must fit tablet layout');
  await captureOutputUi(page, 'adjustment-tablet');
  await page.setViewportSize({ width: 1440, height: 1080 });
  const customer = page.getByRole('combobox', { name: 'Khách hàng', exact: true });
  const contract = page.getByRole('combobox', { name: 'Hợp đồng', exact: true });
  const service = page.getByRole('combobox', { name: 'Dịch vụ', exact: true });
  const area = page.getByRole('combobox', { name: 'Khu vực', exact: true });
  const search = page.getByRole('button', { name: 'Tra cứu', exact: true });
  async function settled() {
    await page.waitForFunction(() => [...document.querySelectorAll('button')].some(b => b.textContent === 'Tra cứu' && !b.disabled));
  }
  await page.goto(url + '/san-luong');
  await page.getByRole('heading', { name: 'Tra cứu sản lượng', exact: true }).waitFor();
  try { await page.getByRole('table').waitFor(); }
  catch (error) { console.error('Lookup page state:', await page.locator('body').innerText()); await captureOutputUi(page, 'lookup-failure'); throw error; }
  const before = await page.getByRole('table').innerText();
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-01');
  await page.getByLabel('Đến ngày', { exact: true }).fill('2027-02-28');
  await settled();
  await customer.selectOption(fixtures.customerId);
  await settled();
  assert.equal(await page.getByRole('table').innerText(), before, 'draft filters must not change applied results');
  assert.deepEqual((await contract.locator('option').evaluateAll(nodes => nodes.map(n => n.value))).filter(Boolean).sort(), [fixtures.contractId, fixtures.otherContract].sort());
  await contract.selectOption(fixtures.contractId);
  await settled();
  assert.deepEqual((await service.locator('option').evaluateAll(nodes => nodes.map(n => n.value))).filter(Boolean), [ids.storage]);
  assert.deepEqual((await area.locator('option').evaluateAll(nodes => nodes.map(n => n.value))).filter(Boolean), [ids.block]);
  assert(!await page.getByRole('combobox', { name: 'Trạng thái khóa kỳ' }).locator('option[value=Locked]').count());
  await search.click();
  await page.getByText('25 bản ghi', { exact: true }).waitFor();
  assert.deepEqual(await page.locator('.out-table--lookup thead th').allTextContents(), [
    'Mã / Phát sinh', 'Hợp đồng / Khách hàng', 'Dịch vụ / Khu vực', 'Sản lượng', 'Nguồn', 'Xác nhận / Khóa kỳ', 'Thao tác',
  ]);
  assert.equal(await page.locator('.out-table--lookup tbody tr').count(), 20);
  await page.getByRole('button', { name: 'Trang sau' }).click();
  await page.getByText('Hiển thị 21–25 / 25 bản ghi · 20 dòng/trang', { exact: true }).waitFor();
  assert.equal(await page.locator('.out-table--lookup tbody tr').count(), 5);
  await search.click();
  await page.getByText('Hiển thị 1–20 / 25 bản ghi · 20 dòng/trang', { exact: true }).waitFor();
  assert(!new URL(page.url()).searchParams.has('page'));
  await captureOutputUi(page, 'lookup-staff');
  await page.getByRole('link', { name: /^Xem chi tiết SL-/ }).first().click();
  await page.getByRole('heading', { name: 'Chi tiết sản lượng', exact: true }).waitFor();
  await page.goBack();
  await settled();
  assert.equal(await customer.inputValue(), fixtures.customerId);
  assert.equal(await contract.inputValue(), fixtures.contractId);
  let failNext = true;
  await page.route('**/api/v1/outputs/filter-options*', async route => {
    if (failNext) { failNext = false; await route.fulfill({ status: 503, contentType: 'application/json', body: JSON.stringify({ code: 'SYSTEM_ERROR' }) }); }
    else await route.continue();
  });
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-02');
  await page.getByRole('button', { name: 'Thử lại', exact: true }).waitFor();
  assert.equal(await customer.inputValue(), fixtures.customerId, 'loading failure must preserve the visible selection');
  assert.equal(await contract.inputValue(), fixtures.contractId);
  assert(await search.isDisabled());
  await captureOutputUi(page, 'lookup-options-error');
  await page.getByRole('button', { name: 'Thử lại', exact: true }).click();
  await settled();
  await page.unroute('**/api/v1/outputs/filter-options*');
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-01');
  await settled();
  await page.getByRole('button', { name: 'Bỏ điều kiện HD-FILTER-STORAGE', exact: true }).click();
  await page.getByText('26 bản ghi', { exact: true }).waitFor();
  await settled();
  await service.selectOption(ids.lifting);
  await settled();
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-02');
  await page.getByLabel('Đến ngày', { exact: true }).fill('2027-02-02');
  await settled();
  assert.equal(await service.inputValue(), '');
  await page.getByText(/Đã bỏ lựa chọn không còn phù hợp/).waitFor();
  await captureOutputUi(page, 'lookup-dependent-reset');
  await search.click();
  await page.getByText('24 bản ghi', { exact: true }).waitFor();
  assert.equal(await page.getByRole('combobox', { name: 'Khách hàng', exact: true }).inputValue(), fixtures.customerId);
  // Rapid changes: the last successful request must own the options, including after an earlier request was aborted.
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-01');
  await page.getByLabel('Từ ngày', { exact: true }).fill('2027-02-02');
  await settled();
  assert.deepEqual((await service.locator('option').evaluateAll(nodes => nodes.map(n => n.value))).filter(Boolean), [ids.storage]);
  await page.getByRole('button', { name: 'Xóa bộ lọc', exact: true }).click();
  await settled();
  assert.equal(new URL(page.url()).search, '');
  assert.equal(await customer.inputValue(), '');
  assert.equal(await contract.inputValue(), '');
  assert.equal(await page.getByLabel('Từ ngày', { exact: true }).inputValue(), '');
  await page.setViewportSize({ width: 768, height: 1024 });
  assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'tablet layout must contain horizontal overflow inside the table');
  await captureOutputUi(page, 'lookup-tablet');
  await page.setViewportSize({ width: 1440, height: 1080 });
  await manager.setViewportSize({ width: 1440, height: 1080 });
  await manager.goto(url + '/san-luong?' + new URLSearchParams({ customerId: ids.customer, from: '2027-02-01', to: '2027-02-28' }));
  await manager.getByRole('table').waitFor();
  await manager.getByRole('cell', { name: 'HD-FILTER-OTHER-STAFF', exact: false }).waitFor();
  assert.equal(await manager.getByRole('link', { name: 'Ghi nhận sản lượng', exact: true }).count(), 0);
  assert.equal(await manager.getByRole('link', { name: 'Tiếp nhận dữ liệu khu vực', exact: true }).count(), 0);
  await captureOutputUi(manager, 'lookup-manager');
  console.log('PASS browser filters/forms: visible elements, draft/apply, dependencies, appendix revalidation, preserved evidence, load-error/retry, races, pagination, URL/back, responsive layout and both roles.');
}
