# API sản lượng Sprint 2

Module triển khai US-OUT-01 đến US-OUT-07 và US-OUT-13. Thiết kế giao diện lấy từ [trang Sản lượng trong Figma](https://www.figma.com/design/BF3HZlqrRjne0QChadhzJV/PTUD-ERP---App-shell---Dashboard-theo-vai-tr%C3%B2?node-id=437-25190).

| Phương thức và đường dẫn dưới `/api/v1/outputs` | Quyền | Nội dung |
| --- | --- | --- |
| `GET /` | `outputs.view` | Danh sách 20 dòng/trang. Bộ lọc gồm `customerId`, `contractId`, `serviceId`, `areaId`, `from`, `to`, `status` và `page`. |
| `GET /options` | `outputs.view` | Hợp đồng, dịch vụ và khu vực trong phạm vi tra cứu hoặc ghi nhận. |
| `GET /{id}`, `GET /{id}/files/{file}` | `outputs.view` | Chi tiết, điều chỉnh và tải chứng từ. API kiểm tra lại phạm vi của bản ghi. |
| `POST /check`, `POST /` | `outputs.create` | Kiểm tra từng dòng và chỉ ghi nhận khi cả lô hợp lệ. |
| `POST /{id}/adjust` | `outputs.adjust` | Lưu phiên bản mới với `version` hiện hành, `reason` và chứng từ điều chỉnh. |
| `GET /periods`, `GET /periods/{id}` | `outputs.view` | Danh sách kỳ và chi tiết tổng hợp. Kỳ tổng hợp chỉ hiện khi toàn bộ dòng thuộc phạm vi xem. |
| `POST /periods/{id}/submit` | `outputs.submit` | Chuyển revision hiện tại cho Trưởng phòng Khai thác. |
| `POST /periods/{id}/return`, `POST /periods/{id}/lock` | `outputs.lock` | Trả về kèm lý do hoặc khóa revision đã trình. API xác minh người dùng đang quản lý đúng phòng ban. |
| `GET /area-sources` | `outputs.create` | Trả về `503 OUTPUT_ARE05_UNAVAILABLE` cho đến khi có nguồn ARE-05 đã xác nhận. |

Theo [ADR 0004](../../decisions/0004-output-recording-and-filtering.md), API chặn ghi nhận và điều chỉnh khi hợp đồng chưa ký đủ, thiếu căn cứ xác minh mốc ký hoặc dịch vụ phát sinh trước lúc hai bên ký đủ. Hợp đồng ngoài hiệu lực, dịch vụ ngoài phạm vi và khu vực chưa đủ điều kiện cũng bị từ chối ghi. `/check` trả mã trong `error` theo từng dòng, còn yêu cầu ghi bị từ chối trả HTTP 422. Trùng nguồn vẫn trả HTTP 409.

Migration `20261127100200_OutputRejectExceptions` bỏ trạng thái `Exception` và cột `exception_code`. Dòng cũ chưa xác nhận tiếp tục chặn khóa kỳ cho tới khi được điều chỉnh hợp lệ. Lý do cũ được giữ trong lịch sử phiên bản và audit.

Yêu cầu ghi dùng Bearer token và cơ chế CSRF dùng chung. Ghi nhận, kiểm tra và điều chỉnh gửi multipart với trường JSON `payload` và các trường tệp `file-0`, `file-1` theo thứ tự dòng. Mỗi dòng nhập tay cần mã nguồn ổn định để chống ghi nhận trùng. Các thao tác kỳ gửi JSON có `revision`, kèm `reason` khi trả về.

Kỳ sản lượng là một hợp đồng trong tháng `YYYY-MM`. Thời điểm phát sinh được đối chiếu theo giờ Việt Nam. Chỉ dòng có đủ chứng từ và đã xác nhận đủ điều kiện khóa. Thiếu bảng giá Effective sinh cảnh báo. Kế toán tra cứu số liệu đã khóa.

Mã và tên khu vực được lưu cùng bản ghi khi ghi nhận hoặc điều chỉnh. Các lần đổi tên hoặc mã trước lần ghi nhận đầu tiên hiện chưa thể truy hồi vì lịch sử Khu vực thiếu giá trị trước/sau.

Nguồn ARE-05 cần cung cấp ID dòng ổn định, thông tin khu vực, dịch vụ, số lượng, đơn vị, thời điểm phát sinh, bằng chứng và kết quả xác nhận. Màn tiếp nhận dùng trạng thái lỗi nguồn trong Figma cho tới khi có API nguồn.

Kiểm tra bằng `npm run test:outputs --prefix DB` sau khi build API. Test mặc định dùng PostgreSQL WASM tách biệt. Với PostgreSQL cục bộ dành riêng cho test, đặt `QTKD_OUTPUTS_POSTGRES_PORT` để kiểm tra ghi đồng thời với khóa. Có thể đặt `QTKD_PLAYWRIGHT_MODULE` và `QTKD_BROWSER_EXECUTABLE` để chạy luồng qua trình duyệt.
