@title SYS-ADM-08 – Xem thông báo gửi lỗi
@note Giao diện: Thông báo gửi lỗi (/quan-tri/thong-bao-loi).
@row Tên Use Case (SYS-ADM-08)
8. Xem thông báo gửi lỗi
@row Tác nhân
Quản trị hệ thống có quyền quản lý người dùng.
@row Mục tiêu
Biết các thông báo chưa đến được người nhận.
@row Kích hoạt
Quản trị hệ thống mở màn hình Thông báo gửi lỗi theo đường dẫn.
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền quản lý người dùng.
@row Hậu điều kiện
Hệ thống hiển thị danh sách thông báo gửi lỗi; dữ liệu không thay đổi.
@row Dòng cơ bản
Hệ thống tải các thông báo có trạng thái gửi thất bại, cũ nhất trước.
Hệ thống hiển thị số thông báo và các cột Mã, Nội dung, Người nhận, Tạo lúc, Trạng thái (Gửi lỗi).
@row Dòng thay thế
**A1 – Không có quyền.** Hệ thống không cho truy cập màn hình. Kết thúc use case.
**A2 – Không có thông báo lỗi.** Hệ thống hiển thị “Không có thông báo gửi lỗi.”
@row Dòng ngoại lệ
**E1 – Lỗi tải dữ liệu.** Hệ thống thông báo lỗi và cho thử lại.
