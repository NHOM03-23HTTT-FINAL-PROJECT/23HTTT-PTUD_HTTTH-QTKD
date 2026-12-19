# Chức năng chung – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [UC-CHUNG-01](../../archive/specs-cu/common/UC-CHUNG-01.md) | Đăng nhập | [UC-CHUNG-01-dang-nhap.puml](../../diagrams/sequence/common/UC-CHUNG-01-dang-nhap.puml) |
| [UC-CHUNG-02](../../archive/specs-cu/common/UC-CHUNG-02.md) | Quên mật khẩu | [UC-CHUNG-02-quen-mat-khau.puml](../../diagrams/sequence/common/UC-CHUNG-02-quen-mat-khau.puml) |
| [UC-CHUNG-03](../../archive/specs-cu/common/UC-CHUNG-03.md) | Đăng xuất | [UC-CHUNG-03-dang-xuat.puml](../../diagrams/sequence/common/UC-CHUNG-03-dang-xuat.puml) |
| [UC-CHUNG-04](../../archive/specs-cu/common/UC-CHUNG-04.md) | Đổi mật khẩu | [UC-CHUNG-04-doi-mat-khau.puml](../../diagrams/sequence/common/UC-CHUNG-04-doi-mat-khau.puml) |
| [UC-CHUNG-05](../../archive/specs-cu/common/UC-CHUNG-05.md) | Xem thông báo | [UC-CHUNG-05-xem-thong-bao.puml](../../diagrams/sequence/common/UC-CHUNG-05-xem-thong-bao.puml) |
| [UC-CHUNG-06](../../archive/specs-cu/common/UC-CHUNG-06.md) | Tra cứu nhật ký truy vết | [UC-CHUNG-06-tra-cuu-nhat-ky-truy-vet.puml](../../diagrams/sequence/common/UC-CHUNG-06-tra-cuu-nhat-ky-truy-vet.puml) |
| [UC-CHUNG-07](../../archive/specs-cu/common/UC-CHUNG-07.md) | Xem trang làm việc theo vai trò (dashboard theo role) | [UC-CHUNG-07-xem-trang-lam-viec-theo-vai-tro.puml](../../diagrams/sequence/common/UC-CHUNG-07-xem-trang-lam-viec-theo-vai-tro.puml) |
| [UC-CHUNG-08](../../archive/specs-cu/common/UC-CHUNG-08.md) | Tự động lưu nháp và khôi phục hồ sơ đang nhập dở | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `auth`: ChangePasswordPage, ForcedPasswordChangePage, ForgotPasswordPage, LoginPage
- `notifications`: NotificationOpenPage, NotificationsPage
- `audit-logs`: AuditLogPage
- `dashboard`: ActivityDashboardPage, BoardResultsPage, DashboardPage

### Service (`backend/src/QTKD.Application/Features`)

- `Identity`: IdentityService, PasswordRecoveryService
- `Notifications`: NotificationService
- `Audit`: AuditLogService
- `Dashboard`: AccountingDashboardService, AdminActivityService, BoardDashboardService, LegalDashboardService, OperationsManagerDashboardService, OperationsStaffDashboardService, SalesDashboardService, SalesManagerDashboardService
- `Drafts`: DocumentDraftService

### Controller và API

**AuditLogsController**

- `GET /api/v1/audit-logs`
- `GET /api/v1/audit-logs/options`
- `GET /api/v1/audit-logs/{id:guid}`

**DashboardController**

- `GET /api/v1/dashboard/sales-staff`
- `GET /api/v1/dashboard/sales-manager`
- `GET /api/v1/dashboard/accounting`
- `GET /api/v1/dashboard/legal`
- `GET /api/v1/dashboard/legal/conclusions`
- `GET /api/v1/dashboard/board`
- `GET /api/v1/dashboard/board/results`
- `GET /api/v1/dashboard/admin/failed-notifications`
- `GET /api/v1/dashboard/admin/activity`
- `GET /api/v1/dashboard/operations-staff`
- `GET /api/v1/dashboard/operations-manager`

**DraftsController**

- `GET /api/v1/drafts/{formKey}`
- `PUT /api/v1/drafts/{formKey}`
- `DELETE /api/v1/drafts/{formKey}`

**AuthController**

- `POST /api/v1/auth/login`
- `POST /api/v1/auth/refresh`
- `POST /api/v1/auth/logout`
- `GET /api/v1/auth/session`
- `POST /api/v1/auth/activity`
- `POST /api/v1/auth/password/change`

**PasswordRecoveryController**

- `POST /api/v1/auth/password/recovery/send`
- `POST /api/v1/auth/password/recovery/verify`
- `POST /api/v1/auth/password/recovery/reset`

**NotificationsController**

- `GET /api/v1/notifications`
- `GET /api/v1/notifications/unread-count`
- `POST /api/v1/notifications/{id:guid}/read`
- `POST /api/v1/notifications/read-all`
