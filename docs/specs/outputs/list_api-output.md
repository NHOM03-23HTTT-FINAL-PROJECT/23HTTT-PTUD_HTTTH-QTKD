# API sản lượng

Tài liệu ghi các API Sprint 2 của US-OUT-01 đến US-OUT-07 và US-OUT-13, cùng cập nhật tra cứu bằng mã nghiệp vụ của Sprint 3. Thiết kế giao diện lấy từ [trang Sản lượng trong Figma](https://www.figma.com/design/BF3HZlqrRjne0QChadhzJV/PTUD-ERP---App-shell---Dashboard-theo-vai-tr%C3%B2?node-id=437-25190).

| Phương thức và đường dẫn dưới `/api/v1/outputs` | Quyền | Nội dung |
| --- | --- | --- |
| `GET /` | `outputs.view` | Danh sách 20 dòng/trang. Bộ lọc gồm `customerId`, `contractId`, `serviceId`, `areaId`, `from`, `to`, `status`, `code` và `page`. |
| `GET /options` | `outputs.view` | API danh mục cũ được giữ để tương thích; UI OUT mới dùng các endpoint lựa chọn riêng bên dưới. |
| `GET /filter-options` | `outputs.view` | Khách hàng, hợp đồng, dịch vụ, khu vực và các trạng thái khóa có dữ liệu trong phạm vi xem. Tra cứu theo `code` chỉ lọc danh sách kết quả. |
| `GET /entry-options` | `outputs.create` | Hợp đồng có căn cứ ký đủ; nhận `contractId`, `performedAt` để trả các cặp dịch vụ/khu vực hợp lệ tại thời điểm phát sinh. |
| `GET /{id}/entry-options` | `outputs.adjust` | Lựa chọn điều chỉnh theo hợp đồng/kỳ của dòng được phép xem; kiểm tra lại thời điểm, phạm vi và khóa kỳ. |
| `GET /{id}`, `GET /{id}/files/{file}` | `outputs.view` | Chi tiết, điều chỉnh và tải chứng từ. API kiểm tra lại phạm vi của bản ghi. |
| `POST /check`, `POST /` | `outputs.create` | Kiểm tra từng dòng và chỉ ghi nhận khi cả lô hợp lệ. |
| `POST /{id}/adjust` | `outputs.adjust` | Lưu phiên bản mới với `version` hiện hành, `reason` và chứng từ điều chỉnh. |
| `GET /periods`, `GET /periods/{id}` | `outputs.view` | Danh sách kỳ và chi tiết tổng hợp. Kỳ tổng hợp chỉ hiện khi toàn bộ dòng thuộc phạm vi xem. Khi gọi `GET /periods?paged=true` (ví dụ `GET /periods?paged=true&contractIds=id1&contractIds=id2&page=1`), API lọc, sắp xếp và phân trang cố định **20 kỳ/trang** tại DB cho cả Nhân viên (`includePreparation=true`) và Trưởng phòng (`includePreparation=false`), hỗ trợ lặp tham số `contractIds`, `customerIds`, `reasons`, cùng `search` (mã HĐ hoặc tên KH), `from`/`to` (`yyyy-MM`), `status`, `condition`; trả `total`, `totalContracts`, `page`, `pageSize`, danh sách lọc `contracts`/`customers` và `contractTotalPeriods` cho hợp đồng trải nhiều trang. Tham số số ít `contractId` chỉ dùng cho chế độ không phân trang (`GET /periods?includePreparation=true&contractId=<id>`) để dialog Yêu cầu khóa kỳ tra cứu danh sách kỳ của một hợp đồng (bị bỏ qua khi `paged=true`). |
| `POST /periods/{id}/submit` | `outputs.submit` | Chuyển revision hiện tại cho Trưởng phòng Khai thác. |
| `POST /periods/{id}/return`, `POST /periods/{id}/lock` | `outputs.lock` | Trả về kèm lý do hoặc khóa revision đã trình. API xác minh người dùng đang quản lý đúng phòng ban. |
| `GET /area-sources` | `outputs.create` | Phiên bản ARE-05 mới nhất đã bàn giao, thuộc khu vực được phân công, kỳ chưa khóa và chưa tiếp nhận phiên bản đó. |
| `GET /area-sources/{id}/files/{revision}` | `outputs.create` | Tải chứng từ xác nhận của phiên bản nguồn trong phạm vi phụ trách. |
| `POST /area-sources/{id}/receive` | `outputs.create` | Nhận `revision` và tạo một dòng OUT từ phiên bản nguồn. |
| `POST /area-sources/{id}/revise` | `outputs.adjust` | Nhận `revision` và `outputVersion` để cập nhật dòng OUT hiện có bằng bản nguồn xác nhận lại. |
| `GET /unlock-requests` | Trưởng phòng Khai thác hoặc Ban Giám đốc có quyền tương ứng | Danh sách đề nghị theo thẩm quyền. Có thể lọc bằng UUID kỳ `period`, mã đề nghị `code` và `status=Pending`. |

Theo [ADR 0004](../../decisions/0004-output-recording-and-filtering.md), API chặn ghi nhận và điều chỉnh khi hợp đồng chưa ký đủ, thiếu căn cứ xác minh mốc ký hoặc dịch vụ phát sinh trước lúc hai bên ký đủ. Hợp đồng ngoài hiệu lực, dịch vụ ngoài phạm vi và khu vực chưa đủ điều kiện cũng bị từ chối ghi. `/check` trả mã trong `error` theo từng dòng, còn yêu cầu ghi bị từ chối trả HTTP 422. Trùng nguồn vẫn trả HTTP 409.

Migration `20261127100200_OutputRejectExceptions` bỏ trạng thái `Exception` và cột `exception_code`. Dòng cũ chưa xác nhận tiếp tục chặn khóa kỳ cho tới khi được điều chỉnh hợp lệ. Lý do cũ được giữ trong lịch sử phiên bản và audit.

Yêu cầu ghi dùng Bearer token và cơ chế CSRF dùng chung. Ghi nhận, kiểm tra và điều chỉnh gửi multipart với trường JSON `payload` và các trường tệp `file-0`, `file-1` theo thứ tự dòng. Mỗi dòng nhập tay cần mã nguồn ổn định để chống ghi nhận trùng. Các thao tác kỳ gửi JSON có `revision`, kèm `reason` khi trả về.

Kỳ sản lượng là một hợp đồng trong tháng `YYYY-MM`. Thời điểm phát sinh được đối chiếu theo giờ Việt Nam. Chỉ dòng có đủ chứng từ và đã xác nhận đủ điều kiện khóa. Thiếu bảng giá Effective sinh cảnh báo. Kế toán tra cứu số liệu đã khóa.

Mã và tên khu vực được lưu cùng bản ghi khi ghi nhận hoặc điều chỉnh. Các lần đổi tên hoặc mã trước lần ghi nhận đầu tiên hiện chưa thể truy hồi vì lịch sử Khu vực thiếu giá trị trước/sau.

Tại tab **Hợp đồng & Sản lượng** của khu vực, Trưởng phòng Khai thác bàn giao dòng đã đối soát bằng chứng từ có chữ ký. Xác nhận ghi nhận người thực hiện, thời điểm và mã/tên khu vực tại thời điểm phát sinh theo chứng từ. Bản xác nhận lại dùng cùng dòng nguồn, khu vực, hợp đồng và kỳ, đồng thời yêu cầu lý do và chứng từ phiên bản mới.

Màn **Tiếp nhận dữ liệu khu vực** dùng lại chứng từ và xác nhận của ARE-05. OUT xác định kỳ từ thời điểm phát sinh theo giờ Việt Nam, kiểm tra mốc ký, hiệu lực, phạm vi và khóa kỳ, rồi lưu liên kết ID và phiên bản nguồn trên dòng. Mỗi nguồn chỉ tạo một dòng OUT. Khi ARE-05 bàn giao phiên bản mới cho dòng đã tiếp nhận, số liệu cũ vẫn truy vết được và kỳ chờ tiếp nhận phiên bản mới trước khi trình khóa.

Kiểm tra bằng `npm run test:outputs --prefix DB` sau khi build API. Test mặc định dùng PostgreSQL WASM tách biệt. Với PostgreSQL cục bộ dành riêng cho test, đặt `QTKD_OUTPUTS_POSTGRES_PORT` để kiểm tra ghi đồng thời với khóa. Có thể đặt `QTKD_PLAYWRIGHT_MODULE` và `QTKD_BROWSER_EXECUTABLE` để chạy luồng qua trình duyệt.

## Tra cứu bằng mã nghiệp vụ OUT Sprint 3

Trường `code` trong phản hồi dùng để hiển thị và tra cứu. Trường `id` giữ UUID dùng cho chi tiết, thao tác, liên kết dữ liệu và URL. Ở phản hồi chi tiết đề nghị, đọc mã tại `request.code` và UUID tại `request.id`.

| Tra cứu | Ví dụ mã ngắn | Ví dụ mã cũ |
| --- | --- | --- |
| Sản lượng | `GET /api/v1/outputs?code=SL-2027-000036` | `GET /api/v1/outputs?code=SL-2027-d21f0c08b11a4d40a996f81fba1f9062` |
| Đề nghị mở khóa | `GET /api/v1/outputs/unlock-requests?code=MK-2026-000006` | `GET /api/v1/outputs/unlock-requests?code=MK-2026-D21F0C08B11A4D40A996F81FBA1F9062` |

Hai ô tìm kiếm khớp theo **toàn bộ mã** và giữ phạm vi dữ liệu theo quyền. Người dùng có thể dán mã cũ để tìm, còn kết quả trả mã ngắn. Mã sản lượng giữ nguyên sau điều chỉnh hoặc khóa lại kỳ. Nháp đề nghị được cấp mã khi trình thành công. [Changelog database](../../../DB/CHANGELOG.md#08122026--mã-nghiệp-vụ-ngắn-cho-out-sprint-3)

## Hợp đồng API mở khóa và tra cứu phiên bản

Trong môi trường Development, chọn **QTKD Outputs API** trên Swagger UI hoặc mở `/openapi/outputs.json`. Các lệnh ghi cần Bearer token, header `X-QTKD-CSRF: 1` và Origin được phép.

- Lập đề nghị qua `GET /periods/{id}/unlock-preview`, `POST /periods/{id}/unlock-impact` và `POST /periods/{id}/unlock-requests`. Khi trình, gửi `payload` là JSON có `impactToken` cùng các tệp tùy chọn `file-0`, `file-1` theo thứ tự.
- `POST /unlock-requests/{id}/decision` yêu cầu `approve` là boolean tường minh; thiếu/null trả `422 VALIDATION` và giữ nguyên hồ sơ. Trả `409 OUTPUT_UNLOCK_ALREADY_DECIDED` khi đã có quyết định. Tải `GET /unlock-requests/{id}` để đọc quyết định hiệu lực. `OUTPUT_UNLOCK_STALE` yêu cầu rà soát phiên bản gốc.
- `GET /periods/{id}` trả `snapshotVersionId` khi Nhân viên Kế toán hoặc Kế toán trưởng đang xem bản chốt của kỳ đang điều chỉnh; dùng ID này để mở dòng qua lịch sử, không gọi chi tiết dòng đang sửa.
- Hồ sơ `Stale` được giữ trong Tất cả/tra cứu mã, lọc Cần rà soát; không tính vào Chờ phê duyệt. Khi khóa lại làm mất hiệu lực căn cứ, hệ thống thông báo người trình và người đã duyệt nếu có; giữ nguyên thông tin quyết định cũ, không điền `decidedAt` cho hồ sơ chưa quyết định.
- `GET /unlock-requests` trả `queue` với tên khách hàng, phạm vi, số dòng và mã định danh/trạng thái PAY để dựng bảng trực tiếp. Dashboard BGĐ dùng `status=Pending`. Dữ liệu `queue` chỉ có trong API danh sách đề nghị.
- Mở và khóa lại qua `POST /unlock-requests/{id}/open`, `GET /unlock-requests/{id}/relock-preview` và `POST /unlock-requests/{id}/relock`. Gửi revision từ lần xem tổng hợp. Nếu đã khóa thành công, gửi lặp trả cùng phiên bản chốt và không tạo thông báo trùng. Khi khóa kỳ hoặc khóa lại kỳ, hệ thống gửi thông báo cho cả Nhân viên Kế toán và Kế toán trưởng đang hoạt động có quyền `outputs.view`.
- `GET /periods/{id}/history` trả `isRelock` để phân biệt phiên bản tạo khi khóa lại. `relockRequestCode` chỉ có khi người xem được quyền xem hồ sơ đề nghị tương ứng.
- `GET /periods/{id}/history/detail` và `GET /periods/{id}/history/{version}/payments/{statement}` dùng chung phạm vi truy cập bảng thanh toán (`PaymentWorkflowRepository.Visible`) và yêu cầu quyền `payments.view`. Nhân viên Kế toán xem được bảng mình lập hoặc được giao một bước trong lượt duyệt mới nhất; Kế toán trưởng xem được mọi bảng thanh toán của phòng trong phạm vi kỳ, phiên bản và dòng được chọn. Endpoint tham chiếu trả `payment` và `currentRevision`, trả `403` khi thiếu quyền PAY và `404` khi bảng nằm ngoài phạm vi. Nhân viên Kế toán và Kế toán trưởng chỉ xem ở chế độ chỉ đọc (bị chặn `403` khi yêu cầu số liệu đang xử lý chưa khóa hoặc mọi thao tác ghi nhận/điều chỉnh/xác nhận/khóa/mở khóa sản lượng).

## Bộ lọc và UI đồng bộ Figma ngày 28/11/2026

Tra cứu của Nhân viên và Trưởng phòng Khai thác dùng cùng UI, khác dữ liệu và thao tác theo quyền. Các lựa chọn được tính trước phân trang: khoảng ngày phát sinh UTC+7 → khách hàng/hợp đồng → dịch vụ → khu vực → trạng thái khóa. `Open` gồm mọi kỳ chưa khóa, kể cả kỳ đã chuyển xem xét; trạng thái workflow chi tiết vẫn được giữ tại màn kỳ. Kế toán chỉ nhận lựa chọn từ dòng thuộc kỳ đã khóa.

Đổi dropdown cập nhật điều kiện nháp và danh sách phụ thuộc. Chọn hợp đồng xác định khách hàng; lựa chọn hết phù hợp được bỏ sau phản hồi thành công, kèm thông báo. Lỗi tải không xóa lựa chọn. Bấm **Tra cứu** áp dụng toàn bộ, về trang 1 và cập nhật URL. Chip thể hiện điều kiện đã áp dụng; bỏ chip hoặc xóa bộ lọc áp dụng ngay và về trang 1. Khi quay lại từ chi tiết, URL khôi phục điều kiện và trang. Danh sách trả thêm `contractId`, `lockedRevision`, chứng từ và lịch sử của tối đa 20 dòng để hiển thị tên tệp thật. Ghi chú phiên bản chốt chỉ hiện khi toàn bộ kết quả cùng một kỳ đã khóa có phiên bản lưu.

Lựa chọn nhập liệu trả `pairs` với `serviceId`/`areaId` (có thể null với dịch vụ không yêu cầu khu vực), `signedAt`, `locked`, và mã `error` khi ngữ cảnh chưa hợp lệ. Form chỉ dùng dịch vụ/khu vực từ các cặp này; đổi hợp đồng hoặc thời điểm hủy kết quả kiểm tra cũ và kiểm tra lại lựa chọn. Ngày giờ gửi có offset `+07:00`; không suy ra từ múi giờ máy người dùng. Đơn vị tính có gợi ý từ dịch vụ và tiếp tục cho nhập theo quy tắc hiện có. `/check`, tạo, điều chỉnh và tiếp nhận nguồn vẫn kiểm tra lại ở backend, kể cả khi phạm vi/khóa kỳ thay đổi sau khi tải lựa chọn.

Nút **Xem** mở PDF/ảnh bằng URL Blob được thu hồi khi đóng; định dạng Office có thể tải xuống để mở bằng ứng dụng phù hợp. Nút tải chứng từ cũ vẫn hoạt động. Dữ liệu ARE-05 có phiên bản nguồn tiếp tục được xác nhận lại tại khu vực và tiếp nhận lại; UI điều chỉnh không cho sửa trực tiếp dòng này.

Kiểm thử lựa chọn/API nằm trong `DB/tests/outputs-filters.mjs`, được gọi bởi suite Outputs. Kiểm thử UI nằm trong `DB/tests/outputs-ui.mjs`, bao gồm draft/apply, chip, phản hồi cũ, phân trang, URL/quay lại, responsive và hai role. Có thể đặt `QTKD_OUTPUTS_API_DLL` để dùng bản build tách biệt, `QTKD_OUTPUTS_SCREENSHOT_DIR` để lưu ảnh đối chiếu và `QTKD_OUTPUTS_DEBUG=1` để xuất log API khi lỗi.
