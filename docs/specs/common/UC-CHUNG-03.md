# UC-CHUNG-03 — Đăng xuất

| Mục | Nội dung |
|---|---|
| Tên UC | Đăng xuất |
| Use case ID | UC-CHUNG-03 |
| Mô tả | Use case mô tả quá trình kết thúc phiên làm việc hiện tại của người dùng nội bộ, do người dùng chủ động hoặc do phiên hết hạn/bị thu hồi. |
| Actor | Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Kế toán trưởng, Nhân viên Pháp chế, Ban Giám đốc, Quản trị hệ thống |
| Độ ưu tiên | Cao |
| Trigger | Người dùng chọn "Đăng xuất" trong menu tài khoản; hoặc phiên hết hạn do không thao tác; hoặc phiên bị thu hồi (đổi/đặt lại mật khẩu, tài khoản bị vô hiệu hóa). |

## Tiền điều kiện

1. Người dùng đã đăng nhập thành công (UC-CHUNG-01).
2. Phiên làm việc đang tồn tại.

## Hậu điều kiện

Thành công:

- Phiên hiện tại bị vô hiệu hóa phía server (refresh token bị thu hồi) và token phía trình duyệt bị xóa.
- Mọi request dùng phiên đã kết thúc đều bị từ chối.
- Nhật ký ghi nhận sự kiện đăng xuất (chủ động/hết hạn/bị thu hồi).
- Người dùng được đưa về màn hình đăng nhập.

Thất bại phía server:

- Phiên phía trình duyệt vẫn bị xóa; phiên phía server được đánh dấu để dọn dẹp sau (E1).

## Luồng cơ bản

1. Người dùng chọn "Đăng xuất".
2. Hệ thống tiếp nhận yêu cầu đăng xuất của phiên hiện tại.
3. Hệ thống thu hồi refresh token và vô hiệu hóa phiên phía server.
4. Hệ thống xóa token/cookie phiên phía trình duyệt.
5. Hệ thống ghi nhật ký đăng xuất.
6. Hệ thống điều hướng về màn hình đăng nhập và hiển thị "Bạn đã đăng xuất thành công".
7. Kết thúc use case.

## Luồng thay thế

### A1 — Có dữ liệu chưa lưu (tại bước 1)

Người dùng đang soạn dở (hợp đồng, bảng giá, sản lượng, bảng thanh toán…) → hệ thống hỏi xác nhận "Dữ liệu chưa được lưu sẽ bị mất. Bạn có chắc muốn đăng xuất?".

- Người dùng chọn "Đăng xuất" → tiếp tục bước 2.
- Người dùng chọn "Ở lại" → kết thúc use case, phiên giữ nguyên.

### A2 — Phiên hết hạn do không thao tác

Quá 30 phút không thao tác, hệ thống tự hủy phiên (bước 3–5), điều hướng về màn hình đăng nhập kèm thông báo "Phiên làm việc đã hết hạn, vui lòng đăng nhập lại". Sau khi đăng nhập lại, người dùng được đưa về trang đang làm (UC-CHUNG-01, A3).

### A3 — Phiên bị thu hồi

Khi mật khẩu được đổi/đặt lại hoặc Quản trị hệ thống vô hiệu hóa tài khoản, mọi phiên liên quan bị thu hồi; ở request tiếp theo, hệ thống từ chối, xóa token phía trình duyệt và điều hướng về màn hình đăng nhập với thông báo tương ứng.

## Luồng ngoại lệ

### E1 — Lỗi khi hủy phiên phía server (tại bước 3)

Hệ thống vẫn xóa token phía trình duyệt (bước 4) để người dùng không thể tiếp tục thao tác, ghi log lỗi để dọn phiên còn sót; access token còn lại tự hết hạn theo thời gian sống ngắn. Tiếp tục bước 6.

### E2 — Mất kết nối mạng (tại bước 2)

Hệ thống xóa token phía trình duyệt, đưa người dùng về màn hình đăng nhập; yêu cầu thu hồi phía server được thực hiện lại khi có kết nối hoặc phiên tự hết hạn.
