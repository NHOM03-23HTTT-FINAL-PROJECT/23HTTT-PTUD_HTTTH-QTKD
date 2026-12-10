# Đặc tả use case SYS-PAY-02-01 – Gửi xác nhận sản lượng

Nguồn: US-PAY-02 – Đối soát sản lượng; thay cho US-PAY-15. Tách từ SYS-PAY-02-01 cùng SYS-PAY-02-02 – Xác nhận sản lượng

## Tên Use Case (SYS-PAY-02-01)

Gửi xác nhận sản lượng

## Tác nhân

Nhân viên Kế toán.

## Mục tiêu

Gửi bảng thanh toán đã tính tiền để Phòng Khai thác đối chiếu sản lượng tính phí với dữ liệu vận hành thực tế, để khách hàng chỉ bị tính phí theo đúng sản lượng đã thực hiện.

## Kích hoạt

Nhân viên Kế toán chọn "Gửi xác nhận sản lượng" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01), có quyền gửi xác nhận sản lượng và là người lập bảng thanh toán.
- Bảng thanh toán ở trạng thái Đã tính tiền.
- Kỳ sản lượng đang khóa và không có thay đổi dữ liệu nguồn chưa xử lý.

## Hậu điều kiện

- Thành công: hệ thống lưu yêu cầu với kết quả "Chờ xác nhận", người gửi, thời điểm và phiên bản sản lượng; Nhân viên Khai thác có quyền xử lý nhận được thông báo và xử lý theo SYS-PAY-02-02.
- Bảng giữ trạng thái Đã tính tiền. Use Case không làm thay đổi sản lượng trên bảng và dữ liệu sản lượng đã khóa.
- Không gửi được: hệ thống không tạo yêu cầu.

## Dòng cơ bản

1. Nhân viên Kế toán mở bảng thanh toán và chọn "Gửi xác nhận sản lượng". Chức năng chỉ hiển thị khi bảng đủ điều kiện gửi.
2. Hệ thống kiểm tra quyền của Nhân viên Kế toán, trạng thái bảng, trạng thái khóa kỳ và cảnh báo thay đổi dữ liệu nguồn.
3. Hệ thống lưu yêu cầu, ghi kết quả đối soát sản lượng là "Chờ xác nhận" và thông báo cho Nhân viên Khai thác được phân công khu vực có dòng trong bảng (nếu không có, thông báo cho Trưởng phòng Khai thác).
4. Hệ thống hiển thị "Đã gửi yêu cầu xác nhận sản lượng" và trạng thái yêu cầu trên màn hình chi tiết bảng thanh toán.

## Dòng thay thế

### A1 — Gửi lại sau khi chỉnh sửa hoặc có sai lệch (tại bước 1)

- Sau khi bảng được chỉnh sửa và tính tiền lại (SYS-PAY-14), hoặc kết quả trước là "Có sai lệch", hoặc yêu cầu cũ không còn hiệu lực do kỳ được khóa lại với phiên bản mới: kết quả đối soát cũ không còn giá trị.
- Nhân viên Kế toán gửi lại yêu cầu; Nhân viên Khai thác thực hiện lại SYS-PAY-02-02 trên số liệu mới. Không cần một chức năng xác nhận riêng khi chỉnh sửa.

### A4 — Theo dõi kết quả xác nhận (tại sau bước 4)

- Màn hình chi tiết bảng hiển thị kết quả "Chờ xác nhận", "Đã xác nhận" (người xác nhận, thời điểm, phiên bản sản lượng), "Có sai lệch" (người báo, thời điểm, ghi chú, các dòng liên quan được highlight) hoặc "Không còn hiệu lực".
- Khi kết quả là "Có sai lệch", hệ thống hiển thị chức năng chuyển sang SYS-PAY-14.

## Dòng ngoại lệ

### E2.1 – Nhân viên Kế toán không có quyền (tại bước 2)

- Người dùng không có quyền hoặc không phải người lập bảng: hệ thống không hiển thị chức năng, từ chối gửi và giữ nguyên dữ liệu.

### E2.2 – Bảng hoặc kỳ sản lượng không đủ điều kiện (tại bước 2)

- Bảng không ở Đã tính tiền, kỳ đang mở khóa hoặc còn thay đổi dữ liệu nguồn chưa xử lý: hệ thống không gửi yêu cầu và nêu rõ nguyên nhân.

### E2.3 – Đã có yêu cầu đang chờ hoặc kết quả còn hiệu lực (tại bước 2)

- Hệ thống hiển thị yêu cầu hoặc kết quả hiện có và không tạo thêm yêu cầu.

### E3.1 – Không thể lưu yêu cầu (tại bước 3)

- Hệ thống thông báo lỗi, không gửi yêu cầu và cho phép thử lại.

### E3.2 – Gửi thông báo cho Nhân viên Khai thác thất bại (tại bước 3)

- Yêu cầu vẫn được lưu và hiển thị trong danh sách chờ xác nhận sản lượng; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
