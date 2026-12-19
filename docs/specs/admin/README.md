# Quản trị tài khoản – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-ADM-01](../../archive/specs-cu/admin/SYS-ADM-01.md) | Tạo tài khoản người dùng | — |
| [SYS-ADM-02](../../archive/specs-cu/admin/SYS-ADM-02.md) | Vô hiệu hóa tài khoản người dùng | — |
| [SYS-ADM-03](SYS-ADM-03.md) | Kích hoạt lại tài khoản người dùng | — |
| [SYS-ADM-04](SYS-ADM-04.md) | Dashboard theo dõi hoạt động tài khoản phòng ban | — |
| [SYS-ADM-05](SYS-ADM-05.md) | Xem nhật ký hoạt động của từng tài khoản | — |
| [SYS-ADM-06](SYS-ADM-06.md) | Xem danh sách và chi tiết tài khoản người dùng | — |
| [SYS-ADM-07](SYS-ADM-07.md) | Xem danh sách phòng ban và trưởng phòng | — |
| [SYS-ADM-08](SYS-ADM-08.md) | Xem thông báo gửi lỗi | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `users`: DepartmentListPage, FailedNotificationsPage, UserListPage

### Service (`backend/src/QTKD.Application/Features`)

- `Identity`: IdentityService, PasswordRecoveryService

### Controller và API

**DepartmentsController**

- `GET /api/v1/departments`
- `POST /api/v1/departments`
- `PUT /api/v1/departments/{id:guid}`

**PermissionsController**

- `GET /api/v1/permissions`

**RolesController**

- `GET /api/v1/roles`
- `PUT /api/v1/roles/{code}/permissions`

**UsersController**

- `GET /api/v1/users`
- `GET /api/v1/users/{id:guid}`
- `POST /api/v1/users`
- `POST /api/v1/users/availability`
- `PUT /api/v1/users/{id:guid}`
- `POST /api/v1/users/{id:guid}/suspend`
- `POST /api/v1/users/{id:guid}/reactivate`
- `GET /api/v1/users/{id:guid}/status-history`
