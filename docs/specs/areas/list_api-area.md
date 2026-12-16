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

Các endpoint dưới đây nằm dưới `/api/v1/areas/{areaId}/output-sources`. Bàn giao và `/options` cần quyền `areas.manage`, là Trưởng phòng Khai thác quản lý phòng ban được phân công tại khu vực. Danh sách và tải chứng từ cần `areas.view`: Trưởng phòng Khai thác, Nhân viên Kế toán, Kế toán trưởng, Ban Giám đốc xem mọi khu vực, Nhân viên Khai thác chỉ khu vực được phân công (ngoài phạm vi 404); vai trò khác nhận 403 `FORBIDDEN`.

| Method | Đường dẫn | Hành vi |
|---|---|---|
| GET | Gốc | Phiên bản bàn giao mới nhất của khu vực; `receivedRevision` cho biết tình trạng tiếp nhận (null: Chờ tiếp nhận; bằng `revision`: Đã tiếp nhận; nhỏ hơn: Có phiên bản mới chờ tiếp nhận). `expectedQuantity` là số lượng dự kiến của dòng hợp đồng theo dịch vụ tại khu vực (null khi hợp đồng không khai báo), `handedOverQuantity` là tổng đã bàn giao của hợp đồng và dịch vụ đó. |
| GET | `/options` | Hợp đồng Đã ký hoặc Có hiệu lực có hạng mục tại khu vực và dịch vụ trong danh mục của khu vực. `progress` liệt kê `expected` và `handedOver` theo từng cặp hợp đồng và dịch vụ. |
| POST | Gốc và `/{sourceId}` | Bàn giao chứng từ đã ký hoặc một phiên bản xác nhận lại. Gửi multipart với `payload` và `file-0`. |
| GET | `/{sourceId}/files/{revision}` | Tải chứng từ của phiên bản đã xác nhận. |

Số lượng dự kiến lấy từ dòng dịch vụ của hợp đồng chính (không gồm phụ lục) và tính cho cả hợp đồng. Tổng đã bàn giao chỉ cộng phiên bản mới nhất của mỗi chứng từ. Biểu mẫu bàn giao hiện dự kiến, đã bàn giao và còn lại ở chế độ chỉ đọc, không tự điền số lượng; vượt dự kiến chỉ cảnh báo, vẫn cho bàn giao.

Lỗi khi bàn giao:

| HTTP | Mã | Khi nào |
|---|---|---|
| 422 | `OUTPUT_INVALID` | Thiếu hoặc sai trường; `details.fieldErrors` theo `contractId`, `serviceId`, `quantity`, `unit`, `performedAt`, `reference`, `areaCode`, `areaName`, `reason`, `file`, `confirmed`. |
| 422 | `OUTPUT_OUTSIDE_TERM`, `OUTPUT_OUTSIDE_SERVICE`, `OUTPUT_AREA_UNAVAILABLE`… | Kiểm tra hợp đồng/dịch vụ; `details.fieldErrors` chỉ trường liên quan. |
| 409 | `OUTPUT_LOCKED` | Kỳ ghi nhận (tháng của ngày thực hiện) của hợp đồng đã khóa; `details.period`. |
| 409 | `OUTPUT_SOURCE_REFERENCE_EXISTS` | Số chứng từ đã bàn giao cho hợp đồng tại khu vực, ở bất kỳ kỳ nào; `details.sourceId` là dòng hiện có để xác nhận lại, `details.period` là kỳ của dòng đó. |
| 409 | `OUTPUT_STALE` | Xác nhận lại trên phiên bản không còn mới nhất. |

Bàn giao mới chưa được tiếp nhận nằm trong `blockers` của kỳ cùng hợp đồng và tháng, nên kỳ không trình hoặc khóa được cho tới khi tiếp nhận; bàn giao mới vào kỳ đã chuyển xem xét đưa kỳ về nháp.

Tiếp nhận và cập nhật dòng OUT theo [API Sản lượng](../outputs/list_api-output.md).

## Sản lượng theo khu vực (SYS-ARE-14)

Nhân viên Khai thác chỉ xem khu vực được phân công và phân khu con (ngoài phạm vi trả 404); Trưởng phòng Khai thác, Nhân viên Kế toán, Kế toán trưởng và Ban Giám đốc xem mọi khu vực; Kế toán trưởng chỉ xem, không ghi nhận, đối soát hay bàn giao; vai trò khác nhận 403 `FORBIDDEN`.

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/areas/{code}/outputs?from&to&customer&service&subArea&includeChildren` | `from`/`to` dạng `yyyy-MM`, mặc định 3 kỳ gần nhất. Trả `totals` theo từng đơn vị tính (không cộng chéo), `items` (kỳ mới nhất trước, rồi theo khách hàng) với `periodStatus` = `open \| reconciled \| locked`, danh sách chọn `customers`, `services`, `subAreas` và `canOpenOutputs` |
| POST | `/areas/{code}/outputs/exports` | CSRF; `{format: xlsx \| pdf, ...điều kiện lọc}` → tập tin; ghi audit `AREA_OUTPUT_EXPORTED` |

## Nhập khu vực từ tập tin (SYS-ARE-13)

Quyền `areas.create` (Trưởng phòng Khai thác); vai trò khác nhận 403. Các lệnh POST gửi CSRF và `multipart/form-data` với trường `file` (.xlsx, tối đa 5 MB, trang "Khu vực" đủ tiêu đề cột, 1–500 dòng dữ liệu).

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/areas/import-template` | Biểu mẫu .xlsx gồm trang Khu vực, Hướng dẫn, Loại mặt bằng |
| POST | `/areas/import/check` | Không ghi dữ liệu. Trả `{fileName, total, validCount, errorCount, rows}`; mỗi dòng `{row, code, name, parentCode, level, valid, note}` theo thứ tự trong tập tin, `level` là cấp dự kiến (null khi chưa xác định được khu vực cha) |
| POST | `/areas/import/check-report` | Tập tin gốc thêm cột Kết quả và Ghi chú |
| POST | `/areas/import` | Kiểm tra lại với dữ liệu mới nhất, tra tọa độ từ địa chỉ, tạo các dòng còn hợp lệ (khu vực cha trước khu vực con), lưu lượt nhập kèm tập tin nguồn và báo cáo; mỗi khu vực có nhật ký `AREA_CREATED` ghi mã lượt nhập. Trả `{importCode, fileName, importedAt, importedBy, createdCount, errorCount, rows}` |
| GET | `/areas/imports/{importCode}/report` | Báo cáo kết quả đã lưu của lượt nhập |

Lỗi: 400 `IMPORT_INVALID_FILE` `{message, problems, missingHeaders}` (sai định dạng, quá 5 MB, thiếu trang hoặc tiêu đề cột, quá 500 dòng, không có dòng dữ liệu); 400 `IMPORT_UNREADABLE` (tập tin hỏng hoặc có mật khẩu); 409 `IMPORT_NO_VALID_ROWS` `{rows}` khi lúc lưu không còn dòng hợp lệ; 409 `IMPORT_SAVE_FAILED` khi lưu thất bại, không khu vực nào được tạo. Biểu mẫu không có cột Vĩ độ/Kinh độ như bước 3 của đặc tả: tọa độ lấy từ cột Địa chỉ. Lệnh nhập tra tọa độ qua OpenStreetMap Nominatim (chỉ trong Việt Nam, 1 yêu cầu/giây, mỗi địa chỉ khác nhau tra một lần, tối đa 60 địa chỉ mỗi lượt); lệnh kiểm tra không tra. Không tìm được tọa độ thì khu vực vẫn được tạo, dòng có `valid: true` kèm `note` "Không tìm được tọa độ từ địa chỉ". Địa chỉ không được lưu vào hồ sơ khu vực.
