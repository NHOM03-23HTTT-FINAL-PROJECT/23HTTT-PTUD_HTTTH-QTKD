# SYS-ADM-06 – Xem danh sách và chi tiết tài khoản người dùng

## Tác nhân

Quản trị hệ thống có quyền quản lý người dùng.

## Mục tiêu

Tìm tài khoản, xem thông tin hiện hành và chọn thao tác quản trị phù hợp.

## Kích hoạt

Quản trị hệ thống chọn Tài khoản người dùng trong menu quản trị.

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền quản lý người dùng.

## Hậu điều kiện

Hệ thống hiển thị danh sách hoặc chi tiết tài khoản; dữ liệu tài khoản không thay đổi.

## Dòng cơ bản

1. Hệ thống tải danh sách tài khoản.
2. Hệ thống hiển thị số tài khoản và các cột Họ tên, Tên đăng nhập, Phòng ban, Vai trò, Trạng thái, kèm nút Tạo tài khoản (SYS-ADM-01).
3. Quản trị hệ thống tìm theo họ tên, tên đăng nhập hoặc email (không phân biệt dấu), lọc theo trạng thái hoặc sắp xếp theo cột.
4. Hệ thống hiển thị các tài khoản phù hợp.
5. Quản trị hệ thống chọn một dòng.
6. Hệ thống hiển thị Chi tiết tài khoản gồm họ tên, tên đăng nhập, phòng ban, vai trò, trạng thái.
7. Hệ thống hiển thị các nút phù hợp: Nhật ký (khi có quyền xem nhật ký, SYS-ADM-05), Vô hiệu hóa (SYS-ADM-02), Kích hoạt lại (SYS-ADM-03).

## Dòng thay thế

**A1 – Không có quyền.** Hệ thống không cho truy cập màn hình. Kết thúc use case.

**A4 – Không có tài khoản phù hợp.** Hệ thống hiển thị “Không có tài khoản phù hợp bộ lọc.” Quay lại bước 3.

**A6 – Không tìm thấy tài khoản theo đường dẫn.** Hệ thống hiển thị “Không tìm thấy tài khoản” và cho quay lại danh sách.

## Dòng ngoại lệ

**E1 – Lỗi tải dữ liệu.** Hệ thống thông báo lỗi và cho thử lại.
