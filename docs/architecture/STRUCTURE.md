# Kiến trúc và bản đồ module

## Tổng quan

```text
Trình duyệt → frontend (React) → /api/v1 → Controller → Service → Repository → PostgreSQL (schema qtkd)
                                              Api       Application  Infrastructure
```

Tác vụ nền chạy trong cùng tiến trình API: vòng đời hợp đồng, hiệu lực bảng giá, gửi email ký, gửi thông báo.

## Nguyên tắc tổ chức

- **Chia theo module nghiệp vụ.** Một module có thư mục tương ứng ở frontend, các tầng backend, test và đặc tả.
- **Bốn tầng backend.** Api và Infrastructure phụ thuộc Application; Application phụ thuộc Domain. Application khai báo interface trong `Common/Interfaces/`, Infrastructure cài đặt.
- **Controller mỏng.** Lấy người thao tác, gọi service, trả kết quả. Nghiệp vụ nằm ở service và Domain.
- **Phân quyền ở backend.** Mỗi mã quyền trong `PermissionCatalog` là một policy cùng tên, dùng qua `[Authorize(Policy = "<mã quyền>")]`. Người thao tác lấy qua `ICurrentActor`. Phạm vi hồ sơ, người được giao và trạng thái kiểm tra trong service hoặc repository.
- **CSRF.** Action ghi dùng `[RequireCsrf]`: cần header `X-QTKD-CSRF: 1` và `Origin` nằm trong `Cors:Origins`. Trang công khai mở bằng liên kết riêng có cơ chế kiểm tra token riêng.
- **Lỗi nghiệp vụ** ném `BusinessException(code, status, details)`; middleware trong `Program.cs` đổi thành JSON. Phê duyệt hợp đồng dùng `ReviewFailure`, xác thực dùng `IdentityFailure`.
- **Phê duyệt dùng chung `WorkflowEngine`** trong `Features/Workflows`. Khóa bước, vai trò và trạng thái thuộc module của từng loại hồ sơ. Tuyến Ban Giám đốc theo giá trị nằm ở `BoardApprovalPolicy`.
- **Audit chỉ được thêm.** Trigger chặn sửa và xóa `audit_log`. Ghi audit trong cùng transaction với thay đổi nghiệp vụ.
- **API không tự đổi schema.** Migration áp bằng `QTKD.DbTool`.

## Bản đồ module

Tên thư mục trong `Application/Features`, `Api/Controllers` và `frontend/src/features`:

| Module backend | Controller | Frontend | Nội dung |
| --- | --- | --- | --- |
| `Identity` | `Identity` | `auth`, `users` | Đăng nhập, phiên, quên mật khẩu, tài khoản, phòng ban, vai trò, quyền |
| `Audit` | `Audit` | `audit-logs` | Tra cứu nhật ký truy vết |
| `Customers` | `Customers` | `customers` | Khách hàng, liên hệ, tạm ngưng và kích hoạt, hồ sơ xuất hóa đơn |
| `Areas` | `Areas` | `areas` | Khu vực, phân công, dịch vụ, nhập từ bảng tính, bàn giao sản lượng |
| `Contracts` | `Contracts` | `contracts` | Hợp đồng, phụ lục, tệp, rút và hủy, gia hạn |
| `ContractExits` | `Contracts` | `contracts` | Hủy ngang, chấm dứt hợp đồng |
| `ContractApprovals` | `ContractApprovals` | `contracts` | Rà soát, phê duyệt, phân công, phối hợp |
| `Workflows` | — | — | Phần phê duyệt dùng chung |
| `Signatures` | `Signatures` | `contracts` | Ký điện tử và trang ký công khai |
| `Prices`, `Pricing` | `Prices`, `Pricing` | `pricing` | Phiên bản bảng giá, duyệt, gửi khách hàng, tra cứu giá |
| `Outputs` | `Outputs` | `outputs` | Sản lượng, khóa kỳ, mở khóa, tiếp nhận từ khu vực |
| `Payments` | `Payments` | `payments` | Bảng thanh toán, đối soát, duyệt, ký, phát hành, hủy |
| `Notifications` | `Notifications` | `notifications` | Thông báo trong ứng dụng |
| `Dashboard` | `Dashboard` | `dashboard` | Trang làm việc theo vai trò |
| `Drafts` | `Drafts` | `lib/drafts`, `components/draft` | Lưu nháp biểu mẫu |

Đặc tả từng module và danh sách trang, service, endpoint: [docs/specs](../specs/README.md).

## Mẫu module (Controller → Service → Repository)

Module mẫu: **Notifications**. Một số module cũ đặt file khác mẫu, ví dụ service nằm ngay ở gốc `Features/<Module>`; khi sửa thì giữ cấu trúc của module đó, không nhân bản sang module mới.

```text
backend/src/
├─ QTKD.Api/Controllers/<Module>/<Module>Controller.cs
│     [ApiController], [Route("api/v1/<module>")], [Authorize(Policy = "<mã quyền>")],
│     [RequireCsrf] cho action ghi. Không chứa nghiệp vụ.
├─ QTKD.Application/
│  ├─ Common/Interfaces/I<Module>Repository.cs     Interface truy cập dữ liệu
│  └─ Features/<Module>/
│     ├─ Dtos/<Module>Dtos.cs                      Request và response
│     ├─ Validators/<Module>Validator.cs           Kiểm tra đầu vào, ném BusinessException
│     └─ Services/<Module>Service.cs               Nghiệp vụ; không biết HTTP, không dùng DbContext
├─ QTKD.Domain/                                    Entity, enum, quy tắc
└─ QTKD.Infrastructure/
   ├─ Repositories/<Module>Repository.cs           EF Core LINQ; truy vấn lọc theo phạm vi người dùng
   └─ Persistence/Configurations/<Module>/         Cấu hình bảng
```

Luồng một request:

1. Controller lấy người thao tác từ `ICurrentActor`.
2. Service kiểm tra đầu vào và áp quy tắc nghiệp vụ.
3. Repository đọc, ghi qua `QtkdDbContext`.
4. Service đổi entity thành DTO, controller trả JSON.

Đăng ký DI: repository trong `QtkdPersistence.AddQtkdPersistence`, service trong `Program.cs`.

Không thêm interface cho service, mapper riêng hay mỗi DTO một file khi chưa cần.

## Truy cập dữ liệu

- Repository dùng EF Core LINQ trên `QtkdDbContext`.
- Khóa dòng bằng `.ForUpdate()` hoặc `.ForShare()`, khóa theo khóa logic bằng `Database.AdvisoryLockAsync`; cả hai ở `Persistence/RowLocks.cs`.
- Xung đột sửa đồng thời kiểm tra bằng phiên bản người dùng đã đọc; lệch thì trả 409.
- Thao tác tạo và gửi dùng `Idempotency-Key` để chịu được gửi lặp.
- Đổi bảng thì tạo migration và chạy `npm run check` trong `DB/`. Chi tiết: [DB/README.md](../../DB/README.md).

## Kiểm thử

| Vị trí | Nội dung |
| --- | --- |
| `UnitTests/<Module>/` | Quy tắc, validator, service với repository giả. Mẫu: `Notifications/NotificationServiceTests.cs` |
| `IntegrationTests/<Module>ApiTests.cs` | API qua `ApiFactory`: quyền, CSRF, dạng dữ liệu. Mẫu: `NotificationApiTests.cs` |
| `IntegrationTests/<Module>RepositorySqliteTests.cs` | Truy vấn LINQ trên SQLite. Mẫu: `NotificationRepositorySqliteTests.cs` |
| `IntegrationTests/*PostgresRollbackTests.cs` | Khóa dòng, trigger trên PostgreSQL tạm |
| `DB/tests/` | Luồng API trên PostgreSQL tạm |

Cách chạy và biến môi trường: [docs/testing](../testing/README.md).

## Thư mục của repo

| Đường dẫn | Vai trò |
| --- | --- |
| `frontend/` | Ứng dụng web, xem [frontend/README.md](../../frontend/README.md) |
| `backend/` | API, công cụ DB, test, xem [backend/README.md](../../backend/README.md) |
| `DB/` | Lệnh npm, tài liệu schema, test PostgreSQL tạm |
| `docs/` | Đặc tả, sơ đồ, API, quyết định, hướng dẫn |
| `context/` | Bối cảnh, quy tắc đề bài, phạm vi sprint |
| `AGENTS.md`, `.agents/`, `.claude/`, `.codex/` | Quy tắc, vai trò và skill cho agent |

## Thêm một module mới

1. Viết đặc tả ở `docs/specs/<module>/`.
2. Có bảng mới: thêm entity, cấu hình bảng và migration.
3. Backend: tạo các file theo [mẫu module](#mẫu-module-controller--service--repository) và đăng ký DI. Quyền mới thêm vào `PermissionCatalog`, migration cấp quyền, `demo-seed.json` và `frontend/src/constants/roles.ts`.
4. Hồ sơ cần phê duyệt: dùng `WorkflowEngine`, không viết luồng duyệt riêng.
5. Test theo bảng ở mục Kiểm thử.
6. Frontend: tạo `features/<module>/`, khai báo route trong `constants/routes.ts` và `app/router/AppRouter.tsx`.
7. Thêm dòng vào bản đồ module và cập nhật [docs/api](../api/README.md).
