import assert from 'node:assert/strict';
import { captureOutputUi } from './outputs-ui.mjs';

export async function verifyPreparationUi(page, url) {
  page.setDefaultTimeout(10000);
  const filters = page.getByRole('search');
  const search = filters.getByRole('button', { name: 'Tìm kiếm' });
  const group = page.locator('details.out-contract-periods').filter({ hasText: 'HD-FILTER-LIFTING' });
  await group.locator('summary').click();
  await group.getByRole('link', { name: 'Xem kỳ' }).waitFor();
  await page.getByText('Đăng nhập thành công', { exact: true }).waitFor({ state: 'hidden' });
  await captureOutputUi(page, 'preparation-contracts');
  assert.equal(await page.getByText('HD-FILTER-OTHER-STAFF').count(), 0);
  await filters.getByText('Hợp đồng', { exact: true }).click();
  await filters.getByRole('checkbox', { name: 'HD-FILTER-STORAGE' }).check();
  await page.keyboard.press('Escape');
  await filters.getByText('Khách hàng', { exact: true }).click();
  await filters.getByRole('searchbox', { name: 'Tìm tên khách hàng' }).fill('Minh An');
  await filters.getByRole('checkbox', { name: /Minh An/ }).check();
  await page.keyboard.press('Escape');
  await page.getByText(/Đã bỏ hợp đồng/).waitFor();
  await filters.getByRole('button', { name: 'Đặt lại' }).click();
  await filters.getByText('Hợp đồng', { exact: true }).click();
  await filters.getByRole('searchbox', { name: 'Tìm mã HĐ hoặc tên khách hàng' }).fill('filter-lift');
  await filters.getByRole('checkbox', { name: 'HD-FILTER-LIFTING' }).check();
  await page.keyboard.press('Escape');
  await filters.getByLabel('Từ kỳ').fill('2026-12');
  await filters.getByLabel('Đến kỳ').fill('2027-02');
  await search.click();
  await page.getByRole('heading', { name: /1 hợp đồng.*1 kỳ sản lượng/ }).waitFor();
  const filtered = page.url();
  assert(filtered.includes('contractIds='));
  await group.getByRole('link', { name: 'Xem kỳ' }).click();
  await page.getByRole('button', { name: 'Hoàn tất và chuyển xem xét' }).click();
  await page.getByText('Chờ xem xét', { exact: true }).first().waitFor();
  await page.goBack();
  await page.getByText('Không có kỳ sản lượng phù hợp với bộ lọc.').waitFor();
  assert.equal(page.url(), filtered);
  await page.goto(url + '/san-luong/ky?trang-thai=Confirmed');
  await group.locator('summary').waitFor();
  assert(await filters.getByRole('button', { name: 'Điều kiện trình' }).isDisabled());
  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('button', { name: 'Đặt lại' }).click();
  await captureOutputUi(page, 'preparation-mobile');
  await filters.getByText('Lý do bị chặn', { exact: true }).click();
  await filters.getByRole('checkbox', { name: 'Thiếu chứng từ' }).check();
  await page.keyboard.press('Escape');
  await filters.getByLabel('Điều kiện trình: Bị chặn').waitFor();
  await search.click();
  assert(new URL(page.url()).searchParams.getAll('reasons').includes('EVIDENCE_MISSING'));
  assert(await page.locator('.out-preparation').evaluate(el => el.scrollWidth <= el.clientWidth + 1));

  // Verify header "Yêu cầu khóa kỳ" dialog (AC-07, AC-08, AC-09) + slow-API race conditions (P1-01, P2-01)
  await page.getByRole('button', { name: 'Yêu cầu khóa kỳ' }).first().click();
  const dialog = page.getByRole('dialog', { name: 'Yêu cầu khóa kỳ' });
  await dialog.waitFor();
  const contractSelect = dialog.getByLabel('Hợp đồng *');
  const paging21Id = await contractSelect.locator('option').filter({ hasText: 'HD-PAGING-21' }).getAttribute('value');
  assert(paging21Id);

  // P1-01: slow contractPeriods response must not overwrite user's typed month 2029-05
  let releasePeriods;
  const periodsGate = new Promise(resolve => { releasePeriods = resolve; });
  await page.route('**/api/v1/outputs/periods?includePreparation=true&contractId=*', async route => {
    await periodsGate;
    await route.continue();
  });
  await contractSelect.selectOption(paging21Id);
  await dialog.getByLabel('Kỳ ghi nhận *').fill('2029-05');
  const periodsResponse = page.waitForResponse(response =>
    response.url().includes('/api/v1/outputs/periods?includePreparation=true&contractId='));
  releasePeriods();
  await periodsResponse;
  await page.unroute('**/api/v1/outputs/periods?includePreparation=true&contractId=*');
  await dialog.getByText(/chưa phát sinh sản lượng|Chưa tìm thấy kỳ/i).waitFor();
  assert.equal(await dialog.getByLabel('Kỳ ghi nhận *').inputValue(), '2029-05');
  assert(await dialog.getByRole('button', { name: 'Gửi yêu cầu khóa kỳ' }).isDisabled());
  await dialog.getByRole('button', { name: 'Hủy' }).click();

  // P2-01: slow /outputs/options from an eligible Draft row must keep submit disabled until contract list finishes loading
  await page.getByRole('button', { name: 'Đặt lại' }).click();
  await page.getByRole('button', { name: 'Tìm kiếm' }).click();
  const readyGroup = page.locator('details.out-contract-periods').filter({ hasText: 'HD-PAGING-21' });
  await readyGroup.locator('summary').click();
  const readyRow = readyGroup.locator('tbody tr').filter({ hasText: 'Đủ điều kiện trình' }).first();

  let releaseOptions;
  const optionsGate = new Promise(resolve => { releaseOptions = resolve; });
  await page.route('**/api/v1/outputs/options', async route => {
    await optionsGate;
    await route.continue();
  });
  await readyRow.getByRole('button', { name: 'Yêu cầu khóa kỳ' }).click();
  await dialog.waitFor();
  await dialog.getByRole('heading', { name: 'Tổng hợp sản lượng' }).waitFor();
  assert(await dialog.getByRole('button', { name: 'Gửi yêu cầu khóa kỳ' }).isDisabled());
  const optionsResponse = page.waitForResponse(response => response.url().endsWith('/api/v1/outputs/options'));
  releaseOptions();
  await optionsResponse;
  await page.unroute('**/api/v1/outputs/options');
  await dialog.getByRole('button', { name: 'Gửi yêu cầu khóa kỳ' }).waitFor();
  assert(!(await dialog.getByRole('button', { name: 'Gửi yêu cầu khóa kỳ' }).isDisabled()));
  await dialog.getByRole('button', { name: 'Hủy' }).click();
}
