# API Khu vực (UC-ARE-01, 02, 04, 12, 13)

Nguồn: `frontend/src/features/areas/api/areasApi.ts` và `frontend/src/mocks/areasServer.ts`. Quy ước chung (tiền tố, JWT, Idempotency-Key, mã lỗi) xem [list_api.md](../../../list_api.md).

> Endpoint là đề xuất từ chữ ký hàm FE, chưa đối chiếu đặc tả UC chi tiết và chưa được nhóm BE chốt.

| Method | Endpoint | UC | Hàm FE | Ghi chú |
|---|---|---|---|---|
| GET | `/areas?keyword&status&type&parentCode&page[&all=true]` | ARE-12 | `areasApi.search` | `all=true` cho sơ đồ cây, trả kèm `context` là các nút cha |
| GET | `/areas/tree` | ARE-01/02/04/12 | `areasApi.getTree` | Sơ đồ phân cấp hiện hành |
| GET | `/areas/{code}` | ARE-13 | `areasApi.getArea` | |
| POST | `/areas` | ARE-01 | `areasApi.create` | Idempotency-Key; `{draft}`; lỗi `DUPLICATE_CODE` / `DUPLICATE_NAME` / `INVALID_PARENT` |
| PUT | `/areas/{code}` | ARE-04 | `areasApi.update` | Idempotency-Key; `{baseVersion, draft, reason}` |
| GET | `/areas/{code}/references` | ARE-04 b2 | `areasApi.getReferences` | Tham chiếu trong bảng giá, hợp đồng, sản lượng – quyết định khóa mã (ARE-07). FE đang truyền `areaId`, nên thống nhất dùng `code` |
| PUT | `/areas/{code}/parent` | ARE-02 | `areasApi.changeParent` | Idempotency-Key; `{baseVersion, parentCode}` → `area`, `changes` (đường dẫn mới của các phân khu con), `previousParent`; chặn vòng lặp và quá 3 cấp |
| GET | `/areas/{code}/records/{group}` | ARE-13 | `areasApi.getRecords` | `group` = `services \| staff \| priceLists \| contracts` |
| POST | `/areas/{code}/exports` | ARE-13 (13.11) | `areasApi.recordExport` | `{sections}` → tên người xuất; ghi nhật ký |

## Đã có trên trang chi tiết, chưa gắn mã UC Sprint 1 (cần xác nhận phạm vi)

| Method | Endpoint | Hàm FE | Ghi chú |
|---|---|---|---|
| GET | `/areas/operation-catalogs` | `areasApi.getOperationCatalogs` | Nhân viên Khai thác, dịch vụ cảng |
| POST | `/areas/{code}/staff` | `areasApi.assignStaff` | `{staffCode, title, shift, since}`; chỉ Trưởng phòng Khai thác |
| POST | `/areas/{code}/staff/{staffCode}/end` | `areasApi.endStaff` | `{reason}` |
| PUT | `/areas/{code}/services` | `areasApi.setServices` | `{serviceNames, since, reason}` |
| POST | `/areas/{code}/status` | `areasApi.changeStatus` | `{baseVersion, status, reason}` |

## Lịch sử biến động (SYS-ARE-16)

Chỉ Trưởng phòng Khai thác và Ban Giám đốc; vai trò khác nhận 403 `FORBIDDEN`.

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/areas/{code}/history?from&to&actorId&action&page&size` | `action` = `create \| update \| parent \| suspend \| reactivate \| services \| staff`; `size` 10/20/50. Trả `actors` (người đã thao tác) và `items` mới nhất trước, gồm `changes` (cũ → mới), `beforeMissing`, `inheritedFrom` (sự kiện của khu vực cha) |
| POST | `/areas/{code}/history/exports` | CSRF; `{format: xlsx \| pdf, from, to, actorId, action}` → tập tin; ghi audit `AREA_HISTORY_EXPORTED` |

## Phụ thuộc module Sprint 2/3

Nhóm `priceLists` phụ thuộc module Bảng giá. Nên giữ endpoint nhưng trả rỗng ở Sprint 1.

## Bàn giao sản lượng khu vực cho OUT (UC-ARE-05)

Các endpoint dưới đây nằm dưới `/api/v1/areas/{areaId}/output-sources`. Trưởng phòng Khai thác cần quyền `areas.manage`, `outputs.view` và quản lý phòng ban được phân công tại khu vực.

| Method | Đường dẫn | Hành vi |
|---|---|---|
| GET | Gốc và `/options` | Tra cứu phiên bản nguồn mới nhất và hợp đồng/dịch vụ của khu vực. |
| POST | Gốc và `/{sourceId}` | Bàn giao chứng từ đã ký hoặc một phiên bản xác nhận lại. Gửi multipart với `payload` và `file-0`. |
| GET | `/{sourceId}/files/{revision}` | Tải chứng từ của phiên bản đã xác nhận. |

Tiếp nhận và cập nhật dòng OUT theo [API Sản lượng](../outputs/list_api-output.md).

## Sản lượng theo khu vực (SYS-ARE-14)

Nhân viên Khai thác chỉ xem khu vực được phân công và phân khu con (ngoài phạm vi trả 404); Trưởng phòng Khai thác, Kế toán và Ban Giám đốc xem mọi khu vực; vai trò khác nhận 403 `FORBIDDEN`.

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/areas/{code}/outputs?from&to&customer&service&subArea&includeChildren` | `from`/`to` dạng `yyyy-MM`, mặc định 3 kỳ gần nhất. Trả `totals` theo từng đơn vị tính (không cộng chéo), `items` (kỳ mới nhất trước, rồi theo khách hàng) với `periodStatus` = `open \| reconciled \| locked`, danh sách chọn `customers`, `services`, `subAreas` và `canOpenOutputs` |
| POST | `/areas/{code}/outputs/exports` | CSRF; `{format: xlsx \| pdf, ...điều kiện lọc}` → tập tin; ghi audit `AREA_OUTPUT_EXPORTED` |
