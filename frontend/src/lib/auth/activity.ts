/** Gọi khi có thao tác thực. Mỗi phiên giữ một lịch riêng, kể cả khi effect chạy lại. */
export function createActivityReporter(
  idleMs: number,
  ping: () => Promise<void>,
  getDeadlines: () => { started: number; idle: number } | null,
) {
  let nextPing = 0;
  let pending: Promise<void> | undefined;
  const initial = getDeadlines();
  // Với phiên vừa đăng nhập, hạn từ server có thể ngắn hơn cấu hình giao diện.
  let idleWindow = initial ? Math.min(idleMs, initial.idle - initial.started) : idleMs;

  function report(force = false): Promise<void> | undefined {
    if (pending) return force ? pending : undefined;
    if (!force && Date.now() < nextPing) return;

    pending = ping().then(() => {
      const now = Date.now();
      // Sau khi gia hạn, lấy thời gian nhàn rỗi còn lại do server trả về.
      const deadlines = getDeadlines();
      idleWindow = deadlines ? Math.min(idleMs, Math.max(0, deadlines.idle - now)) : idleMs;
      nextPing = now + Math.max(5_000, Math.min(60_000, idleWindow / 3));
    }, error => {
      // Chỉ thử lại khi có thao tác mới, tránh gửi liên tục theo mousemove.
      nextPing = Date.now() + 5_000;
      throw error;
    }).finally(() => { pending = undefined; });
    return pending;
  }

  return { report, idleWindowMs: () => idleWindow };
}
