# Đặc tả use case SYS-PAY-12 – Hủy bảng thanh toán

Nguồn: US-PAY-12 – Hủy bảng thanh toán

## Tên Use Case (SYS-PAY-12)

Hủy bảng thanh toán

## Tác nhân

Nhân viên Kế toán, Kế toán trưởng.

## Mục tiêu

Lập yêu cầu hủy bảng thanh toán chưa phát hành không còn cần dùng, để Giám đốc xem xét. Bảng chỉ bị hủy sau khi Giám đốc duyệt yêu cầu (SYS-PAY-13). Nhân viên Kế toán chỉ yêu cầu hủy bảng do mình lập hoặc được giao duyệt ở lượt duyệt mới nhất; Kế toán trưởng yêu cầu hủy được mọi bảng của phòng. Kế toán trưởng không duyệt yêu cầu hủy.

## Kích hoạt

Người dùng chọn "Yêu cầu hủy" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền lập yêu cầu hủy bảng thanh toán.
- Bảng thanh toán ở trạng thái Nháp, Đã tính tiền, Đã đối soát, Trình duyệt, Yêu cầu sửa, Đã duyệt, Đang ký hoặc Ký hoàn tất.

## Hậu điều kiện

- Thành công: yêu cầu hủy được lưu ở tình trạng Chờ duyệt kèm lý do, người yêu cầu và thời điểm; các thao tác duyệt, ký và phát hành trên bảng tạm dừng; Giám đốc được thông báo. Trạng thái bảng chưa thay đổi.
- Thất bại: không ghi nhận yêu cầu; bảng giữ nguyên trạng thái.

## Dòng cơ bản

1. Người dùng mở bảng thanh toán và chọn "Yêu cầu hủy".
2. Hệ thống kiểm tra quyền, trạng thái bảng được phép hủy và bảng chưa có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt.
3. Hệ thống hiển thị biểu mẫu gồm mã bảng, khách hàng, kỳ tính phí, trạng thái, cảnh báo "Bảng bị hủy sẽ không thể tiếp tục xử lý" và ô nhập lý do hủy.
4. Người dùng nhập lý do và chọn "Gửi yêu cầu hủy".
5. Hệ thống kiểm tra lý do, lưu yêu cầu ở tình trạng Chờ duyệt và tạm dừng các thao tác duyệt, ký và phát hành trên bảng.
6. Hệ thống thông báo cho Giám đốc duyệt yêu cầu (SYS-PAY-13) và hiển thị "Gửi yêu cầu hủy thành công".

## Dòng thay thế

### A4 — Không gửi yêu cầu hủy (tại bước 4)

- Người dùng chọn "Không" hoặc đóng biểu mẫu; hệ thống không ghi nhận yêu cầu. Use Case kết thúc.

## Dòng ngoại lệ

### E2.1 – Người dùng không có quyền (tại bước 2)

- Hệ thống từ chối thao tác; bảng giữ nguyên trạng thái. Với Nhân viên Kế toán, bảng ngoài phạm vi được xử lý như không tồn tại.

### E2.2 – Bảng đã Phát hành (tại bước 2)

- Hệ thống không cho hủy và hướng dẫn thực hiện use case Lập yêu cầu chỉnh sửa (SYS-PAY-19) (PAY-05).

### E2.3 – Bảng Bị từ chối hoặc Đã hủy (tại bước 2)

- Hệ thống hiển thị trạng thái hiện tại và không ghi nhận yêu cầu hủy.

### E2.4 – Đã có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt (tại bước 2)

- Hệ thống hiển thị yêu cầu đang chờ và không tạo thêm yêu cầu.

### E5.1 – Thiếu lý do hủy (tại bước 5)

- Hệ thống yêu cầu nhập lý do và không lưu yêu cầu.

### E5.2 – Không thể lưu yêu cầu hủy (tại bước 5)

- Hệ thống thông báo lỗi, không ghi nhận yêu cầu dở dang hoặc yêu cầu trùng; bảng giữ nguyên trạng thái.

### E6 – Gửi thông báo cho Giám đốc thất bại (tại bước 6)

- Yêu cầu vẫn được lưu và hiển thị trong danh sách chờ duyệt của Giám đốc; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
