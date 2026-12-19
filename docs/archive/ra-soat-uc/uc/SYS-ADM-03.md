@title SYS-ADM-03 – Kích hoạt lại tài khoản người dùng
@note Nguồn: US-ADM-03. Giao diện: Chi tiết tài khoản, hộp thoại Kích hoạt lại tài khoản.
@row Tên Use Case (SYS-ADM-03)
3. Kích hoạt lại tài khoản người dùng
@row Tác nhân
Quản trị hệ thống có quyền quản lý người dùng.
@row Mục tiêu
Cho nhân sự quay lại sử dụng đúng tài khoản cũ với phòng ban và vai trò hiện hành, để lịch sử thao tác không bị tách sang tài khoản khác.
@row Kích hoạt
Quản trị hệ thống mở chi tiết một tài khoản Vô hiệu hóa và chọn Kích hoạt lại.
@row Tiền điều kiện
Quản trị hệ thống đã đăng nhập và có quyền quản lý người dùng. Tài khoản cần kích hoạt đang Vô hiệu hóa.
@row Hậu điều kiện
Khi lưu thành công, tài khoản ở trạng thái Đang hoạt động với phòng ban và vai trò đã xác nhận, người dùng đăng nhập được bằng mật khẩu hiện có. Nhật ký ghi trạng thái trước và sau, phòng ban và vai trò trước và sau, lý do, người thực hiện và thời điểm. Khi lưu thất bại, tài khoản giữ Vô hiệu hóa.
@row Dòng cơ bản
Quản trị hệ thống mở chi tiết tài khoản (SYS-ADM-06) và chọn Kích hoạt lại.
Hệ thống hiển thị hộp thoại gồm thông tin tài khoản, lý do vô hiệu hóa gần nhất và lịch sử trạng thái (thời điểm, hành động, người thực hiện, lý do).
Hệ thống điền sẵn phòng ban và vai trò hiện tại; ô vai trò chỉ liệt kê vai trò thuộc phòng ban đang chọn.
Quản trị hệ thống điều chỉnh phòng ban, vai trò nếu cần và nhập Lý do kích hoạt lại (bắt buộc, tối đa 1000 ký tự).
Quản trị hệ thống chọn Kích hoạt lại. Nếu chọn Hủy, xử lý theo A5.
Hệ thống kiểm tra lại quyền, lý do, tài khoản đang Vô hiệu hóa và vai trò thuộc phòng ban đã chọn.
Hệ thống chuyển tài khoản sang Đang hoạt động, lưu phòng ban và vai trò, ghi nhật ký trong cùng một lần lưu. Mật khẩu và yêu cầu đổi mật khẩu tạm (nếu còn) giữ nguyên.
Hệ thống thông báo đã kích hoạt lại và tải lại thông tin chi tiết.
@row Dòng thay thế
**A1 – Không có quyền quản lý người dùng.** Hệ thống không cho truy cập màn hình tài khoản; thao tác gửi trực tiếp bị từ chối. Kết thúc use case.
**A1.1 – Tài khoản đang hoạt động hoặc tạm khóa.** Hệ thống không hiển thị Kích hoạt lại. Kết thúc use case.
**A5 – Hủy trước khi xác nhận.** Hệ thống đóng hộp thoại, tài khoản giữ Vô hiệu hóa. Kết thúc use case.
**A6.1 – Thiếu phòng ban, vai trò, lý do hoặc vai trò không thuộc phòng ban.** Hệ thống chỉ rõ ô cần sửa, giữ dữ liệu đã nhập và quay lại bước 4.
**A6.2 – Tài khoản vừa được người khác kích hoạt lại.** Hệ thống thông báo tài khoản không còn ở trạng thái vô hiệu hóa và tải lại dữ liệu. Kết thúc use case.
**A8 – Nhân sự không nhớ mật khẩu.** Sau khi kích hoạt, nhân sự lấy lại mật khẩu qua chức năng Quên mật khẩu bằng email công ty đã đăng ký.
@row Dòng ngoại lệ
**E2.1 – Lỗi tải lịch sử trạng thái hoặc danh sách phòng ban.** Hệ thống thông báo lỗi, cho Thử lại và chưa cho xác nhận.
**E6 – Hết phiên khi xác nhận.** Hệ thống yêu cầu đăng nhập lại. Tài khoản vẫn Vô hiệu hóa.
**E7 – Lỗi lưu trạng thái, phòng ban, vai trò hoặc nhật ký.** Hệ thống hoàn tác lần lưu, báo không lưu được và cho thử lại từ bước 5.
