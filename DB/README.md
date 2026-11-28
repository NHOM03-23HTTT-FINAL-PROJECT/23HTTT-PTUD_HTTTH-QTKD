# Database QTKD trên Supabase

## Thay đổi schema mới

Xem [DB changelog](CHANGELOG.md) để biết các bảng/cột, ràng buộc và lưu ý tích hợp mới. Bản ghi ngày **28/11/2026** mô tả nguồn bàn giao sản lượng `area_output_source`, hai cột liên kết trên `volume_line`, việc bỏ `exception_code`/trạng thái `Exception` và hai migration OUT liên quan. Changelog không xác nhận trạng thái đã áp dụng trên DB dùng chung; kiểm tra bằng `npm run migrate:status` theo hướng dẫn bên dưới.

## Customer consolidation — 08/11/2026

Migration EF mới `20261108152946_CustomerStorageConsolidation` chuyển 4 bảng phụ customer về storage dùng chung: profile vào `customer`, receipt vào `idempotency_request`, yêu cầu thông báo vào `notification`, lịch sử quyền cá nhân/queue vào `audit_log`. Sau nâng cấp còn 32 bảng ứng dụng; riêng nghiệp vụ customer còn `customer` và `customer_status_decision`. Các mô tả CustomerFlow bên dưới là lịch sử trước lần gộp này.

Migration sao chép trước khi drop, giữ metadata tạo không rõ, trạng thái và version; chặn toàn bộ nâng cấp nếu receipt xung đột hoặc queue Pending/Failed cũ có định tuyến không chuyển được. Queue đã chuyển/Sent không gửi lại; trạng thái đã đọc của notification cũ không đổi. Khóa chống trùng `notification.source_event_key` nullable không ảnh hưởng thông báo cũ.

Phải dừng API cũ trong lúc áp migration, triển khai API mới sau khi schema sẵn sàng. Không tự chạy migration khi pull code hoặc khởi động API. **Theo yêu cầu ngày 09/11/2026, Supabase đã áp cả CustomerAreaEnumAlignment và CustomerStorageConsolidation: 16 applied, 0 pending, 32 bảng ứng dụng.** Đối chiếu hash trước/sau xác nhận dữ liệu khách, phiên bản, quyết định, profile, receipt, hợp đồng, thông báo và audit cũ được giữ nguyên. API mới đã khởi động lại bằng env Supabase có sẵn; không seed/reset DB chung. Xem [báo cáo customer](../docs/testing/test-cases/customer-storage-consolidation.md).

## Cập nhật 04/11/2026: EF Core sở hữu schema

Từ ngày này, **EF Core quản lý migration của toàn bộ schema `qtkd`**. Schema giữ nguyên: 32 bảng, gồm 26 bảng dictionary, 3 bảng Identity và 3 bảng vận hành hợp đồng (`contract_cancellation_request`, `contract_delivery`, `idempotency_request`), cùng 20 enum, CHECK, trigger, RLS và dữ liệu quyền ban đầu. Mọi repository truy cập DB bằng EF Core LINQ (xem mục khóa dòng bên dưới).

| Nội dung | Vị trí |
| --- | --- |
| DbContext sở hữu migration | `backend/src/QTKD.Infrastructure/Persistence/QtkdDbContext.cs` (`IdentityDbContext` chỉ map một phần cho Identity, không sinh migration) |
| Model bảng | Entity/enum ở `backend/src/QTKD.Domain/Entities` và `QTKD.Domain/Enums`; mapping ở `Persistence/Configurations/<Module>/` |
| Migration | `Persistence/Migrations/`; SQL viết tay ở `Persistence/Migrations/Sql/` |
| Bảng lịch sử | `qtkd.ef_migrations_history` |
| Công cụ DB | `backend/src/QTKD.DbTool` (connection-check, status, check, migrate, seed) |
| Fixture demo | `Persistence/Seed/demo-seed.json` (chuyển nguyên từ `seed-data.ts`) |

**9 migration đầu** (`2026110x000x00_Baseline*`) dựng schema gốc. Mỗi migration chạy đúng một file SQL trong `Migrations/Sql`, chỉ bỏ dòng `BEGIN;`/`COMMIT;` vì EF tự bọc transaction. `BaselineManagerRoles` chạy ngoài transaction vì giá trị enum mới phải commit trước khi dùng. Migration `*_EfHistoryRls` là migration EF đầu tiên: bật RLS cho bảng lịch sử EF, và snapshot của nó chứa model đầy đủ, nên các migration sau sinh tự động bằng `dotnet ef migrations add`.

Model EF mô tả bảng, cột, kiểu, default, PK/FK, index thường, sequence và enum. **CHECK, trigger, function, RLS, index biểu thức/partial** chỉ có trong SQL. Muốn đổi những phần này thì thêm `migrationBuilder.Sql(...)`, hoặc thêm file vào `Migrations/Sql` rồi gọi `MigrationSql.Run`. EF không biểu diễn được `ON UPDATE` của FK. FK cũ giữ nguyên `ON UPDATE RESTRICT/CASCADE` trong DB; FK mới sẽ là `NO ACTION`.

## Quy ước đặt tên (18/11/2026)

Migration `20261118063942_RenameKeysToConvention` đổi tên cho đồng bộ, không đổi dữ liệu:

- Khóa chính đại diện là `<bảng>_id` (ví dụ `approval_round_id`, `audit_log_id`, `user_account_id`, `mail_outbox_id`); khóa ngoại trỏ tới nó dùng cùng tên (`approval_step.approval_round_id`, `*.payment_statement_id`, `login_session.user_account_id`...). Khóa ngoại mang vai trò giữ tên vai trò (`owner_id`, `created_by`, `original_statement_id`...).
- Khóa tự nhiên: `permission.permission_code`, `role_definition.role` (cùng tên với `user_account.role`, `role_permission.role`).
- `customer.customer_updated_at` → `customer.updated_at`, như `contract.updated_at`.
- Constraint/index: `<bảng>_pkey`, `<bảng>_<cột>_fkey`, `<bảng>_<cột>_key` (unique), `<bảng>_<cột>_idx`; bỏ các tên kiểu EF `PK_`/`FK_`/`IX_` và hậu tố `_fk`.
- Bảng lịch sử EF: `qtkd.ef_migrations_history`. DB đã có `__EFMigrationsHistory` phải đổi tên bảng này **trước** khi chạy `migrate` (Supabase dùng chung đã đổi ngày 18/11/2026):

```sql
ALTER TABLE qtkd."__EFMigrationsHistory" RENAME TO ef_migrations_history;
ALTER TABLE qtkd.ef_migrations_history RENAME CONSTRAINT "PK___EFMigrationsHistory" TO "PK_ef_migrations_history";
```

Tên thuộc tính C# của entity không đổi (ví dụ `ApprovalRound.RoundId` map sang `approval_round_id`); JSON của API giữ nguyên.

## Kiểm tra offline

Cần .NET SDK theo `backend/global.json`, công cụ `dotnet-ef` 10, và Node.js 22.18+ (nhánh 22) hoặc 24.11+. Chạy trong `DB/`:

```powershell
npm ci
npm run check
```

`check` gồm 3 phần, không phần nào kết nối Supabase:

- `npm test`: catalog quyền trong fixture khớp FE (`frontend/src/constants/roles.ts`), BE (`IdentityPolicies.cs`) và SQL grants.
- `npm run test:ef-parity`: dựng 2 PostgreSQL bằng PGlite (WASM). Một DB chạy các file SQL migration, một DB chạy DDL sinh từ model EF (`dotnet ef dbcontext script`). Sau đó so bảng, cột, PK/FK, index, sequence và enum. Phần chỉ có ở SQL phải nằm trong danh sách cho phép trong test.
- `npm run test:dbtool`: chạy `QTKD.DbTool` thật trên PGlite. Kịch bản 1 là DB trống: `migrate`, `seed` 2 lần (lần 2 không đổi gì, không reset mật khẩu), `status`.

Thêm các lệnh sau:

- `npm run seed:check`: kiểm tra fixture offline.
- `npm run test:contracts`: E2E Api + PGlite.
- Trong `backend/`: `dotnet test` (gồm `DatabaseToolingTests`: validator seed, đối chiếu 239 cột dictionary, chặn URL, chẩn đoán lỗi kết nối) và `dotnet ef migrations has-pending-model-changes -p src/QTKD.Infrastructure -s src/QTKD.Infrastructure -c QtkdDbContext`.

PGlite là PostgreSQL thật nhưng không chứng minh hành vi riêng của Supabase (role `anon`/`authenticated`, pooler, TLS).

## Chạy với Supabase

Nếu kết nối lỗi, chạy `npm run connection:check` (chỉ `SELECT 1`, không ghi). Lệnh in mã lỗi an toàn, không in URI. Xem thêm [hướng dẫn TLS/CA](../docs/setup/DATABASE-TLS.md).

1. Trong **Supabase > Connect**, lấy URI **Direct connection** cổng 5432. Nếu mạng không hỗ trợ IPv6, dùng **Session pooler** cổng 5432. Không dùng Transaction pooler cổng 6543.
2. Dùng DB/.env nhận riêng từ nhóm, hoặc copy `.env.example`. Giữ `schema=qtkd` và `sslmode=verify-full`; URL-encode ký tự đặc biệt trong mật khẩu. Nếu `sslrootcert` là đường dẫn tương đối, nó được tính từ thư mục chứa `.env`, ví dụ `sslrootcert=./.env.supabase-ca.crt`. `SEED_PASSWORD` chỉ cần khi seed: tối thiểu 12 ký tự, tối đa 72 byte UTF-8.
3. Thành viên chỉ dùng DB chung thì chỉ chạy `npm run connection:check` và `npm run migrate:status`. Các lệnh ghi dưới đây dành cho người phụ trách DB.

**DB mới hoặc DB chung:** `npm run migrate:deploy`, rồi `npm run seed` nếu cần dữ liệu demo.

Các lệnh trên **kết nối và ghi lên Supabase thật**. Công cụ từ chối host local, URL mẫu và Transaction pooler. Riêng tùy chọn `--disposable-local` cho phép `127.0.0.1`, và chỉ dùng cho test PGlite. `.env` đã được Git ignore. Không commit password, service key hoặc connection string. Không dùng `dotnet ef database update` lên DB chung ; luôn dùng `QTKD.DbTool`. Không chạy lại SQL thủ công.

Sau khi migrate/seed, dùng [scripts/verify-supabase.sql](scripts/verify-supabase.sql) để kiểm tra đọc.

## Thêm migration mới

### Customer flow trên cus-flow (05/11/2026)

Sau baseline của main, migration EF `20261105104547_CustomerFlow` bổ sung bốn bảng
`customer_profile_data`, `customer_operation`, `customer_status_outbox`, `customer_status_delegation`
và ba cột `customer_updated_at`, `flow_revision`, `review_metadata` vào hai bảng customer/decision.
Model/configuration, Designer và snapshot đã được cập nhật; CHECK/trigger/RLS nằm trong SQL của migration EF.
Số bảng ứng dụng là 36; sau migrate đầy đủ là 11 applied, 0 pending.

Migration không gán metadata tạo giả cho khách cũ; bảng vận hành mới không cần fixture giả.
Lịch sử Suspend được giữ để đọc/kích hoạt lại. SYS-CUS-03 được bổ sung lại ngày 06/11/2026,
dùng các bảng/cột/enum hiện có; lần bổ sung này không tạo migration hoặc sửa schema Supabase.
Down của migration mới từ chối xóa lịch sử; thay đổi tiếp bằng migration tiến.
Kết quả DB trống, nâng cấp từ main có dữ liệu, RLS và test nghiệp vụ ở
[báo cáo khách hàng](../docs/testing/test-cases/customers-main-ef.md).
Chỉ đã áp trên DB thử nghiệm riêng, chưa áp lên Supabase dùng chung.

Chạy trong `backend/`:

```powershell
dotnet ef migrations add <Ten> -p src/QTKD.Infrastructure -s src/QTKD.Infrastructure -c QtkdDbContext -o Persistence/Migrations
```

Sửa entity/configuration trước, rồi review file sinh ra. Thêm SQL cho CHECK/trigger/RLS nếu cần. Bảng mới phải bật RLS và thu hồi quyền `anon`/`authenticated` như các bảng khác. Sau đó chạy `npm run check` trong `DB/`.

Repository chỉ dùng EF Core LINQ. Khóa dòng PostgreSQL viết bằng `.ForUpdate()` / `.ForShare()` (`Persistence/RowLocks.cs`): interceptor nối `FOR UPDATE`/`FOR SHARE` vào câu SELECT; bảng chỉ dùng để lọc đặt trong `Any()` để không bị khóa. Advisory lock dùng `Database.AdvisoryLockAsync`, sequence dùng `QtkdDbContext.NextValueAsync`. Bộ seed của `QTKD.DbTool` vẫn chèn bằng SQL vì đọc fixture JSON theo tên bảng.

## File

| File | Vai trò |
| --- | --- |
| `data-dictionary/source-columns.json` | Bảng/cột/FK trích từ tài liệu nguồn; `DatabaseToolingTests` đối chiếu với model EF |
| `data-dictionary/DECISIONS.md` | Quyết định kiểu dữ liệu, ràng buộc, chuyển sang EF Core |
| `scripts/verify-supabase.sql` | Truy vấn đọc để kiểm tra sau migrate/seed |
| `scripts/bcrypt-interop.mjs` | Cầu nối bcryptjs cho test Identity của backend |
| `tests/*.mjs` | Test PGlite/E2E nêu trên |

## Dữ liệu demo

Dữ liệu thử phân công người duyệt (SYS-CTR-10): 3 hồ sơ "Chờ TP Kinh doanh / TP Pháp chế / Tổng Giám đốc phân công Demo" có lượt đang chạy với bước chưa có người duyệt; hồ sơ "Hợp đồng chờ rà soát Demo" có đủ người nên dùng để thử đổi người.

Seed có 6 phòng ban, 11 tài khoản thuộc 10 vai trò, khách hàng Active/Suspended, cây khu vực 3 cấp, dịch vụ, hợp đồng/phụ lục, bảng giá, sản lượng, thanh toán, lượt duyệt và phiên ký giả lập. Username dạng `demo.*`, email `example.invalid`; không có dữ liệu cá nhân thật. Fixture nằm trong `demo-seed.json` (tên bảng/cột thật). Seed .NET và test E2E dùng chung file này.

Tài khoản seed mới dùng bcrypt cost 12 từ `SEED_PASSWORD`, bật bắt buộc đổi mật khẩu. Chín tài khoản hiện có trên QTKD_DATH được bỏ bắt đổi lần đầu theo thao tác reset riêng ngày 02/11/2026 (xem [changelog Identity](../docs/specs/identity/CHANGELOG.md)), không thay đổi fixture tạo mới. Phiên đăng nhập mẫu đã thu hồi; OTP mẫu đã dùng và hết hạn. Grants ban đầu do migration `202611020003_identity` chèn; seed không khôi phục grants admin đã gỡ.

Đường dẫn `demo-placeholder/...` chỉ là metadata, không có file thật. Seed không upload Storage, gửi email hoặc gọi dịch vụ ký. Các trạng thái lịch sử Approved/Issued/Succeeded được nhập sẵn làm fixture, không phải kết quả đã chạy luồng nghiệp vụ.

Seed chạy trong một transaction: khóa advisory, `INSERT ... ON CONFLICT DO NOTHING` từng dòng, chỉ đặt `manager_id` khi còn trống, rồi kiểm tra ID. Natural key trùng với ID khác làm transaction thất bại. Đã kiểm tra seed chạy lại 2 lần trên PGlite; **chưa kiểm tra trên Supabase thật.**

Chưa coi các task/API Sprint 1/2/3 hoàn tất chỉ từ bộ schema này.

Contracts CRUD and cancellation integration: [setup](../backend/GETTING-STARTED.md).
