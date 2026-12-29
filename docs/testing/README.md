# Kiểm thử

Chạy phần liên quan tới thay đổi trước khi mở PR. **Không trỏ test vào Supabase dùng chung.**

## Các mức kiểm thử

| Mức | Vị trí | Lệnh | Kiểm tra |
| --- | --- | --- | --- |
| Unit backend | `backend/tests/QTKD.UnitTests` | `dotnet test tests/QTKD.UnitTests` | Quy tắc, validator, service với repository giả |
| Integration backend | `backend/tests/QTKD.IntegrationTests` | `dotnet test tests/QTKD.IntegrationTests` | API, quyền, CSRF, truy vấn trên SQLite |
| Frontend | `frontend/tests` | `npm run typecheck`, `npm run test:auth`, `npm run build` | HTTP, phiên, route, logic màn hình |
| Schema | `DB/tests` | `npm run check` | Migration, model EF, seed, danh mục quyền |
| API với PostgreSQL tạm | `DB/tests` | Bảng dưới | Luồng nghiệp vụ qua API thật, ràng buộc và trigger |
| Script chạy API | `backend/tests/*.Tests.ps1` | `./backend/tests/LocalEnvironment.Tests.ps1` từ gốc repo | Đọc `.env`, chuyển chuỗi kết nối |

Lệnh backend chạy từ `backend/`, lệnh frontend từ `frontend/`, lệnh DB từ `DB/`. Chạy `npm ci` trong `DB/` trước khi chạy integration backend.

## Test nghiệp vụ trên PostgreSQL tạm

Các lệnh này mặc định dùng PGlite, không cần cài PostgreSQL. Build API trước: `dotnet build backend/src/QTKD.Api`.

| Lệnh trong `DB/` | Phạm vi |
| --- | --- |
| `npm run test:contracts` | Hợp đồng, tệp, hủy, phê duyệt |
| `npm run test:contract-areas` | Gán khu vực cho hợp đồng và phụ lục |
| `npm run test:sprint2-approvals` | Luồng phê duyệt |
| `npm run test:outputs` | Sản lượng, bộ lọc, khóa và mở khóa kỳ |
| `npm run test:price-list` | Vòng đời bảng giá |
| `npm run test:appendix-signing`, `test:signing-status` | Ký phụ lục, trạng thái ký |
| `npm run test:appendix-code` | Cấp mã phụ lục |
| `node tests/payments-workflow.mjs` | Duyệt và phát hành bảng thanh toán |

Để `test:contracts` chạy thêm phần trình duyệt, đặt `QTKD_PLAYWRIGHT_MODULE` (đường dẫn module Playwright) và `QTKD_BROWSER_EXECUTABLE` (đường dẫn trình duyệt).

## Integration backend trên PostgreSQL thật

SQLite không kiểm tra được khóa dòng, enum và trigger của PostgreSQL. Những ca đó bị bỏ qua cho tới khi đặt biến môi trường trong terminal chạy test:

| Biến | Dùng cho |
| --- | --- |
| `QTKD_APPROVAL_ROLLBACK_CONNECTION` | Test phê duyệt, phân công, bảng giá; giao dịch luôn được hủy ở cuối |
| `QTKD_LIFECYCLE_PG_CONNECTION` | Test vòng đời hợp đồng |
| `QTKD_CUSTOMER_TEST_DISPOSABLE=true`, `QTKD_CUSTOMER_TEST_PORT` | Test trạng thái khách hàng |
| `QTKD_TEST_DATABASE_CONNECTION`, `QTKD_TEST_DATABASE_IS_DISPOSABLE=true` | Test cần database riêng, ví dụ làm mới phiên đồng thời |

Chỉ dùng database tạm, xóa được. `Start-Api.ps1` không nạp các biến này từ `backend/.env`.

## Ghi kết quả

- Ghi kết quả vào mô tả PR: lệnh đã chạy, số đạt, lỗi, bỏ qua. Test bị bỏ qua không tính là đạt.
- Sửa lỗi thì viết test tái hiện lỗi trước.
- Với thao tác ghi, kiểm tra thêm: sai quyền, ngoài phạm vi hồ sơ, gửi lặp, hai người thao tác cùng lúc.
