@title SYS-PAY-07 – Ký bảng thanh toán
@note Nguồn: US-PAY-07 – Gửi ký điện tử và theo dõi phiên ký; gộp US-PAY-08 – Ký bảng thanh toán
@note Đặc tả use case SYS-PAY-07 – Ký bảng thanh toán:
@row Tên Use Case (SYS-PAY-07)
Ký bảng thanh toán
@row Tác nhân
- Nhân viên Kế toán lập bảng: gửi ký và theo dõi.
- Đại diện khách hàng: ký qua đường dẫn được gửi.
@row Mục tiêu
Đại diện khách hàng ký bảng thanh toán đã được Ban Giám đốc ký duyệt; lưu bản đã ký.
@row Kích hoạt
Người lập bảng chọn "Gửi ký" trên bảng Đã duyệt.
@row Tiền điều kiện
Người dùng đã đăng nhập (UC-CHUNG-01) và là người lập bảng. Bảng ở trạng thái Đã duyệt, đã có chữ ký đại diện công ty từ bước ký duyệt.
@row Hậu điều kiện
Thành công: Bảng ở trạng thái Ký hoàn tất, bản PDF đã ký được lưu.
Thất bại: Bảng trở về hoặc giữ Đã duyệt.
@row Dòng cơ bản
1. Người lập chọn "Gửi ký".
2. Hệ thống hiển thị người ký công ty (người đã ký duyệt) và đại diện khách hàng (họ tên, email, chức danh).
3. Người lập kiểm tra, bổ sung và xác nhận.
4. Hệ thống tạo phiên ký đã gắn chữ ký công ty, chuyển bảng sang Đang ký và gửi đường dẫn ký cho khách hàng (có thời hạn).
5. Đại diện khách hàng mở đường dẫn, xem bảng, vẽ chữ ký và xác nhận.
6. Hệ thống kiểm tra đường dẫn, phiên ký và nội dung; tạo bản PDF đã ký.
7. Hệ thống chuyển bảng sang Ký hoàn tất và thông báo người lập để phát hành (SYS-PAY-09).
@row Dòng thay thế
A1 – Gửi thư mời thất bại hoặc cần gửi lại: Người lập chọn gửi lại lời mời.
A2 – Khách hàng từ chối ký: Khách hàng nhập lý do; phiên ký kết thúc, bảng trở về Đã duyệt. Cần yêu cầu chỉnh sửa (SYS-PAY-19) trước khi gửi ký lại cùng nội dung.
A3 – Đường dẫn hết hạn: Phiên ký thất bại, bảng trở về Đã duyệt và có thể gửi ký lại.
@row Dòng ngoại lệ
E1 – Không phải người lập bảng: Hệ thống từ chối.
E2 – Bảng không ở trạng thái Đã duyệt hoặc đang có phiên ký: Không tạo phiên ký.
E3 – Thiếu hoặc sai họ tên, email đại diện khách hàng: Yêu cầu bổ sung.
E4 – Đường dẫn không hợp lệ hoặc phiên ký đã kết thúc: Không ghi nhận chữ ký.
