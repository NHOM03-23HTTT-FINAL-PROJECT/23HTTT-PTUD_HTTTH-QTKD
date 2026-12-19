@title SYS-CTR-13 – Tạo phụ lục hợp đồng
@note Nguồn: US-CTR-09 - Tạo phụ lục hợp đồng.
@row Tên Use Case (SYS-CTR-13)
13. Tạo phụ lục hợp đồng
@row Tác nhân
Nhân viên Kinh doanh.
@row Mục tiêu
Tạo và lưu phụ lục Draft gắn với hợp đồng gốc để ghi nhận nội dung sửa đổi, bổ sung.
@row Kích hoạt
Người dùng chọn thêm phụ lục tại chi tiết hợp đồng, hoặc lập phụ lục gia hạn từ đề xuất gia hạn.
@row Tiền điều kiện
- Người dùng đã đăng nhập, là Nhân viên Kinh doanh phụ trách hợp đồng và có quyền tạo hợp đồng.
- Hợp đồng gốc ở trạng thái Đã duyệt, Đang ký, Đã ký hoặc Đang hiệu lực, còn hiệu lực và không có đề nghị hủy đang chờ.
@row Hậu điều kiện
- Thành công: phụ lục Nháp có mã riêng, gắn với hợp đồng gốc, người lập là người phụ trách.
- Thất bại: không tạo phụ lục; hợp đồng gốc không thay đổi.
@row Dòng cơ bản
1. Người dùng mở chi tiết hợp đồng và chọn thêm phụ lục.
2. Hệ thống kiểm tra quyền, trạng thái và hiệu lực hợp đồng gốc.
3. Hệ thống hiển thị thông tin hợp đồng gốc (chỉ đọc) và biểu mẫu: tên phụ lục, ngày bắt đầu hiệu lực, ngày kết thúc áp dụng (nếu có), lý do lập phụ lục, loại điều chỉnh. Dữ liệu được tự lưu nháp biểu mẫu.
4. Người dùng chọn một hoặc nhiều loại điều chỉnh: Gia hạn hợp đồng, Điều chỉnh dịch vụ và khu vực, Điều chỉnh điều khoản, Khác.
5. Người dùng nhập nội dung theo loại: mốc kết thúc cần gia hạn và ngày kết thúc mới; dịch vụ thêm hoặc bỏ (khu vực của dịch vụ bổ sung do Trưởng phòng Khai thác gán); nội dung điều khoản trước và sau; tên và nội dung điều chỉnh khác.
6. Người dùng chọn lưu nháp.
7. Hệ thống kiểm tra dữ liệu, thời hạn so với hợp đồng gốc và xung đột với các phụ lục khác.
8. Hệ thống tạo phụ lục Nháp, ghi nhật ký và mở chi tiết phụ lục.
@row Dòng thay thế
A1 – Lập từ đề xuất gia hạn: Biểu mẫu được điền sẵn thông tin gia hạn.
A2 – Hủy tạo phụ lục: Nếu đã nhập, hệ thống hỏi xác nhận trước khi rời; không tạo hồ sơ.
A3 – Bổ sung tệp đính kèm và bảng giá: Thực hiện tại chi tiết phụ lục; cần trước khi trình duyệt (SYS-CTR-04 A3).
@row Dòng ngoại lệ
E1 – Không đủ quyền: Hệ thống từ chối.
E2 – Trạng thái hoặc hiệu lực hợp đồng gốc không cho phép, hoặc đang có đề nghị hủy: Không tạo phụ lục.
E3 – Thiếu hoặc sai dữ liệu: Hệ thống đánh dấu trường lỗi, giữ dữ liệu.
E4 – Ngày nằm ngoài thời hạn hợp đồng, mốc gia hạn đã thay đổi hoặc thay đổi dịch vụ xung đột với phụ lục khác: Hệ thống báo lỗi, không lưu.
E5 – Hợp đồng gốc đã đổi trong lúc nhập: Hệ thống yêu cầu tải lại.
E6 – Không lưu được: Hệ thống báo lỗi, cho thử lại.
