# SYS-ADM-07 – Xem danh sách phòng ban và trưởng phòng

## Tác nhân

Quản trị hệ thống có quyền quản lý người dùng.

## Mục tiêu

Nhận biết trưởng phòng của từng phòng ban và phòng ban chưa có trưởng phòng.

## Kích hoạt

Quản trị hệ thống mở màn hình Phòng ban theo đường dẫn.

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền quản lý người dùng.

## Hậu điều kiện

Hệ thống hiển thị danh sách phòng ban; dữ liệu không thay đổi.

## Dòng cơ bản

1. Hệ thống tải danh sách phòng ban và tài khoản.
2. Hệ thống hiển thị số phòng ban và các cột Mã, Phòng ban, Trưởng phòng; phòng chưa có trưởng phòng được đánh dấu “Chưa có trưởng phòng”.
3. Quản trị hệ thống tìm theo mã, tên phòng ban hoặc tên trưởng phòng, lọc theo đã có/chưa có trưởng phòng hoặc sắp xếp theo cột.
4. Hệ thống hiển thị các phòng ban phù hợp.

## Dòng thay thế

**A1 – Không có quyền.** Hệ thống không cho truy cập màn hình. Kết thúc use case.

**A4 – Không có phòng ban phù hợp.** Hệ thống hiển thị “Không có phòng ban phù hợp.” Quay lại bước 3.

## Dòng ngoại lệ

**E1 – Lỗi tải dữ liệu.** Hệ thống thông báo lỗi và cho thử lại.
