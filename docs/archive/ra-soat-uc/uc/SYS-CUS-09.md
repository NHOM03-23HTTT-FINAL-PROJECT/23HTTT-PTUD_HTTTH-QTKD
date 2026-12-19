@title SYS-CUS-09 – Cập nhật người liên hệ
@row Tên Use Case (SYS-CUS-09)
9. Cập nhật người liên hệ
@row Tác nhân
Nhân viên Kinh doanh phụ trách khách hàng; Trưởng phòng Kinh doanh.
@row Mục tiêu
Sửa thông tin một người liên hệ đang có của khách hàng và lưu lịch sử.
@row Kích hoạt
Người dùng chọn sửa một người trong danh sách liên hệ.
@row Tiền điều kiện
Người dùng đã đăng nhập, có quyền cập nhật khách hàng; khách hàng do mình phụ trách hoặc người dùng là Trưởng phòng Kinh doanh. Người cần sửa còn trong danh sách.
@row Hậu điều kiện
Thông tin người liên hệ được cập nhật, phiên bản hồ sơ tăng, lịch sử ghi giá trị trước và sau.
@row Dòng cơ bản
1. Người dùng mở danh sách liên hệ và chọn sửa một người.
2. Hệ thống hiển thị họ tên, chức vụ, vai trò công việc, email, số điện thoại.
3. Người dùng sửa và lưu.
4. Hệ thống kiểm tra quyền, phiên bản, người liên hệ còn hiện hành và dữ liệu (bắt buộc họ tên và ít nhất email hoặc số điện thoại).
5. Hệ thống lưu, ghi lịch sử và hiển thị danh sách mới.
@row Dòng thay thế
A1 – Đặt làm liên hệ chính khi sửa: Lưu cùng lần (SYS-CUS-11).
A2 – Trùng email hoặc số điện thoại với người khác: Hệ thống hiển thị bản ghi trùng để người dùng xác nhận.
A3 – Hủy: Không lưu.
@row Dòng ngoại lệ
E1 – Không có quyền: Hệ thống từ chối.
E2 – Người liên hệ đã bị xóa hoặc hồ sơ đã thay đổi: Yêu cầu tải lại.
E3 – Dữ liệu sai định dạng hoặc không có thay đổi: Không lưu.
