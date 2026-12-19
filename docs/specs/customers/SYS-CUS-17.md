# SYS-CUS-17 – Phản hồi yêu cầu phối hợp khi khách hàng tạm ngưng

## Tác nhân

Người dùng thuộc phòng ban được yêu cầu phối hợp (Kế toán, Khai thác, Pháp chế).

## Mục tiêu

Phản hồi việc đã xử lý liên quan khách hàng bị tạm ngưng để Kinh doanh theo dõi.

## Kích hoạt

Người dùng nhận thông báo hoặc mở "Yêu cầu phối hợp phòng ban".

## Tiền điều kiện

Người dùng đang hoạt động, thuộc phòng ban được yêu cầu; yêu cầu chưa được phản hồi.

## Hậu điều kiện

Phản hồi được lưu cùng người phản hồi và thời điểm; hiển thị tại hồ sơ khách hàng.

## Dòng cơ bản

1. Người dùng mở danh sách yêu cầu phối hợp của phòng.

2. Hệ thống hiển thị khách hàng, nội dung việc cần phối hợp, người yêu cầu và thời điểm.

3. Người dùng nhập nội dung phản hồi (tối đa 4000 ký tự) và gửi.

4. Hệ thống kiểm tra phòng ban và trạng thái yêu cầu.

5. Hệ thống lưu phản hồi.

## Dòng thay thế

A1 – Kinh doanh xem tình hình: Mở hồ sơ khách hàng, xem các yêu cầu của lần tạm ngưng gần nhất.

## Dòng ngoại lệ

E1 – Không thuộc phòng ban được yêu cầu: Hệ thống từ chối.

E2 – Yêu cầu đã được phản hồi: Không ghi lại.

E3 – Nội dung trống hoặc quá dài: Yêu cầu sửa.
