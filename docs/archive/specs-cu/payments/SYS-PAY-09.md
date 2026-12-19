# Đặc tả use case SYS-PAY-09 – Phát hành bảng thanh toán

Nguồn: US-PAY-09 – Phát hành bảng thanh toán

## Tên Use Case (SYS-PAY-09)

Phát hành bảng thanh toán

## Tác nhân

Nhân viên Kế toán, Kế toán trưởng (người lập bảng thanh toán theo `BR-PAY-ROLE-04`).

## Mục tiêu

Phát hành bảng thanh toán đã ký đủ thành chứng từ chính thức, gửi cho khách hàng và khóa bảng, không cho sửa hoặc hủy trực tiếp (PAY-05).

## Kích hoạt

Người dùng chọn "Phát hành" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01), thuộc Phòng Kế toán (`NV_KTOAN` hoặc `TP_KTOAN`), có quyền phát hành bảng thanh toán và là người lập bảng thanh toán đó (`BR-PAY-ROLE-04`).
- Bảng thanh toán ở trạng thái Ký hoàn tất (Signed).

## Hậu điều kiện

- Thành công: bảng chuyển sang Phát hành (Issued) và bị khóa; hệ thống lưu người phát hành, thời điểm phát hành và gửi bản phát hành cho khách hàng.
- Nếu là bảng điều chỉnh, bảng gốc được ghi chú là đã được điều chỉnh.
- Sai lệch phát hiện sau khi phát hành được xử lý bằng cách thực hiện use case Lập yêu cầu chỉnh sửa (SYS-PAY-19).
- Thất bại: bảng giữ trạng thái Ký hoàn tất.

## Dòng cơ bản

1. Người dùng mở bảng Ký hoàn tất và chọn "Phát hành".
2. Hệ thống kiểm tra quyền, trạng thái Ký hoàn tất và không có yêu cầu chỉnh sửa, yêu cầu hủy đang chờ duyệt.
3. Hệ thống hiển thị bản đã ký và kết quả kiểm tra phiên ký: đủ chữ ký của Giám đốc và đại diện khách hàng, nội dung khớp bản đã duyệt.
4. Người dùng kiểm tra và chọn "Xác nhận phát hành".
5. Hệ thống kiểm tra lại trạng thái bảng, kết quả phiên ký và bản đã ký.
6. Hệ thống chuyển bảng sang Phát hành, khóa bảng và lưu người phát hành, thời điểm phát hành.
7. Hệ thống gửi bản phát hành cho khách hàng và hiển thị "Phát hành bảng thanh toán thành công".

## Dòng thay thế

### A4 — Phát hiện sai sót trước khi phát hành (tại bước 4)

- Người dùng không phát hành mà thực hiện use case Lập yêu cầu chỉnh sửa (SYS-PAY-19); nếu bảng không còn cần, người dùng lập yêu cầu hủy (SYS-PAY-12). Use Case kết thúc.

### A6 — Bảng được phát hành là bảng điều chỉnh (tại bước 6)

- Hệ thống ghi chú bảng gốc đã phát hành là đã được điều chỉnh và lưu liên kết giữa hai bảng.

## Dòng ngoại lệ

### E2.1 – Người dùng không có quyền phát hành hoặc không phải người lập bảng (tại bước 2)

- Hệ thống từ chối thao tác (kể cả khi Kế toán trưởng mở bảng do người khác lập); bảng giữ nguyên trạng thái.

### E2.2 – Bảng không ở trạng thái Ký hoàn tất (tại bước 2)

- Hệ thống hiển thị trạng thái mới nhất; nếu bảng đã Phát hành, hệ thống không phát hành lại.

### E2.3 – Có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt (tại bước 2)

- Hệ thống không cho phát hành cho đến khi yêu cầu được Giám đốc xử lý.

### E3 – Không tải được bản đã ký (tại bước 3)

- Hệ thống thông báo lỗi và không cho phát hành; người dùng có thể thử lại.

### E5 – Bản đã ký thiếu chữ ký hoặc không khớp bản đã duyệt (tại bước 5)

- Hệ thống không phát hành, nêu rõ nội dung không đạt và hướng dẫn thực hiện use case Lập yêu cầu chỉnh sửa (SYS-PAY-19).

### E6 – Không thể cập nhật trạng thái (tại bước 6)

- Hệ thống thông báo lỗi và giữ bảng ở Ký hoàn tất.

### E7 – Gửi bản phát hành cho khách hàng thất bại (tại bước 7)

- Bảng vẫn ở trạng thái Phát hành; hệ thống ghi nhận bản phát hành cần gửi lại và báo cho người dùng (APR-07).
