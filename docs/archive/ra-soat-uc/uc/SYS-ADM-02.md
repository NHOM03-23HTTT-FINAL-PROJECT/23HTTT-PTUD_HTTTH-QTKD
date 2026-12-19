@title SYS-ADM-02 – Vô hiệu hóa tài khoản người dùng
@note Nguồn: US-ADM-02. Giao diện: Chi tiết tài khoản, hộp thoại Vô hiệu hóa tài khoản.
@row Tên Use Case (SYS-ADM-02)
2. Vô hiệu hóa tài khoản người dùng
@row Tác nhân
Quản trị hệ thống có quyền quản lý người dùng.
@row Mục tiêu
Chặn ngay quyền truy cập của tài khoản không còn được phép sử dụng hệ thống, đồng thời giữ tài khoản, phòng ban, vai trò và lịch sử thao tác.
@row Kích hoạt
Quản trị hệ thống mở chi tiết một tài khoản và chọn Vô hiệu hóa.
@row Tiền điều kiện
Quản trị hệ thống đã đăng nhập và có quyền quản lý người dùng. Tài khoản cần vô hiệu hóa đang hoạt động hoặc đang tạm khóa, và không phải tài khoản đang đăng nhập.
@row Hậu điều kiện
Khi lưu thành công, tài khoản ở trạng thái Vô hiệu hóa, mọi phiên đăng nhập bị thu hồi và yêu cầu khôi phục mật khẩu đang chờ bị hủy hiệu lực. Phòng ban, vai trò và hồ sơ liên quan giữ nguyên. Nhật ký ghi trạng thái trước và sau, lý do, người thực hiện và thời điểm. Khi lưu thất bại, trạng thái và các phiên đăng nhập giữ nguyên.
@row Dòng cơ bản
Quản trị hệ thống mở chi tiết tài khoản (SYS-ADM-06).
Hệ thống hiển thị nút Vô hiệu hóa với tài khoản chưa bị vô hiệu hóa và không phải tài khoản đang đăng nhập.
Quản trị hệ thống chọn Vô hiệu hóa.
Hệ thống hiển thị hộp thoại gồm họ tên, tên đăng nhập, email, phòng ban, vai trò, trạng thái, ô Lý do bắt buộc (tối đa 1000 ký tự) và lưu ý: người dùng bị đăng xuất ngay khỏi mọi thiết bị, lịch sử thao tác vẫn được giữ, hồ sơ đang giao không tự chuyển cho người khác.
Quản trị hệ thống nhập lý do và chọn Vô hiệu hóa. Nếu chọn Hủy, xử lý theo A5.
Hệ thống kiểm tra lại quyền, lý do, trạng thái hiện tại, tài khoản không phải của chính người thực hiện và không phải tài khoản Quản trị hệ thống đang hoạt động cuối cùng.
Hệ thống chuyển tài khoản sang Vô hiệu hóa, thu hồi mọi phiên đăng nhập, hủy yêu cầu khôi phục mật khẩu đang chờ và ghi nhật ký trong cùng một lần lưu.
Hệ thống thông báo đã vô hiệu hóa tài khoản và tải lại thông tin chi tiết.
@row Dòng thay thế
**A1 – Không có quyền quản lý người dùng.** Hệ thống không cho truy cập màn hình tài khoản; thao tác gửi trực tiếp bị từ chối. Kết thúc use case.
**A2.1 – Tài khoản đã Vô hiệu hóa.** Hệ thống hiển thị Kích hoạt lại theo SYS-ADM-03. Kết thúc use case.
**A2.2 – Tài khoản của chính người thực hiện.** Hệ thống không hiển thị nút Vô hiệu hóa; yêu cầu gửi trực tiếp bị từ chối. Kết thúc use case.
**A2.3 – Tài khoản đang Tạm khóa do đăng nhập sai.** Hệ thống vẫn cho vô hiệu hóa và xóa thông tin tạm khóa. Tiếp tục bước 3.
**A5 – Hủy trước khi xác nhận.** Hệ thống đóng hộp thoại, tài khoản giữ nguyên trạng thái. Kết thúc use case.
**A6.1 – Thiếu lý do.** Hệ thống báo “Nhập lý do.” và quay lại bước 5.
**A6.2 – Tài khoản vừa được người khác vô hiệu hóa.** Hệ thống thông báo tài khoản đã bị vô hiệu hóa trước đó và tải lại dữ liệu. Kết thúc use case.
**A6.3 – Tài khoản Quản trị hệ thống đang hoạt động cuối cùng.** Hệ thống từ chối và thông báo không thể vô hiệu hóa. Kết thúc use case.
@row Dòng ngoại lệ
**E1 – Lỗi tải danh sách tài khoản.** Hệ thống thông báo lỗi và cho thử lại.
**E6 – Hết phiên khi xác nhận.** Hệ thống yêu cầu đăng nhập lại. Tài khoản chưa bị vô hiệu hóa.
**E7 – Lỗi lưu trạng thái, thu hồi phiên hoặc ghi nhật ký.** Hệ thống hoàn tác lần lưu, báo không lưu được và cho thử lại từ bước 5.
