# SYS-ARE-15 – Đối soát và bàn giao sản lượng khu vực

## Tác nhân

Trưởng phòng Khai thác (đối soát và bàn giao). Nhân viên Khai thác phụ trách hợp đồng tiếp nhận ở phân hệ Sản lượng; Nhân viên Kế toán xem kết quả bàn giao để lập bảng thanh toán.

## Mục tiêu

Đối chiếu sản lượng tại khu vực với nhật ký khai thác và chứng từ gốc, rồi bàn giao số liệu đã xác nhận kèm chứng từ sang phân hệ Sản lượng làm nguồn tính tiền cho bảng thanh toán. (US-ARE-11 – Tiếp nhận và đối soát số liệu sản lượng khu vực phục vụ thanh toán)

## Kích hoạt

Người dùng mở tab "Sản lượng" trên trang chi tiết khu vực, chuyển sang chế độ "Bàn giao" và chọn "Bàn giao sản lượng".

## Tiền điều kiện

Người dùng đã đăng nhập, là Trưởng phòng Khai thác và quản lý phòng được phân công tại khu vực. Khu vực có hợp đồng Đã ký hoặc Có hiệu lực với hạng mục dịch vụ tại khu vực. Đã có biên bản xác nhận sản lượng hoặc chứng từ gốc đã ký (phiếu cân, phiếu giao nhận, biên bản kiểm đếm).

## Hậu điều kiện

Thành công: lưu phiên bản bàn giao gồm hợp đồng, dịch vụ, số lượng, đơn vị tính, ngày thực hiện, kỳ ghi nhận, số chứng từ, tập tin chứng từ, người xác nhận và thời điểm; mã và tên khu vực được lưu snapshot tại thời điểm bàn giao (ARE-08). Phiên bản bàn giao ở trạng thái Chờ tiếp nhận cho đến khi Nhân viên Khai thác tiếp nhận vào sản lượng của hợp đồng. Kết quả đối soát và thời điểm bàn giao được ghi nhật ký; danh mục khu vực không thay đổi. Thất bại: không lưu phiên bản bàn giao và tập tin.

## Dòng cơ bản

Người dùng mở trang chi tiết khu vực và chọn tab "Sản lượng", chế độ "Bàn giao". Hệ thống kiểm tra quyền và hiển thị danh sách phiên bản bàn giao mới nhất của khu vực, gồm số chứng từ, hợp đồng, khách hàng, dịch vụ, số lượng và đơn vị tính, kỳ, phiên bản, người và thời điểm xác nhận, tình trạng tiếp nhận (Chờ tiếp nhận, Đã tiếp nhận, Có phiên bản mới chờ tiếp nhận). Người dùng chọn "Bàn giao sản lượng". Hệ thống hiển thị biểu mẫu gồm: hợp đồng (chỉ hợp đồng Đã ký hoặc Có hiệu lực có hạng mục tại khu vực), dịch vụ (thuộc hợp đồng và danh mục dịch vụ của khu vực, ARE-12), số lượng, đơn vị tính, ngày thực hiện, số chứng từ, mã và tên khu vực khi phát sinh, tập tin chứng từ đã ký (PDF, Office hoặc ảnh, tối đa 20 MB) và ô xác nhận "Đã đối chiếu với nhật ký khai thác và chứng từ gốc". Người dùng đối chiếu số liệu với nhật ký khai thác và chứng từ gốc, nhập thông tin, đính kèm chứng từ, đánh dấu ô xác nhận và chọn "Xác nhận bàn giao". Hệ thống hiển thị số lượng dự kiến theo hợp đồng, đã bàn giao, còn lại và cảnh báo nếu vượt dự kiến (vẫn cho bàn giao). Hệ thống kiểm tra: quyền; trường bắt buộc; tập tin hợp lệ; hợp đồng còn hợp lệ tại khu vực; dịch vụ được phép tại khu vực và có trong hợp đồng; ngày thực hiện nằm trong thời hạn hợp đồng; kỳ ghi nhận (tháng của ngày thực hiện) của hợp đồng chưa khóa; số chứng từ chưa được dùng cho hợp đồng trong kỳ đó. Hệ thống lưu phiên bản bàn giao số 1, lưu mã và tên khu vực khi phát sinh, lưu tập tin chứng từ và ghi nhật ký "Bàn giao sản lượng khu vực" (ARE-11). Hệ thống thông báo "Đã bàn giao sản lượng" và cập nhật danh sách với tình trạng Chờ tiếp nhận. Nhân viên Khai thác phụ trách hợp đồng tiếp nhận phiên bản bàn giao ở phân hệ Sản lượng; hệ thống tạo dòng sản lượng tham chiếu phiên bản bàn giao, giữ nguyên snapshot khu vực và chứng từ (SYS-OUT-01 mở rộng). Tình trạng chuyển Đã tiếp nhận. Nhân viên Kế toán xem số liệu đã tiếp nhận cùng chứng từ khi lập và đối soát bảng thanh toán (SYS-PAY-01, SYS-PAY-02 của phân hệ Bảng thanh toán). Use Case kết thúc.

## Dòng thay thế

**A1 — Bàn giao phiên bản xác nhận lại (bước 3)** Người dùng chọn "Xác nhận lại" ở một dòng của danh sách khi phát hiện sai lệch trước khóa kỳ. Hệ thống mở biểu mẫu với dữ liệu phiên bản hiện tại; hợp đồng, kỳ ghi nhận và số chứng từ không đổi được. Người dùng sửa số liệu, đính kèm chứng từ mới và nhập lý do (bắt buộc). Hệ thống kiểm tra phiên bản đang xem vẫn là phiên bản mới nhất, lưu phiên bản kế tiếp và giữ các phiên bản cũ. Nếu phiên bản trước đã được tiếp nhận, tình trạng chuyển Có phiên bản mới chờ tiếp nhận; kỳ sản lượng không được trình hoặc khóa cho đến khi Nhân viên Khai thác áp dụng phiên bản mới theo quy trình điều chỉnh sản lượng trước khóa kỳ (SYS-OUT-02). **A2 — Người dùng hủy (bước 4, 5)** Hệ thống không lưu dữ liệu và tập tin. Use Case kết thúc. **A3 — Xem hoặc tải chứng từ (bước 2)** Người dùng chọn phiên bản để tải tập tin chứng từ đã bàn giao; chứng từ của mọi phiên bản đều được giữ. **A4 — Người dùng chỉ có quyền xem (bước 2)** Nhân viên Kế toán, Ban Giám đốc và người không quản lý phòng tại khu vực xem danh sách và chứng từ, không có nút bàn giao hoặc xác nhận lại.

## Dòng ngoại lệ

**E1 — Không có quyền bàn giao (bước 2, 6)** Hệ thống từ chối và thông báo không đủ quyền. Use Case kết thúc. **E2 — Thông tin không hợp lệ (bước 6)** Hệ thống chỉ rõ trường lỗi: thiếu thông tin, chưa xác nhận đối chiếu, dịch vụ không được phép tại khu vực, ngày thực hiện ngoài thời hạn hợp đồng, số lượng hoặc đơn vị tính không hợp lệ, tập tin không hợp lệ. Người dùng sửa và quay lại bước 5. **E3 — Kỳ sản lượng đã khóa (bước 6)** Hệ thống từ chối bàn giao và thông báo kỳ đã khóa. Việc điều chỉnh phải theo quy trình đề nghị mở khóa đặc biệt (SYS-OUT-09); không được sửa trực tiếp trên danh mục khu vực. **E4 — Trùng số chứng từ (bước 6)** Hệ thống thông báo số chứng từ đã được bàn giao cho hợp đồng trong kỳ và gợi ý dùng "Xác nhận lại" ở dòng hiện có. **E5 — Dữ liệu đã thay đổi (A1)** Nếu đã có phiên bản mới hơn, hệ thống từ chối lưu và yêu cầu tải lại danh sách. **E6 — Không thể lưu (bước 7)** Hệ thống thông báo lỗi, không lưu phiên bản bàn giao và tập tin; người dùng có thể thử lại từ bước 5.
