import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

// Uses the same isolated database/API as sprint2-approvals-api.mjs. No real login or shared data.
export async function browserCheck({ repo, apiPort, uiPort, priceCode, documentCode, cancellationCode, appendixCode, users, tokens, screenshot }) {
  const { chromium } = await import(pathToFileURL(process.env.QTKD_PLAYWRIGHT_MODULE).href);
  const vite = spawn(process.execPath, [join(repo, 'frontend/node_modules/vite/bin/vite.js'), '--host', '127.0.0.1', '--port', String(uiPort), '--strictPort'],
    { cwd: join(repo, 'frontend'), windowsHide: true, stdio: ['ignore','pipe','pipe'], env: { ...process.env, QTKD_API_PROXY: `http://127.0.0.1:${apiPort}` } });
  let uiLog = '';
  const capture = chunk => { uiLog = (uiLog + chunk).slice(-4000); };
  vite.stdout.on('data', capture); vite.stderr.on('data', capture);
  let browser;
  try {
    const origin = `http://127.0.0.1:${uiPort}`;
    for (let i = 0; ; i++) { try { if ((await fetch(origin)).ok) break; } catch {}
      if (i >= 299 || vite.exitCode !== null) throw new Error('Vite did not start. ' + uiLog);
      await new Promise(r => setTimeout(r, 100)); }
    browser = await chromium.launch({ executablePath: process.env.QTKD_BROWSER_EXECUTABLE, headless: true });
    const errors = [];
    let turn = Promise.resolve();
    async function pageFor(index, role) {
      const page = await browser.newPage({ viewport: { width: 1440, height: 1100 } });
      page.on('pageerror', e => errors.push(e.message));
      await page.route('**/api/v1/**', async route => {
        const previous = turn; let release; turn = new Promise(r => { release = r; }); await previous;
        try { await route.fulfill({ response: await route.fetch() }); } finally { release(); }
      });
      const source = users[index];
      const user = { id: source.user_account_id, username: source.username, email: source.company_email, fullName: source.full_name,
        department: role === 'TGD' ? 'BGD' : 'KD', roles: [role], mustChangePassword: false,
        permissions: ['contracts.view', 'approvals.track', ...(role === 'NV_KD' ? ['contracts.create'] : ['approvals.approve']), ...(role === 'TGD' ? ['approvals.assign'] : [])] };
      await page.addInitScript(({ id }) => sessionStorage.setItem('qtkd.session', JSON.stringify({ userId: id, signedInAt: new Date().toISOString(), lastActiveAt: Date.now() })), { id: user.id });
      await page.route('**/src/features/auth/api/authApi.ts*', route => route.fulfill({ contentType: 'text/javascript', body: `
        import { configureContractTokenProvider } from '/src/features/contracts/api/contractHttp.ts';
        import { acceptAuth } from '/src/lib/http/client.ts';
        configureContractTokenProvider(() => ${JSON.stringify(tokens[index])});
        acceptAuth({ accessToken: ${JSON.stringify(tokens[index])}, accessTokenExpiresAt: new Date(Date.now()+3600000).toISOString(),
          expiresAt: new Date(Date.now()+3600000).toISOString(), idleExpiresAt: new Date(Date.now()+3600000).toISOString(),
          signedInAt: new Date().toISOString(), user: ${JSON.stringify(user)} });
        export const IS_MOCK_AUTH = false;
        export const authApi = { restore: async () => ({ user: ${JSON.stringify(user)}, signedInAt: new Date().toISOString(), previousLogin: null }),
          activity: async () => {}, getDeadlines: () => null, checkSession: async () => ({ status: 'active', user: ${JSON.stringify(user)} }), getPasswordChangedAt: () => null, logout: async () => {} };
      ` }));
      return page;
    }
    const staff = await pageFor(0, 'NV_KD');
    await staff.goto(`${origin}/bang-gia/${priceCode}`);
    await staff.getByRole('button', { name: 'Rút bảng giá', exact: true }).click();
    await staff.getByLabel(/^Lý do rút/).fill('UI price withdrawal');
    await staff.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await staff.getByRole('alertdialog').waitFor({ state: 'hidden' });
    await staff.getByRole('button', { name: 'Trình duyệt', exact: true }).click();
    const submission = staff.getByRole('alertdialog');
    await submission.getByRole('heading', { name: 'Bản nội dung trình' }).waitFor();
    await submission.getByRole('heading', { name: 'Căn cứ' }).waitFor();
    await submission.getByRole('heading', { name: 'Tuyến duyệt' }).waitFor();
    await submission.getByText(`${users[1].full_name} · nhận nhiệm vụ ngay khi trình`, { exact: true }).waitFor();
    await submission.getByText(/1\.000 ₫ \/ container · thuế 8%/).waitFor();
    await staff.screenshot({ path: screenshot.replace('.png', '-submit.png'), fullPage: true });
    await submission.getByRole('button', { name: 'Xác nhận trình', exact: true }).click();
    await staff.getByText(`Đã trình duyệt bảng giá ${priceCode}`, { exact: true }).waitFor();
    const manager = await pageFor(1, 'TP_KD');
    await manager.goto(`${origin}/bang-gia/${priceCode}`);
    try { await manager.getByRole('heading', { name: 'Quyết định bước 1' }).waitFor({ timeout: 15000 }); }
    catch (error) { console.error('Browser fixture:', errors, manager.url(), await manager.locator('body').innerText()); await manager.screenshot({ path: screenshot.replace('.png', '-error.png'), fullPage: true }); throw error; }
    const salesDecision = manager.getByRole('button', { name: 'Phê duyệt và chuyển Ban Giám đốc', exact: true });
    try { await salesDecision.click({ timeout: 15000 }); }
    catch (error) { console.error('Browser state:', errors, manager.url(), await manager.locator('body').innerText()); throw error; }
    await manager.getByText('Nhập ý kiến hoặc lý do.', { exact: true }).waitFor();
    await manager.getByLabel('Ý kiến phê duyệt').fill('UI sales approval');
    await manager.screenshot({ path: screenshot.replace('.png', '-review.png'), fullPage: true });
    await salesDecision.click();
    await manager.getByText('Đã phê duyệt bước 1 và chuyển Ban Giám đốc', { exact: true }).waitFor();
    const board = await pageFor(2, 'TGD');
    await board.goto(`${origin}/bang-gia/${priceCode}`);
    await board.getByRole('button', { name: 'Phân công người duyệt BGĐ' }).click();
    await board.getByLabel('Người được giao').selectOption(users[2].user_account_id);
    await board.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await board.getByRole('alertdialog').waitFor({ state: 'hidden' });
    await board.getByLabel('Ý kiến phê duyệt').fill('UI board approval');
    await board.getByRole('button', { name: 'Phê duyệt', exact: true }).click();
    await board.getByText('Đã duyệt nội bộ', { exact: true }).waitFor();
    const progress = board.getByRole('region', { name: 'Tiến độ phê duyệt' }).locator('ol.contract-steps');
    await progress.getByText('Trưởng phòng Kinh doanh', { exact: true }).waitFor();
    await progress.getByText('Ban Giám đốc', { exact: true }).waitFor();
    await board.screenshot({ path: screenshot, fullPage: true });
    // The contract detail exposes the actual two-party withdrawal flow.
    await staff.goto(`${origin}/hop-dong/${documentCode}`);
    await staff.getByRole('button', { name: 'Yêu cầu rút hồ sơ', exact: true }).click();
    await staff.getByLabel('Lý do rút (không bắt buộc)').fill('UI withdrawal');
    await staff.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await staff.getByRole('alertdialog').waitFor({ state: 'hidden' });
    await manager.goto(`${origin}/hop-dong/${documentCode}`);
    const withdrawalHistory = manager.getByText('Lịch sử yêu cầu rút', { exact: true });
    await withdrawalHistory.waitFor();
    assert.equal(await withdrawalHistory.count(), 1);
    await manager.getByRole('button', { name: 'Ghi nhận rút và hoàn trả', exact: true }).click();
    await manager.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await manager.getByText('Đã hoàn trả', { exact: true }).waitFor();
    await manager.getByText(/Lượt .* · Đã rút/).waitFor();
    await manager.screenshot({ path: screenshot.replace('.png', '-withdrawal.png'), fullPage: true });
    await staff.goto(`${origin}/hop-dong/${cancellationCode}`);
    await staff.getByRole('button', { name: 'Đề nghị hủy', exact: true }).click();
    await staff.getByLabel('Lý do đề nghị hủy').fill('Khách hàng dừng nhu cầu.');
    await staff.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await staff.getByText('Chờ Trưởng phòng Kinh doanh', { exact: true }).waitFor();
    await manager.goto(`${origin}/hop-dong/${cancellationCode}#de-nghi-huy`);
    const cancellation = manager.getByRole('region', { name: 'Đề nghị hủy hồ sơ chưa ký' });
    await cancellation.getByRole('button', { name: 'Xem xét đề nghị' }).click();
    await manager.getByRole('alertdialog').getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await manager.locator('.page-header').getByText('Đã hủy', { exact: true }).waitFor();
    await cancellation.getByText('Đã chấp thuận', { exact: true }).waitFor();
    await manager.getByText(/Lượt .* · Dừng do hồ sơ bị hủy/).waitFor();
    await manager.screenshot({ path: screenshot.replace('.png', '-cancellation.png'), fullPage: true });
    await staff.goto(`${origin}/phu-luc/${appendixCode}`);
    await staff.getByRole('button', { name: 'Yêu cầu rút hồ sơ', exact: true }).click();
    await staff.getByLabel('Lý do rút (không bắt buộc)').fill('UI appendix withdrawal');
    await staff.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await staff.getByRole('alertdialog').waitFor({ state: 'hidden' });
    await manager.goto(`${origin}/phu-luc/${appendixCode}`);
    await manager.getByRole('button', { name: 'Ghi nhận rút và hoàn trả', exact: true }).click();
    await manager.getByRole('button', { name: 'Xác nhận', exact: true }).click();
    await manager.getByText('Đã hoàn trả', { exact: true }).first().waitFor();
    await staff.reload();
    await staff.getByRole('button', { name: 'Trình lại sau khi rút', exact: true }).click();
    await staff.getByRole('button', { name: 'Xác nhận trình lại', exact: true }).click();
    await staff.getByText('Đã trình lại phụ lục sau khi rút', { exact: true }).waitFor();
    await staff.screenshot({ path: screenshot.replace('.png', '-appendix.png'), fullPage: true });
    assert.deepEqual(errors, []);
    console.log('PASS browser: price approval timeline, withdrawal and cancellation, without runtime errors');
  } finally {
    if (browser) await browser.close();
    vite.kill();
    await new Promise(r => { vite.once('exit', r); setTimeout(r, 3000); });
  }
}
