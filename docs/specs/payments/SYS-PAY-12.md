# SYS-PAY-12 – Hủy bảng thanh toán

## Tác nhân

Nhân viên Kế toán (bảng trong phạm vi của mình) hoặc Kế toán trưởng.

## Mục tiêu

Lập yêu cầu hủy bảng thanh toán chưa phát hành không còn cần dùng, để Giám đốc xem xét. Bảng chỉ bị hủy sau khi Giám đốc duyệt yêu cầu (SYS-PAY-13).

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

3. Hệ thống mở màn hình đề nghị hủy của bảng; người dùng chọn "Đề nghị hủy" và hệ thống hiển thị hộp thoại "Đề nghị hủy bảng thanh toán" gồm mã bảng, khách hàng, kỳ tính phí, trạng thái, cảnh báo "Bảng sẽ tạm dừng duyệt, ký và phát hành cho đến khi Ban Giám đốc quyết định. Nếu được đồng ý, bảng chuyển sang Đã hủy và vẫn được lưu để truy vết." và ô "Lý do hủy" (bắt buộc, tối đa 2000 ký tự).

4. Người dùng nhập lý do và chọn "Gửi đề nghị".

5. Hệ thống kiểm tra lý do, lưu yêu cầu ở tình trạng Chờ duyệt và tạm dừng các thao tác duyệt, ký và phát hành trên bảng.

6. Hệ thống thông báo cho Ban Giám đốc duyệt yêu cầu (SYS-PAY-13) và hiển thị "Đã gửi đề nghị hủy".

## Dòng thay thế

A4 — Không gửi đề nghị hủy (tại bước 4)

- Người dùng chọn "Đóng" hoặc đóng hộp thoại; hệ thống không ghi nhận yêu cầu. Use Case kết thúc.

## Dòng ngoại lệ

E2.1 – Người dùng không có quyền (tại bước 2)

- Hệ thống từ chối thao tác; bảng giữ nguyên trạng thái.

E2.2 – Bảng đã Phát hành (tại bước 2)

- Hệ thống không cho hủy và hướng dẫn lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) (PAY-05).

E2.3 – Bảng Bị từ chối hoặc Đã hủy (tại bước 2)

- Hệ thống hiển thị trạng thái hiện tại và không ghi nhận yêu cầu hủy.

E2.4 – Đã có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt (tại bước 2)

- Hệ thống hiển thị yêu cầu đang chờ và không tạo thêm yêu cầu.

E5.1 – Thiếu lý do hủy (tại bước 5)

- Hệ thống yêu cầu nhập lý do và không lưu yêu cầu.

E5.2 – Không thể lưu yêu cầu hủy (tại bước 5)

- Hệ thống thông báo lỗi, không ghi nhận yêu cầu dở dang hoặc yêu cầu trùng; bảng giữ nguyên trạng thái.

E6 – Gửi thông báo cho Giám đốc thất bại (tại bước 6)

- Thông báo trong hệ thống được ghi cùng giao dịch với yêu cầu; nếu không lưu được thì yêu cầu cũng không được ghi nhận và người dùng thực hiện lại.
