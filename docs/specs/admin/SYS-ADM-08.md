# SYS-ADM-08 – Xem thông báo gửi lỗi

## Tác nhân

Quản trị hệ thống có quyền quản lý người dùng.

## Mục tiêu

Biết các thông báo chưa đến được người nhận.

## Kích hoạt

Quản trị hệ thống mở màn hình Thông báo gửi lỗi theo đường dẫn.

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền quản lý người dùng.

## Hậu điều kiện

Hệ thống hiển thị danh sách thông báo gửi lỗi; dữ liệu không thay đổi.

## Dòng cơ bản

Hệ thống tải các thông báo có trạng thái gửi thất bại, cũ nhất trước.

Hệ thống hiển thị số thông báo và các cột Mã, Nội dung, Người nhận, Tạo lúc, Trạng thái (Gửi lỗi).

## Dòng thay thế

**A1 – Không có quyền.** Hệ thống không cho truy cập màn hình. Kết thúc use case.

**A2 – Không có thông báo lỗi.** Hệ thống hiển thị “Không có thông báo gửi lỗi.”

## Dòng ngoại lệ

**E1 – Lỗi tải dữ liệu.** Hệ thống thông báo lỗi và cho thử lại.
