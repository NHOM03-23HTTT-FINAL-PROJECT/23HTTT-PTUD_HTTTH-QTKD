# Bảng giá – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-PRC-01](SYS-PRC-01.md) | Lập bảng giá dự thảo | [SYS-PRC-01-lap-bang-gia-du-thao.puml](../../diagrams/sequence/prices/SYS-PRC-01-lap-bang-gia-du-thao.puml) |
| [SYS-PRC-02](SYS-PRC-02.md) | Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng | [SYS-PRC-02-gui-bang-gia-ghi-nhan-xac-nhan.puml](../../diagrams/sequence/prices/SYS-PRC-02-gui-bang-gia-ghi-nhan-xac-nhan.puml) |
| [SYS-PRC-03](SYS-PRC-03.md) | Gửi bảng giá đã duyệt cho khách hàng và Phòng Kế toán | [SYS-PRC-03-gui-bang-gia-da-duyet.puml](../../diagrams/sequence/prices/SYS-PRC-03-gui-bang-gia-da-duyet.puml) |
| [SYS-PRC-04](SYS-PRC-04.md) | Đưa bảng giá vào áp dụng theo ngày hiệu lực | — |
| [SYS-PRC-05](SYS-PRC-05.md) | Tạo phiên bản mới bảng giá | — |
| [SYS-PRC-06](SYS-PRC-06.md) | Xác định ngày bắt đầu của phiên bản mới | — |
| [SYS-PRC-07](SYS-PRC-07.md) | Hủy bảng giá dự thảo | — |
| [SYS-PRC-08](SYS-PRC-08.md) | Chỉnh sửa bảng giá chưa được duyệt | — |
| [SYS-PRC-09](SYS-PRC-09.md) | Trình duyệt bảng giá | — |
| [SYS-PRC-10](SYS-PRC-10.md) | Rút bảng giá đang chờ duyệt | — |
| [SYS-PRC-11](SYS-PRC-11.md) | Xem xét và phê duyệt bảng giá ở cấp Trưởng phòng Kinh doanh | — |
| [SYS-PRC-12](SYS-PRC-12.md) | Phê duyệt bảng giá ở cấp Ban Giám đốc | — |
| [SYS-PRC-13](SYS-PRC-13.md) | Theo dõi tiến độ duyệt bảng giá | — |
| [SYS-PRC-14](SYS-PRC-14.md) | Tra cứu bảng giá và lịch sử phiên bản | — |
| [SYS-PRC-15](SYS-PRC-15.md) | Rà soát pháp lý bảng giá | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `pricing`: PriceListCreatePage, PriceListDetailPage, PriceListListPage, PriceLookupHistoryPage, PriceLookupPage

### Service (`backend/src/QTKD.Application/Features`)

- `Pricing`: PriceApprovalService, PriceConfirmationService, PriceListService, PriceLookupService

### Controller và API

**PriceVersionsController**

- `GET /api/v1/price-lists/{code}/date-basis`
- `GET /api/v1/price-lists/{code}/revision-context`
- `POST /api/v1/price-lists/{code}/revisions`
- `PUT /api/v1/price-lists/{code}/revision`
- `POST /api/v1/price-lists/{code}/retry-application`
- `POST /api/v1/price-lists/{code}/official/{party}`
- `PUT /api/v1/price-lists/{code}/recipient/{person:guid}`
- `POST /api/v1/price-lists/{code}/accounting-requests`

**PriceApprovalsController**

- `GET /api/v1/price-lists/{code}/approval`
- `GET /api/v1/price-lists/{code}/approval/submit-preview`
- `GET /api/v1/price-lists/{code}/approval/rounds/{roundId:guid}/attachments/{attachmentId:guid}`
- `POST /api/v1/price-lists/{code}/approval/submit`
- `POST /api/v1/price-lists/{code}/approval/withdraw`

**PriceListsController**

- `GET /api/v1/contracts/{contractCode}/price-list-options`
- `POST /api/v1/contracts/{contractCode}/price-lists`
- `GET /api/v1/appendices/{appendixCode}/price-list-options`
- `POST /api/v1/appendices/{appendixCode}/price-lists`
- `GET /api/v1/price-lists`
- `GET /api/v1/price-lists/{code}`
- `GET /api/v1/price-lists/{code}/signed-contract`
- `PUT /api/v1/price-lists/{code}`
- `POST /api/v1/price-lists/{code}/cancel`
- `POST /api/v1/price-lists/{code}/sends`
- `POST /api/v1/price-lists/{code}/responses`
- `GET /api/v1/price-lists/{code}/responses/{id:guid}/document`
- `GET /api/v1/price-lists/{code}/export`

**PriceLookupController**

- `GET /api/v1/price-lists/lookup/options`
- `GET /api/v1/price-lists/lookup`
- `GET /api/v1/price-lists/lookup/coverage`
- `GET /api/v1/price-lists/{code}/history`

**PriceTasksController**

- `GET /api/v1/price-lists/tasks`

**PublicPriceResponseController**

- `GET /api/v1/price-responses/public/{token}`
- `POST /api/v1/price-responses/public/{token}`
