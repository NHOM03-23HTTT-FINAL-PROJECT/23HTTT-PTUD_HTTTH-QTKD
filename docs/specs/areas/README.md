# Khu vực khai thác – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-ARE-01](SYS-ARE-01.md) | Tạo mới khu vực khai thác | — |
| [SYS-ARE-02](SYS-ARE-02.md) | Thiết lập cấu trúc phân cấp mặt bằng cảng | — |
| [SYS-ARE-03](SYS-ARE-03.md) | Cập nhật thông tin và quy chuẩn kỹ thuật khu vực | — |
| [SYS-ARE-04](SYS-ARE-04.md) | Tra cứu danh sách và tìm kiếm khu vực khai thác | — |
| [SYS-ARE-05](SYS-ARE-05.md) | Xem hồ sơ chi tiết và thông tin liên kết của khu vực | — |
| [SYS-ARE-06](SYS-ARE-06.md) | Điều chuyển vị trí phân cấp khu vực (Re-parenting) | — |
| [SYS-ARE-07](SYS-ARE-07.md) | Tạm ngưng hoạt động khu vực khai thác | — |
| [SYS-ARE-08](SYS-ARE-08.md) | Kích hoạt lại khu vực đã tạm ngưng | — |
| [SYS-ARE-09](SYS-ARE-09.md) | Gán danh mục dịch vụ được phép khai thác tại khu vực | — |
| [SYS-ARE-10](SYS-ARE-10.md) | Phân công nhân sự phụ trách khu vực khai thác | — |
| [SYS-ARE-11](SYS-ARE-11.md) | Tra cứu bảng giá dịch vụ áp dụng theo khu vực | — |
| [SYS-ARE-12](SYS-ARE-12.md) | Tra cứu hợp đồng và khách hàng liên kết theo khu vực | — |
| [SYS-ARE-13](SYS-ARE-13.md) | Nhập danh mục khu vực từ tập tin bảng tính | — |
| [SYS-ARE-14](../../archive/specs-cu/areas/SYS-ARE-14.md) | Tra cứu và theo dõi sản lượng thực hiện theo khu vực | — |
| [SYS-ARE-15](../../archive/specs-cu/areas/SYS-ARE-15.md) | Đối soát và bàn giao sản lượng khu vực | — |
| [SYS-ARE-16](SYS-ARE-16.md) | Xem lịch sử biến động và nhật ký kiểm toán khu vực | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `areas`: AreaCreatePage, AreaDetailPage, AreaEditPage, AreaLookupPage

### Service (`backend/src/QTKD.Application/Features`)

- `Areas`: AreaImportService, AreasService

### Controller và API

**AreaImportsController**

- `GET /api/v1/areas/import-template`
- `POST /api/v1/areas/import/check`
- `POST /api/v1/areas/import/check-report`
- `POST /api/v1/areas/import`
- `GET /api/v1/areas/imports/{importCode}/report`

**AreasController**

- `GET /api/v1/areas`
- `GET /api/v1/areas/tree`
- `GET /api/v1/areas/lookup`
- `GET /api/v1/areas/operation-catalogs`
- `GET /api/v1/areas/dashboard`
- `GET /api/v1/areas/{idOrCode}`
- `POST /api/v1/areas`
- `PUT /api/v1/areas/{idOrCode}`
- `PUT /api/v1/areas/{idOrCode}/parent`
- `PATCH /api/v1/areas/{idOrCode}/status`
- `POST /api/v1/areas/{idOrCode}/assignments`
- `POST /api/v1/areas/{idOrCode}/assignments/{assignmentIdOrStaffCode}/end`
- `PUT /api/v1/areas/{idOrCode}/services`
- `GET /api/v1/areas/{idOrCode}/references`
- `GET /api/v1/areas/{idOrCode}/price-lists`
- `GET /api/v1/areas/{idOrCode}/contracts`
- `GET /api/v1/areas/{idOrCode}/history`
- `POST /api/v1/areas/{idOrCode}/history/exports`
- `GET /api/v1/areas/{idOrCode}/outputs`
- `POST /api/v1/areas/{idOrCode}/outputs/exports`
