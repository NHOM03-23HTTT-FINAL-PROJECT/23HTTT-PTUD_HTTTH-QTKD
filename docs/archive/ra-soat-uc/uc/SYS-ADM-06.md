@title SYS-ADM-06 – Xem danh sách và chi tiết tài khoản người dùng
@note Giao diện: Tài khoản người dùng, Chi tiết tài khoản.
@row Tên Use Case (SYS-ADM-06)
6. Xem danh sách và chi tiết tài khoản người dùng
@row Tác nhân
Quản trị hệ thống có quyền quản lý người dùng.
@row Mục tiêu
Tìm tài khoản, xem thông tin hiện hành và chọn thao tác quản trị phù hợp.
@row Kích hoạt
Quản trị hệ thống chọn Tài khoản người dùng trong menu quản trị.
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền quản lý người dùng.
@row Hậu điều kiện
Hệ thống hiển thị danh sách hoặc chi tiết tài khoản; dữ liệu tài khoản không thay đổi.
@row Dòng cơ bản
Hệ thống tải danh sách tài khoản.
Hệ thống hiển thị số tài khoản và các cột Họ tên, Tên đăng nhập, Phòng ban, Vai trò, Trạng thái, kèm nút Tạo tài khoản (SYS-ADM-01).
Quản trị hệ thống tìm theo họ tên, tên đăng nhập hoặc email (không phân biệt dấu), lọc theo trạng thái hoặc sắp xếp theo cột.
Hệ thống hiển thị các tài khoản phù hợp.
Quản trị hệ thống chọn một dòng.
Hệ thống hiển thị Chi tiết tài khoản gồm họ tên, tên đăng nhập, phòng ban, vai trò, trạng thái.
Hệ thống hiển thị các nút phù hợp: Nhật ký (khi có quyền xem nhật ký, SYS-ADM-05), Vô hiệu hóa (SYS-ADM-02), Kích hoạt lại (SYS-ADM-03).
@row Dòng thay thế
**A1 – Không có quyền.** Hệ thống không cho truy cập màn hình. Kết thúc use case.
**A4 – Không có tài khoản phù hợp.** Hệ thống hiển thị “Không có tài khoản phù hợp bộ lọc.” Quay lại bước 3.
**A6 – Không tìm thấy tài khoản theo đường dẫn.** Hệ thống hiển thị “Không tìm thấy tài khoản” và cho quay lại danh sách.
@row Dòng ngoại lệ
**E1 – Lỗi tải dữ liệu.** Hệ thống thông báo lỗi và cho thử lại.
