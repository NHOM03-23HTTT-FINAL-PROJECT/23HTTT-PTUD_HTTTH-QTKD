# Sản lượng – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-OUT-01](SYS-OUT-01.md) | Ghi nhận sản lượng thực hiện | — |
| [SYS-OUT-02](SYS-OUT-02.md) | Điều chỉnh sản lượng trước khóa kỳ | — |
| [SYS-OUT-03](SYS-OUT-03.md) | Tổng hợp và khóa kỳ sản lượng | — |
| [SYS-OUT-04](SYS-OUT-04.md) | Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ | — |
| [SYS-OUT-05](SYS-OUT-05.md) | Tra cứu sản lượng theo quyền | — |
| [SYS-OUT-06](SYS-OUT-06.md) | Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ | — |
| [SYS-OUT-07](SYS-OUT-07.md) | Xem xét và xác nhận khóa kỳ sản lượng | — |
| [SYS-OUT-09](SYS-OUT-09.md) | Lập và trình đề nghị mở khóa kỳ sản lượng | — |
| [SYS-OUT-10](SYS-OUT-10.md) | Xem xét và phê duyệt đề nghị mở khóa đặc biệt | — |
| [SYS-OUT-11](SYS-OUT-11.md) | Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh | — |
| [SYS-OUT-13](SYS-OUT-13.md) | Tra cứu danh sách và thông tin sản lượng theo quyền hạn | — |
| [SYS-OUT-14](SYS-OUT-14.md) | Tra cứu lịch sử điều chỉnh và phiên bản sản lượng | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `outputs`: OutputAreaSourcePage, OutputDetailPage, OutputEditPage, OutputEntryPage, OutputHistoryPage, OutputListPage, OutputPeriodPage, OutputPeriodsPage, OutputUnlockFormPage, OutputUnlockRequestsPage

### Service (`backend/src/QTKD.Application/Features`)

- `Outputs`: OutputService

### Controller và API

**OutputsController.Unlocks**

- `GET /api/v1/outputs/unlock-requests`
- `GET /api/v1/outputs/unlock-requests/{id:guid}`
- `GET /api/v1/outputs/unlock-requests/{id:guid}/files/{file:guid}`
- `GET /api/v1/outputs/unlock-requests/{id:guid}/lines/{line:guid}/files/{file:guid}`
- `GET /api/v1/outputs/periods/{id:guid}/unlock-preview`
- `POST /api/v1/outputs/periods/{id:guid}/unlock-impact`
- `POST /api/v1/outputs/periods/{id:guid}/unlock-requests`
- `POST /api/v1/outputs/unlock-requests/{id:guid}/decision`
- `POST /api/v1/outputs/unlock-requests/{id:guid}/open`
- `GET /api/v1/outputs/unlock-requests/{id:guid}/relock-preview`
- `POST /api/v1/outputs/unlock-requests/{id:guid}/relock`
- `GET /api/v1/outputs/periods/{id:guid}/history`
- `GET /api/v1/outputs/periods/{id:guid}/history/detail`
- `GET /api/v1/outputs/periods/{id:guid}/history/{version:guid}/payments/{statement:guid}`
- `GET /api/v1/outputs/periods/{id:guid}/history/{version:guid}/lines/{line:guid}/files/{file:guid}`
- `GET /api/v1/outputs/{line:guid}/reconciliation`
- `POST /api/v1/outputs/{line:guid}/reconciliation`
- `POST /api/v1/outputs/{line:guid}/reconciliation/close`

**OutputsController**

- `GET /api/v1/outputs/options`
- `GET /api/v1/outputs/filter-options`
- `GET /api/v1/outputs/entry-options`
- `GET /api/v1/outputs/{id:guid}/entry-options`
- `GET /api/v1/outputs`
- `GET /api/v1/outputs/{id:guid}`
- `GET /api/v1/outputs/{id:guid}/files/{file:guid}`
- `GET /api/v1/outputs/area-sources`
- `GET /api/v1/outputs/area-sources/{id:guid}/files/{revision:int}`
- `POST /api/v1/outputs/area-sources/{id:guid}/receive`
- `POST /api/v1/outputs/area-sources/{id:guid}/revise`
- `GET /api/v1/areas/{areaId:guid}/output-sources`
- `GET /api/v1/areas/{areaId:guid}/output-sources/options`
- `GET /api/v1/areas/{areaId:guid}/output-sources/{id:guid}/files/{revision:int}`
- `POST /api/v1/areas/{areaId:guid}/output-sources`
- `POST /api/v1/areas/{areaId:guid}/output-sources/{id:guid}`
- `POST /api/v1/outputs/check`
- `POST /api/v1/outputs`
- `POST /api/v1/outputs/{id:guid}/adjust`
- `GET /api/v1/outputs/periods`
- `GET /api/v1/outputs/periods/{id:guid}`
- `POST /api/v1/outputs/periods/{id:guid}/submit`
- `POST /api/v1/outputs/periods/{id:guid}/return`
- `POST /api/v1/outputs/periods/{id:guid}/lock`
