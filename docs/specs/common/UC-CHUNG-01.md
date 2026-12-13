# UC-CHUNG-01 — Đăng nhập

| Mục | Nội dung |
|---|---|
| Tên UC | Đăng nhập |
| Use case ID | UC-CHUNG-01 |
| Mô tả | Use case mô tả quá trình người dùng nội bộ đăng nhập bằng tên đăng nhập/email công ty và mật khẩu để truy cập các chức năng tương ứng với vai trò, phòng ban và phạm vi dữ liệu được phân quyền. |
| Actor | Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Kế toán trưởng, Nhân viên Pháp chế, Giám đốc, Quản trị hệ thống |
| Độ ưu tiên | Cao |
| Trigger | Người dùng truy cập hệ thống khi chưa đăng nhập, nhấn "Đăng nhập", hoặc bị điều hướng đến trang đăng nhập khi mở một chức năng/đường dẫn hồ sơ yêu cầu xác thực (ví dụ từ email thông báo). |

## Biến thể theo vai trò

Sau khi đăng nhập, hệ thống điều hướng đến trang làm việc mặc định theo vai trò (luôn có khối "Hồ sơ chờ tôi xử lý" và thông báo chưa đọc):

- Kinh doanh: Khách hàng, Hợp đồng, Bảng giá.
- Khai thác: Khu vực khai thác, Sản lượng theo kỳ.
- Nhân viên Kế toán xem bảng mình lập hoặc được giao duyệt trong lượt mới nhất và đối soát bảng mình lập.
- Kế toán trưởng xem bảng toàn phòng, xử lý bảng mình lập và phân công bước Duyệt kế toán khi là quản lý phòng có quyền.
- Pháp chế: Hồ sơ chờ rà soát.
- Giám đốc nhận trực tiếp hồ sơ chờ phê duyệt và xem hồ sơ chờ ký.
- Quản trị hệ thống: Quản lý người dùng, phân quyền, cấu hình quy trình phê duyệt, loại hồ sơ.

Mỗi tài khoản có đúng một vai trò. Trang làm việc dùng quyền thực tế trong phiên theo [hợp đồng Identity](../identity/list_api-auth.md). Quyền xem toàn phòng không cấp quyền sửa bảng của người khác.

## Tiền điều kiện

1. Tài khoản đã được Quản trị hệ thống tạo và gán đúng một vai trò.
2. Người dùng chưa đăng nhập hoặc phiên trước đã hết hiệu lực.

## Hậu điều kiện

Thành công:

- Phiên làm việc mới được thiết lập, gắn với đúng tài khoản, vai trò, phòng ban và phạm vi dữ liệu.
- Bộ đếm đăng nhập sai được đặt lại về 0.
- Nhật ký ghi nhận đăng nhập thành công (thời gian, IP, thiết bị).
- Người dùng được điều hướng đến trang làm việc theo vai trò hoặc trang đã yêu cầu trước đó.

Thất bại:

- Không thiết lập phiên, không cấp quyền truy cập.
- Trạng thái tài khoản không đổi, trừ trường hợp E2.2 (chuyển "Tạm khóa").
- Nhật ký ghi nhận lần đăng nhập thất bại.

## Luồng cơ bản

1. Người dùng chọn "Đăng nhập" (hoặc bị điều hướng đến trang đăng nhập).
2. Hệ thống hiển thị biểu mẫu: Tên đăng nhập/Email công ty, Mật khẩu, tùy chọn "Ghi nhớ đăng nhập".
3. Người dùng nhập thông tin và nhấn "Đăng nhập".
4. Hệ thống kiểm tra các trường bắt buộc đã được nhập đầy đủ.
5. Hệ thống đối chiếu thông tin đăng nhập với dữ liệu tài khoản (mật khẩu được so khớp dưới dạng băm).
6. Hệ thống kiểm tra trạng thái tài khoản là "Đang hoạt động" và tài khoản đã được gán vai trò.
7. Hệ thống đặt lại bộ đếm đăng nhập sai; nạp vai trò, phòng ban và phạm vi dữ liệu của người dùng.
8. Hệ thống thiết lập phiên làm việc an toàn (access token ngắn hạn + refresh token).
9. Hệ thống ghi nhật ký đăng nhập thành công.
10. Hệ thống điều hướng người dùng đến trang làm việc theo vai trò.
11. Kết thúc use case.

## Luồng thay thế

### A1 — Quên mật khẩu (tại bước 3)

Người dùng nhấn "Quên mật khẩu" → chuyển sang UC-CHUNG-02.

### A2 — Bắt buộc đổi mật khẩu (tại bước 7)

Tài khoản đăng nhập lần đầu hoặc mật khẩu vừa được Quản trị hệ thống cấp lại → hệ thống chỉ cho phép truy cập màn hình đổi mật khẩu, chuyển sang UC-CHUNG-04. Sau khi đổi thành công, tiếp tục bước 10.

### A3 — Quay lại trang đã yêu cầu (tại bước 10)

Người dùng bị điều hướng đến đăng nhập từ một đường dẫn cụ thể (ví dụ link hồ sơ trong thông báo) → hệ thống chuyển về đúng trang đó; nếu người dùng không có quyền với trang đó, hệ thống hiển thị thông báo "Bạn không có quyền truy cập nội dung này" và chuyển về trang làm việc theo vai trò.

## Luồng ngoại lệ

### E1 — Thiếu thông tin (tại bước 4)

Hệ thống báo lỗi ngay tại trường còn trống, yêu cầu nhập đầy đủ. Quay lại bước 3.

### E2 — Thông tin đăng nhập không chính xác (tại bước 5)

Hệ thống hiển thị thông báo chung "Tên đăng nhập hoặc mật khẩu không chính xác" (không phân biệt sai tên đăng nhập hay sai mật khẩu). Nếu tài khoản tồn tại, hệ thống tăng bộ đếm đăng nhập sai liên tiếp.

- **E2.1 — Chưa vượt ngưỡng:** Hiển thị số lần thử còn lại, quay lại bước 3.
- **E2.2 — Sai đến lần thứ 05:** Hệ thống chuyển tài khoản sang "Tạm khóa" trong 15 phút, ghi nhật ký, hiển thị "Tài khoản đã bị tạm khóa do đăng nhập sai quá số lần cho phép. Vui lòng thử lại sau 15 phút hoặc liên hệ Quản trị hệ thống." Kết thúc use case.

### E3 — Tài khoản đang "Tạm khóa" (tại bước 6)

Hệ thống từ chối đăng nhập, hiển thị thời gian còn lại của lần khóa. Kết thúc use case.

### E4 — Tài khoản "Vô hiệu hóa" (tại bước 6)

Hệ thống từ chối đăng nhập, hiển thị "Tài khoản đã bị vô hiệu hóa, vui lòng liên hệ Quản trị hệ thống." Kết thúc use case.

### E5 — Tài khoản chưa được gán vai trò (tại bước 6)

Hệ thống từ chối đăng nhập, hiển thị "Tài khoản chưa được phân quyền, vui lòng liên hệ Quản trị hệ thống." Kết thúc use case.

### E6 — Lỗi truy cập dữ liệu hoặc không thể thiết lập phiên (tại bước 5–8)

Hệ thống không tạo phiên, không cấp quyền, hiển thị "Hệ thống tạm thời không xử lý được yêu cầu đăng nhập, vui lòng thử lại sau." Ghi log lỗi. Kết thúc use case thất bại.
