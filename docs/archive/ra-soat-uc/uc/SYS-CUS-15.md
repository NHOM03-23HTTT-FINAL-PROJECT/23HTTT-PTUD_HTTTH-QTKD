@title SYS-CUS-15 – Truy vết thay đổi hồ sơ khách hàng
@note US-CUS-11
@note Truy vết các thay đổi trên hồ sơ khách hàng
@row Tên Use Case (SYS-CUS-15)
Truy vết thay đổi hồ sơ khách hàng
@row Tác nhân
Trưởng phòng Kinh doanh, nhân sự Kinh doanh được giao quyền truy vết, Quản trị hệ thống.
@row Mục tiêu
Xem ai đã thay đổi gì trên hồ sơ khách hàng và vào thời điểm nào để kiểm tra, giải trình khi có sai lệch. (US-CUS-11)
@row Kích hoạt
Người dùng chọn "Xem lịch sử thay đổi" trên màn hình chi tiết khách hàng.
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền xem lịch sử thay đổi khách hàng.
@row Hậu điều kiện
- Hệ thống chỉ hiển thị lịch sử của khách hàng trong phạm vi được phép.
- Không bản ghi lịch sử nào bị sửa hoặc xóa.
@row Dòng cơ bản
1. Người dùng mở chi tiết khách hàng (SYS-CUS-06) và chọn "Xem lịch sử thay đổi".
2. Hệ thống kiểm tra quyền xem lịch sử và mở chức năng xem nhật ký hệ thống (UC-CHUNG-06) với đối tượng là khách hàng đang xem.
3. Hệ thống hiển thị các bản ghi theo thời gian mới nhất trước. Mỗi bản ghi gồm người thực hiện, thời điểm, hành động, nội dung hoặc trạng thái trước và sau, lý do hoặc ghi chú (nếu có). Hành động gồm tạo mới, cập nhật thông tin, thay đổi mã số thuế, tạm ngưng, kích hoạt lại và thay đổi người liên hệ.
4. Người dùng lọc theo khoảng thời gian, người thực hiện hoặc loại hành động. Hệ thống cập nhật danh sách.
5. Người dùng chọn một bản ghi. Hệ thống hiển thị giá trị trước và sau đã lưu, kể cả khi khác thông tin hiện tại của khách hàng. Use Case kết thúc.
@row Dòng thay thế
**A3 — Không có bản ghi phù hợp** - Hệ thống thông báo không có bản ghi phù hợp với điều kiện đang lọc, giữ điều kiện và cho người dùng điều chỉnh. **A4 — Khoảng thời gian không hợp lệ** - Ngày bắt đầu sau ngày kết thúc: hệ thống không áp dụng bộ lọc và yêu cầu người dùng điều chỉnh.
@row Dòng ngoại lệ
**E2 — Không có quyền xem lịch sử** - Hệ thống từ chối truy cập lịch sử; người dùng vẫn xem thông tin khách hàng theo quyền hiện có. **E3 — Không thể tải lịch sử** - Hệ thống thông báo lỗi, giữ điều kiện lọc và cho phép tải lại.
