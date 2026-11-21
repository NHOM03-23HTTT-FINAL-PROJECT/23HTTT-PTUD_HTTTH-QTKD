# Minh chứng refactor Identity — TASK-022/023 · PB-02

Kiểm chứng ngày 10/11/2026 trên Windows, .NET SDK 10.0.401, Node 25.9.0 và PostgreSQL 18.4 cục bộ. Refactor dựa trên commit `bb7e833`. Các luồng PostgreSQL và Chrome dùng cơ sở dữ liệu kiểm thử độc lập với dữ liệu demo.

## Kết quả

| Kiểm tra | Kết quả ghi nhận |
| --- | --- |
| `dotnet build QTKD.slnx --no-restore` trong `backend/` | PASS. 0 lỗi, 2 cảnh báo xUnit2031 trên các assertion hiện có. |
| `dotnet test QTKD.slnx --no-build` trong `backend/` | PASS. 149 unit và 153 integration test, 0 fail. 18 test được skip theo điều kiện PostgreSQL hoặc trình duyệt. |
| `dotnet test tests/QTKD.IntegrationTests --no-build --filter FullyQualifiedName~Postgres` | PASS. 17 test đạt, 0 fail, 1 test browser của Customers được skip trong lượt PostgreSQL. |
| `dotnet ef migrations has-pending-model-changes -p src/QTKD.Infrastructure -s src/QTKD.Infrastructure -c QtkdDbContext --no-build` | PASS. Không có thay đổi model chờ migration. |
| `npm run check` trong `DB/` | PASS. Ba test offline và các kịch bản migrate, seed lặp, nâng cấp, adopt. EF khớp SQL với 32 bảng, 307 cột, 103 khóa và FK, 130 index, 3 sequence, 20 enum. |
| `QTKD.DbTool migrate/seed/status --disposable-local` | PASS. Đã áp 15 migration, seed hai lần và kiểm tra còn 0 migration chờ. |
| `npm run build` và `npm run test:auth` trong `frontend/` | PASS. Build production thành công và 40 test đạt. Vite cảnh báo bundle JS vượt 500 kB. |

## Các kịch bản Identity

- Đối chiếu 19 action trên 6 controller. Hai health check tiếp tục được map ở `Program.cs`.
- Test HTTP kiểm tra cả 5 action ghi quản trị. Thiếu header, sai giá trị header, thiếu Origin hoặc Origin ngoài allowlist đều trả `403 CSRF_REJECTED`. Request đủ điều kiện trả `200`, `201` hoặc `204` theo từng action.
- Test hồi quy bao phủ JWT, quyền, tài khoản buộc đổi mật khẩu, OTP, audit, OpenAPI và `429 RATE_LIMITED`. Kiểm tra định dạng `jsonb` trên model Npgsql. Kiểm tra nội dung audit qua HTTP dùng SQLite và PostgreSQL.
- Smoke test với Kestrel và PostgreSQL xác nhận login, đổi mật khẩu, lưu grants, audit `jsonb` và logout. Hai request refresh đồng thời với cùng cookie trả đúng một `200` và một `401`. Đây là lần chạy riêng của kịch bản tranh chấp phiên vốn được skip khi suite mặc định dùng SQLite.
- Chrome qua Vite proxy xác nhận UI đăng nhập thành công, cookie `HttpOnly` được xoay khi reload, tên tài khoản hiển thị sau khôi phục phiên, và thao tác đăng xuất xóa cookie rồi đưa người dùng về trang đăng nhập. [Ảnh Chrome sau khi khôi phục phiên](../evidence/identity-refactor-chrome.png). Các số liệu dashboard trong ảnh là dữ liệu demo của FE.

OTP trong integration test dùng mail sender giả. Kiểm chứng PostgreSQL chạy trên máy cục bộ, tách khỏi môi trường Supabase của nhóm.

## Trích kết quả thực thi

```text
Build succeeded.
    2 Warning(s)
    0 Error(s)

Passed!  - Failed:     0, Passed:   149, Skipped:     0, Total:   149
Passed!  - Failed:     0, Passed:   153, Skipped:    18, Total:   171
Passed!  - Failed:     0, Passed:    17, Skipped:     1, Total:    18
No changes have been made to the model since the last migration.
15 applied, 0 pending.
PASS PostgreSQL concurrent refresh of the same cookie: one 200 and one 401.
PASS PostgreSQL admin grants: missing CSRF 403, valid CSRF 204.
PASS PostgreSQL audit: login/change/logout entries persisted with jsonb.
PASS Chrome through Vite proxy: UI sign-in and HttpOnly localhost refresh cookie.
PASS Chrome reload: refresh rotates cookie and restores the session.
PASS Chrome logout: cookie removed and protected page redirects to login.
```
