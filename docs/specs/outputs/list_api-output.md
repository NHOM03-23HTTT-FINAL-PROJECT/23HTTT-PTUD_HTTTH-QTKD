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
| `GET /area-sources` | `outputs.create` | Phiên bản ARE-05 mới nhất đã bàn giao, thuộc khu vực được phân công, kỳ chưa khóa và chưa tiếp nhận phiên bản đó. |
| `GET /area-sources/{id}/files/{revision}` | `outputs.create` | Tải chứng từ xác nhận của phiên bản nguồn trong phạm vi phụ trách. |
| `POST /area-sources/{id}/receive` | `outputs.create` | Nhận `revision` và tạo một dòng OUT từ phiên bản nguồn. |
| `POST /area-sources/{id}/revise` | `outputs.adjust` | Nhận `revision` và `outputVersion` để cập nhật dòng OUT hiện có bằng bản nguồn xác nhận lại. |

Theo [ADR 0004](../../decisions/0004-output-recording-and-filtering.md), API chặn ghi nhận và điều chỉnh khi hợp đồng chưa ký đủ, thiếu căn cứ xác minh mốc ký hoặc dịch vụ phát sinh trước lúc hai bên ký đủ. Hợp đồng ngoài hiệu lực, dịch vụ ngoài phạm vi và khu vực chưa đủ điều kiện cũng bị từ chối ghi. `/check` trả mã trong `error` theo từng dòng, còn yêu cầu ghi bị từ chối trả HTTP 422. Trùng nguồn vẫn trả HTTP 409.

Migration `20261127100200_OutputRejectExceptions` bỏ trạng thái `Exception` và cột `exception_code`. Dòng cũ chưa xác nhận tiếp tục chặn khóa kỳ cho tới khi được điều chỉnh hợp lệ. Lý do cũ được giữ trong lịch sử phiên bản và audit.

Yêu cầu ghi dùng Bearer token và cơ chế CSRF dùng chung. Ghi nhận, kiểm tra và điều chỉnh gửi multipart với trường JSON `payload` và các trường tệp `file-0`, `file-1` theo thứ tự dòng. Mỗi dòng nhập tay cần mã nguồn ổn định để chống ghi nhận trùng. Các thao tác kỳ gửi JSON có `revision`, kèm `reason` khi trả về.

Kỳ sản lượng là một hợp đồng trong tháng `YYYY-MM`. Thời điểm phát sinh được đối chiếu theo giờ Việt Nam. Chỉ dòng có đủ chứng từ và đã xác nhận đủ điều kiện khóa. Thiếu bảng giá Effective sinh cảnh báo. Kế toán tra cứu số liệu đã khóa.

Mã và tên khu vực được lưu cùng bản ghi khi ghi nhận hoặc điều chỉnh. Các lần đổi tên hoặc mã trước lần ghi nhận đầu tiên hiện chưa thể truy hồi vì lịch sử Khu vực thiếu giá trị trước/sau.

Tại tab **Hợp đồng & Sản lượng** của khu vực, Trưởng phòng Khai thác bàn giao dòng đã đối soát bằng chứng từ có chữ ký. Xác nhận ghi nhận người thực hiện, thời điểm và mã/tên khu vực tại thời điểm phát sinh theo chứng từ. Bản xác nhận lại dùng cùng dòng nguồn, khu vực, hợp đồng và kỳ, đồng thời yêu cầu lý do và chứng từ phiên bản mới.

Màn **Tiếp nhận dữ liệu khu vực** dùng lại chứng từ và xác nhận của ARE-05. OUT xác định kỳ từ thời điểm phát sinh theo giờ Việt Nam, kiểm tra mốc ký, hiệu lực, phạm vi và khóa kỳ, rồi lưu liên kết ID và phiên bản nguồn trên dòng. Mỗi nguồn chỉ tạo một dòng OUT. Khi ARE-05 bàn giao phiên bản mới cho dòng đã tiếp nhận, số liệu cũ vẫn truy vết được và kỳ chờ tiếp nhận phiên bản mới trước khi trình khóa.

Kiểm tra bằng `npm run test:outputs --prefix DB` sau khi build API. Test mặc định dùng PostgreSQL WASM tách biệt. Với PostgreSQL cục bộ dành riêng cho test, đặt `QTKD_OUTPUTS_POSTGRES_PORT` để kiểm tra ghi đồng thời với khóa. Có thể đặt `QTKD_PLAYWRIGHT_MODULE` và `QTKD_BROWSER_EXECUTABLE` để chạy luồng qua trình duyệt.
