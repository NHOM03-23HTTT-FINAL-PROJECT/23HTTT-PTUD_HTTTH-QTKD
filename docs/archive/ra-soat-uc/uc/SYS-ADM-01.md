@title SYS-ADM-01 – Tạo tài khoản người dùng
@note Nguồn: US-ADM-01. Giao diện: Quản lý tài khoản, biểu mẫu Tạo tài khoản.
@row Tên Use Case (SYS-ADM-01)
1. Tạo tài khoản người dùng
@row Tác nhân
Quản trị hệ thống có quyền quản lý người dùng.
@row Mục tiêu
Cấp tài khoản cho nhân sự của một phòng ban với đúng một vai trò thuộc phòng ban đó, để nhân sự đăng nhập và sử dụng các chức năng theo quyền của vai trò.
@row Kích hoạt
Quản trị hệ thống chọn Tạo tài khoản trên màn hình Quản lý tài khoản.
@row Tiền điều kiện
Quản trị hệ thống đã đăng nhập, đã đổi mật khẩu tạm nếu có và có quyền quản lý người dùng. Danh mục phòng ban và vai trò đã được khởi tạo.
@row Hậu điều kiện
Khi lưu thành công, tài khoản mới ở trạng thái Hoạt động, có một vai trò thuộc phòng ban đã chọn và phải đổi mật khẩu ở lần đăng nhập đầu. Nhật ký ghi người tạo, thời điểm và thông tin tài khoản, không gồm mật khẩu. Khi lưu thất bại, hệ thống không tạo tài khoản và không ghi nhật ký tạo tài khoản.
@row Dòng cơ bản
Hệ thống kiểm tra quyền quản lý người dùng của Quản trị hệ thống. Hệ thống tải danh sách phòng ban và danh sách vai trò của từng phòng ban. Hệ thống hiển thị biểu mẫu gồm họ tên, tên đăng nhập, email công ty, phòng ban, vai trò và mật khẩu tạm. Ô vai trò chỉ liệt kê vai trò thuộc phòng ban đang chọn. Khi đổi phòng ban, vai trò đã chọn bị bỏ chọn. Quản trị hệ thống nhập thông tin nhân sự, chọn phòng ban, vai trò và nhập mật khẩu tạm. Khi rời ô tên đăng nhập hoặc email, hệ thống kiểm tra sớm và báo ngay nếu thông tin đã được dùng.
Quản trị hệ thống chọn Tạo tài khoản. Nếu chọn Hủy, xử lý theo A5. Hệ thống kiểm tra lại quyền và các ô bắt buộc. Họ tên tối đa 200 ký tự. Tên đăng nhập được chuyển về chữ thường, tối đa 100 ký tự, chỉ gồm a-z, chữ số, dấu chấm, gạch dưới, gạch ngang. Email đúng cú pháp. Mật khẩu tạm có tối thiểu 12 ký tự, không quá 72 byte, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt. Vai trò thuộc phòng ban đã chọn. Hệ thống chuyển email về chữ thường, kiểm tra tên đăng nhập và email chưa thuộc tài khoản nào, kể cả tài khoản Tạm ngưng. Hệ thống lưu tài khoản ở trạng thái Hoạt động, gán vai trò, lưu mật khẩu tạm ở dạng băm, đánh dấu phải đổi mật khẩu và ghi nhật ký trong cùng một lần lưu. Hệ thống thông báo tạo thành công kèm nhắc người dùng phải đổi mật khẩu ở lần đăng nhập đầu, đóng biểu mẫu và tải lại danh sách tài khoản. Mật khẩu tạm không được hiển thị lại.
@row Dòng thay thế
**A1 – Không có quyền quản lý người dùng.** Hệ thống không hiển thị chức năng Tạo tài khoản. Truy cập bằng đường dẫn trực tiếp bị từ chối với thông báo không có quyền. Kết thúc use case.
**A3 – Phòng ban chưa có vai trò nào.** Ô vai trò để trống kèm thông báo phòng ban chưa có vai trò để gán. Hệ thống không cho lưu cho đến khi chọn phòng ban có vai trò.
**A5 – Hủy trước khi lưu.** Nếu biểu mẫu đã có thay đổi, hệ thống hỏi “Bỏ thông tin đang nhập?” với hai lựa chọn Tiếp tục nhập (quay lại bước 4) và Bỏ thay đổi. Khi bỏ thay đổi, hệ thống đóng biểu mẫu và không tạo tài khoản. Kết thúc use case.
**A6.1 – Thiếu thông tin bắt buộc hoặc sai định dạng.** Hệ thống chỉ rõ từng ô cần bổ sung hoặc sửa, giữ dữ liệu đã nhập và quay lại bước 4.
**A6.2 – Mật khẩu tạm không đạt quy tắc.** Hệ thống nêu các điều kiện chưa đạt về độ dài, chữ hoa, chữ thường, chữ số hoặc ký tự đặc biệt và quay lại bước 4.
**A6.3 – Vai trò không thuộc phòng ban đã chọn.** Hệ thống từ chối lưu, báo lỗi tại ô vai trò và yêu cầu chọn lại. Quay lại bước 4.
**A6.4 – Quản trị hệ thống mất quyền trong lúc nhập.** Hệ thống từ chối lưu, thông báo không có quyền và kết thúc use case.
**A7 – Tên đăng nhập hoặc email đã tồn tại.** Hệ thống chỉ rõ thông tin bị trùng, kể cả khi thuộc tài khoản Tạm ngưng, và không tạo tài khoản. Nếu nhân sự đã có tài khoản Tạm ngưng, Quản trị hệ thống kích hoạt lại theo SYS-ADM-03 thay vì tạo mới. Quay lại bước 4.
**A8 – Lưu trùng hoặc đồng thời.** Nếu Quản trị hệ thống bấm Lưu nhiều lần, hệ thống chỉ xử lý một lần. Nếu hai yêu cầu dùng cùng tên đăng nhập hoặc email gần như cùng lúc, chỉ một tài khoản được lưu, yêu cầu còn lại xử lý theo A7.
@row Dòng ngoại lệ
**E2 – Lỗi tải danh mục phòng ban.** Hệ thống thông báo lỗi, không hiển thị biểu mẫu và cho thử lại từ bước 2.
**E6 – Hết phiên khi lưu.** Hệ thống yêu cầu đăng nhập lại. Tài khoản chưa được tạo.
**E8 – Lỗi lưu tài khoản hoặc nhật ký.** Hệ thống hoàn tác lần lưu, không tạo tài khoản, thông báo lỗi và giữ dữ liệu trên biểu mẫu để thử lại từ bước 5.
**E9 – Mất kết nối trước khi nhận kết quả.** Hệ thống báo không lưu được. Khi Quản trị hệ thống gửi lại cùng dữ liệu trên biểu mẫu đang mở, hệ thống trả về tài khoản đã tạo (nếu có) và không tạo tài khoản trùng. Nếu dữ liệu đã đổi so với lần gửi đã được lưu, hệ thống yêu cầu đóng hộp thoại và thử lại.
