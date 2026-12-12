# UC-CHUNG-04 — Đổi mật khẩu

| Mục | Nội dung |
|---|---|
| Tên UC | Đổi mật khẩu |
| Use case ID | UC-CHUNG-04 |
| Mô tả | Use case mô tả quá trình người dùng nội bộ đã đăng nhập thay đổi mật khẩu của mình; bao gồm trường hợp bắt buộc đổi mật khẩu khi đăng nhập lần đầu hoặc sau khi Quản trị hệ thống cấp lại mật khẩu tạm. |
| Actor | Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Kế toán trưởng, Nhân viên Pháp chế, Ban Giám đốc, Quản trị hệ thống |
| Độ ưu tiên | Trung bình |
| Trigger | Người dùng chọn "Đổi mật khẩu" trong trang thông tin cá nhân; hoặc hệ thống chuyển đến sau khi đăng nhập bằng mật khẩu tạm (UC-CHUNG-01, A2). |

## Tiền điều kiện

1. Người dùng đã đăng nhập (với trường hợp bắt buộc đổi: phiên chỉ được phép truy cập chức năng đổi mật khẩu).
2. Tài khoản ở trạng thái "Đang hoạt động".

## Hậu điều kiện

Thành công:

- Mật khẩu mới (dạng băm) được lưu; mật khẩu cũ không còn dùng được; cờ "bắt buộc đổi mật khẩu" (nếu có) được gỡ.
- Các phiên khác của tài khoản bị thu hồi; phiên hiện tại được cấp lại token mới.
- Nhật ký ghi nhận sự kiện đổi mật khẩu.

Thất bại:

- Mật khẩu giữ nguyên.

## Luồng cơ bản

1. Người dùng chọn "Đổi mật khẩu".
2. Hệ thống hiển thị biểu mẫu: Mật khẩu hiện tại, Mật khẩu mới, Xác nhận mật khẩu mới, kèm chính sách mật khẩu.
3. Người dùng nhập thông tin và nhấn "Lưu".
4. Hệ thống kiểm tra các trường bắt buộc.
5. Hệ thống xác minh mật khẩu hiện tại.
6. Hệ thống kiểm tra mật khẩu mới đạt chính sách, khác mật khẩu hiện tại và khớp với trường xác nhận.
7. Hệ thống cập nhật mật khẩu, gỡ cờ bắt buộc đổi (nếu có), thu hồi các phiên khác, cấp lại token cho phiên hiện tại và ghi nhật ký.
8. Hệ thống thông báo "Đổi mật khẩu thành công".
9. Kết thúc use case.

## Luồng thay thế

### A1 — Đổi mật khẩu bắt buộc (tại bước 8)

Nếu use case được gọi từ UC-CHUNG-01 (A2), sau khi đổi thành công hệ thống điều hướng người dùng đến trang làm việc theo vai trò.

### A2 — Hủy (tại bước 3)

Người dùng chọn "Hủy" → với đổi chủ động: quay về trang thông tin cá nhân, kết thúc use case; với đổi bắt buộc: hệ thống đăng xuất người dùng (UC-CHUNG-03).

## Luồng ngoại lệ

### E1 — Thiếu thông tin (tại bước 4)

Hệ thống báo lỗi tại trường còn trống. Quay lại bước 3.

### E2 — Mật khẩu hiện tại không đúng (tại bước 5)

Hệ thống báo "Mật khẩu hiện tại không chính xác" và tăng bộ đếm sai. Quay lại bước 3. Nếu sai đến lần thứ 05 liên tiếp, hệ thống chuyển tài khoản sang "Tạm khóa", thu hồi phiên, đăng xuất người dùng và ghi nhật ký. Kết thúc use case.

### E3 — Mật khẩu mới không hợp lệ (tại bước 6)

Không đạt chính sách, trùng mật khẩu hiện tại, hoặc không khớp trường xác nhận → hệ thống chỉ rõ lỗi. Quay lại bước 3.

### E4 — Lỗi khi lưu (tại bước 7)

Hệ thống hoàn tác thay đổi, giữ nguyên mật khẩu cũ và phiên hiện tại, thông báo "Không thể đổi mật khẩu, vui lòng thử lại." Kết thúc use case thất bại.
