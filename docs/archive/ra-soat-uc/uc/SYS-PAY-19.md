@title SYS-PAY-19 – Yêu cầu chỉnh sửa bảng thanh toán
@row Tên Use Case (SYS-PAY-19)
19. Yêu cầu chỉnh sửa bảng thanh toán
@row Tác nhân
Nhân viên Kế toán, Kế toán trưởng.
@row Mục tiêu
Đề nghị Ban Giám đốc cho phép sửa sai sót trên bảng đã trình duyệt, đang ký hoặc đã ký.
@row Kích hoạt
Người dùng phát hiện sai sót và chọn lập yêu cầu chỉnh sửa.
@row Tiền điều kiện
Người dùng đã đăng nhập, có quyền yêu cầu chỉnh sửa. Bảng ở trạng thái Trình duyệt, Đã duyệt, Đang ký, Ký hoàn tất hoặc Phát hành; không có yêu cầu chỉnh sửa hay hủy đang chờ.
@row Hậu điều kiện
Yêu cầu ở trạng thái Chờ duyệt (SYS-PAY-18); bảng chưa thay đổi.
@row Dòng cơ bản
1. Người dùng mở bảng và chọn yêu cầu chỉnh sửa.
2. Hệ thống hiển thị trạng thái bảng và các dòng dịch vụ.
3. Người dùng chọn nguồn phát hiện sai sót, chọn dòng liên quan, nhập nội dung sai sót và lý do, đính kèm tệp nếu có (tối đa 20 MB).
4. Người dùng gửi yêu cầu.
5. Hệ thống kiểm tra điều kiện, lưu yêu cầu và thông báo Ban Giám đốc.
@row Dòng thay thế
A1 – Rút yêu cầu: Người lập yêu cầu rút khi chưa được quyết định.
A2 – Bảng chưa trình hoặc đang Yêu cầu sửa: Không cần yêu cầu, người lập sửa trực tiếp (SYS-PAY-14).
@row Dòng ngoại lệ
E1 – Không có quyền: Hệ thống từ chối.
E2 – Bảng Bị từ chối hoặc Đã hủy, hoặc đã có yêu cầu đang chờ: Không nhận yêu cầu.
E3 – Thiếu nội dung, lý do, nguồn hoặc tệp sai định dạng: Yêu cầu sửa.
