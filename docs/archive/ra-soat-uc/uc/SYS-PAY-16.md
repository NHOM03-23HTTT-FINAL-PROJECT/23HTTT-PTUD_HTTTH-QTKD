@title SYS-PAY-16 – Phân công phê duyệt bảng thanh toán
@note Nguồn: Quy trình phê duyệt bảng thanh toán (US-PAY-04, US-PAY-05); phân công tương tự SYS-CTR-10
@note Đặc tả use case SYS-PAY-16 – Phân công phê duyệt bảng thanh toán:
@row Tên Use Case (SYS-PAY-16)
Phân công phê duyệt bảng thanh toán
@row Tác nhân
Kế toán trưởng.
@row Mục tiêu
Giao người duyệt bước Duyệt kế toán của bảng thanh toán.
@row Kích hoạt
Có bảng thanh toán vừa trình chờ phân công.
@row Tiền điều kiện
Người dùng đã đăng nhập (UC-CHUNG-01) và là Kế toán trưởng quản lý Phòng Kế toán. Bảng ở trạng thái Trình duyệt, bước Duyệt kế toán chưa có người được giao.
@row Hậu điều kiện
Người được giao được lưu, bước chuyển sang Chờ duyệt. Nếu thất bại, bước giữ Chờ phân công.
@row Dòng cơ bản
1. Kế toán trưởng mở danh sách "Bảng thanh toán chờ phân công".
2. Hệ thống hiển thị các bảng có bước Duyệt kế toán đang chờ.
3. Kế toán trưởng chọn một bảng và xem tóm tắt.
4. Hệ thống hiển thị người có thể giao: Nhân viên Kế toán đang hoạt động và Kế toán trưởng, trừ người lập và người trình.
5. Kế toán trưởng chọn người (hoặc tự nhận) và xác nhận phân công.
6. Hệ thống kiểm tra, lưu người được giao và thời điểm, chuyển bước sang Chờ duyệt.
7. Hệ thống thông báo cho người được giao.
@row Dòng thay thế
A1 – Bảng do Kế toán trưởng lập: Không có bước Duyệt kế toán nên không cần phân công. Các bước Ban Giám đốc được giao tự động.
@row Dòng ngoại lệ
E1 – Không đúng quyền: Hệ thống từ chối.
E2 – Lượt duyệt đã kết thúc hoặc bước đã có người được giao: Hiển thị tình trạng hiện tại.
E3 – Người được chọn không hợp lệ: Yêu cầu chọn lại.
E4 – Bảng đang có yêu cầu hủy chờ duyệt: Không phân công.
