# UC-CHUNG-02 – Quên mật khẩu

## Mô tả

Use case mô tả quá trình người dùng nội bộ lấy lại quyền truy cập khi quên mật khẩu, bằng cách xác thực qua mã OTP gửi đến email công ty đã đăng ký và thiết lập mật khẩu mới.

## Tác nhân

Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Nhân viên Pháp chế, Ban Giám đốc, Quản trị hệ thống

## Độ ưu tiên

Trung bình

## Kích hoạt

Người dùng nhấn "Quên mật khẩu" trên màn hình đăng nhập (UC-CHUNG-01, luồng A1).

## Tiền điều kiện

1. Tài khoản đã tồn tại và có email công ty hợp lệ.

2. Tài khoản không ở trạng thái "Vô hiệu hóa".

3. Dịch vụ gửi email (thật hoặc mô phỏng) sẵn sàng.

## Hậu điều kiện

Thành công: • Mật khẩu mới (dạng băm) được cập nhật; mật khẩu cũ không còn dùng được. • Mã OTP đã dùng bị vô hiệu hóa. • Tất cả phiên đang mở của tài khoản bị thu hồi. • Bộ đếm đăng nhập sai được đặt lại; nếu tài khoản đang "Tạm khóa" thì được mở khóa. • Nhật ký ghi nhận sự kiện đặt lại mật khẩu. Thất bại: • Mật khẩu và dữ liệu tài khoản giữ nguyên.

## Dòng cơ bản

1. Người dùng nhấn "Quên mật khẩu" tại màn hình đăng nhập.

2. Hệ thống hiển thị biểu mẫu nhập tên đăng nhập/email công ty.

3. Người dùng nhập thông tin và nhấn "Gửi mã xác thực".

4. Hệ thống kiểm tra định dạng và đối chiếu với dữ liệu tài khoản.

5. Hệ thống tạo mã OTP, thiết lập thời hạn hiệu lực, vô hiệu hóa các mã cũ (nếu có) và gửi mã đến email công ty của tài khoản.

6. Hệ thống hiển thị màn hình nhập OTP kèm thông báo chung "Nếu tài khoản đủ điều kiện, mã sẽ được gửi đến email đăng ký" và đồng hồ đếm ngược thời hạn mã.

7. Người dùng nhập mã OTP và nhấn "Xác nhận".

8. Hệ thống kiểm tra mã đúng, còn hiệu lực và thuộc đúng yêu cầu đang thực hiện.

9. Hệ thống hiển thị biểu mẫu "Mật khẩu mới" và "Xác nhận mật khẩu mới" kèm chính sách mật khẩu.

10. Người dùng nhập mật khẩu mới và nhấn "Đặt lại mật khẩu".

11. Hệ thống kiểm tra mật khẩu mới đạt chính sách và hai trường khớp nhau.

12. Hệ thống cập nhật mật khẩu, vô hiệu hóa OTP, thu hồi mọi phiên đang mở, mở khóa tài khoản (nếu đang "Tạm khóa") và ghi nhật ký.

13. Hệ thống thông báo "Đặt lại mật khẩu thành công" và điều hướng về màn hình đăng nhập.

14. Kết thúc use case.

## Dòng thay thế

A1 - Quay lại (tại bước 7): Người dùng chọn "Quay lại" → hệ thống trở về màn hình nhập tên đăng nhập/email. Quay lại bước 2.

A2 - Gửi lại mã (tại bước 7): Khi đã hết thời gian chờ 60 giây, người dùng chọn "Gửi lại mã" → hệ thống vô hiệu hóa OTP trước đó, tạo và gửi OTP mới. Quay lại bước 6.

A3 - Quay lại đăng nhập (tại bất kỳ bước nào trước bước 12): Người dùng chọn "Quay lại đăng nhập" → hệ thống trở về màn hình đăng nhập, mật khẩu không thay đổi. Kết thúc use case.

## Dòng ngoại lệ

E1 - Thiếu thông tin/sai định dạng (tại bước 4): Hệ thống báo lỗi tại trường nhập. Quay lại bước 3.

E2 - Không tìm thấy tài khoản hoặc tài khoản "Vô hiệu hóa" (tại bước 4): Hệ thống không gửi OTP nhưng vẫn hiển thị thông báo chung như bước 6 (không tiết lộ tài khoản có tồn tại hay không). Kết thúc use case.

E3 - Không gửi được email (tại bước 5): Hệ thống thông báo "Chưa gửi được mã xác thực, vui lòng thử lại" và cho phép gửi lại. Quay lại bước 6 (luồng A2).

E4 - Mã OTP không chính xác (tại bước 8): Hệ thống báo "Mã xác thực không hợp lệ", đề nghị kiểm tra mã hoặc yêu cầu mã mới. • E4.1: Người dùng nhập lại. Quay lại bước 7. • E4.2: Người dùng chọn "Gửi lại mã". Chuyển sang A2.

E5 - Mã OTP hết hạn (tại bước 8): Hệ thống báo "Mã xác thực đã hết hạn", yêu cầu gửi lại mã. Chuyển sang A2.

E6 - Nhập sai OTP quá 05 lần (tại bước 8): Hệ thống vô hiệu hóa OTP hiện tại và không cấp mã mới cho tài khoản trong 15 phút; màn hình vẫn báo mã không hợp lệ. Kết thúc use case.

E7 - Vượt giới hạn gửi lại mã (tại A2): Quá 04 lần gửi mã trong 15 phút, hệ thống không gửi thêm mã nhưng giữ nguyên thông báo chung; yêu cầu dồn dập từ cùng một địa chỉ IP nhận "Bạn đã gửi quá nhiều yêu cầu. Vui lòng đợi một phút rồi thử lại." Kết thúc use case.

E8 - Mật khẩu mới không hợp lệ (tại bước 11): Mật khẩu không đạt chính sách, trùng mật khẩu hiện tại, hoặc hai trường không khớp → hệ thống chỉ rõ lỗi. Quay lại bước 10.

E9 - Lỗi khi cập nhật mật khẩu (tại bước 12): Hệ thống hoàn tác toàn bộ thay đổi, giữ nguyên mật khẩu cũ, thông báo "Chưa xác nhận được kết quả đặt lại mật khẩu. Vui lòng thử lại." Kết thúc use case thất bại.
