@title SYS-ARE-16 – Xem lịch sử biến động và nhật ký kiểm toán khu vực
@note US-ARE-16
@note Xem lịch sử biến động và nhật ký kiểm toán khu vực
@row Tên Use Case (SYS-ARE-16)
16. Xem lịch sử biến động và nhật ký kiểm toán khu vực
@row Tác nhân
Trưởng phòng Khai thác; Ban Giám đốc.
@row Mục tiêu
Xem dòng thời gian mọi biến động dữ liệu của khu vực từ khi khởi tạo để phục vụ thanh tra, kiểm toán và truy vết trách nhiệm khi có sai lệch số liệu. (US-ARE-16 – Xem lịch sử biến động và nhật ký kiểm toán khu vực)
@row Kích hoạt
Người dùng mở thẻ "Lịch sử biến động" trên trang chi tiết khu vực.
@row Tiền điều kiện
Người dùng đã đăng nhập với vai trò Trưởng phòng Khai thác hoặc Ban Giám đốc. Khu vực tồn tại.
@row Hậu điều kiện
Hệ thống chỉ hiển thị nhật ký, không có thao tác sửa hoặc xóa bản ghi nhật ký. Không làm thay đổi khu vực hoặc nhật ký; mỗi lượt xuất báo cáo được ghi nhận.
@row Dòng cơ bản
Người dùng mở trang chi tiết khu vực và chọn thẻ "Lịch sử biến động". Hệ thống kiểm tra quyền xem nhật ký khu vực. Hệ thống lấy các bản ghi nhật ký của khu vực từ khi khởi tạo. Hệ thống hiển thị dòng thời gian 10 sự kiện mỗi trang, sự kiện mới nhất trước. Mỗi sự kiện gồm: thời điểm (năm-tháng-ngày giờ:phút:giây); người thực hiện (mã nhân viên, họ tên); hành động: Tạo mới, Cập nhật, Đổi phân cấp, Tạm ngưng, Kích hoạt lại, Gán dịch vụ, Phân công nhân sự; trạng thái trước và sau, nếu hành động đổi trạng thái; chi tiết thay đổi, mỗi trường một dòng dạng giá trị cũ → giá trị mới; lý do thực hiện. Hệ thống hiển thị giá trị đúng như đã ghi lúc phát sinh, không thay bằng dữ liệu hiện hành của khu vực (ARE-08, ARE-11). Người dùng chọn một sự kiện để xem đầy đủ chi tiết thay đổi. Người dùng chọn "Xuất báo cáo" và chọn định dạng .xlsx hoặc .pdf. Hệ thống tạo báo cáo theo điều kiện lọc đang áp dụng, ghi mã khu vực, người xuất và thời điểm xuất, ghi nhận lượt xuất và tải tập tin về. Use Case kết thúc.
@row Dòng thay thế
**A1 — Lọc nhật ký (bước 4)** Người dùng lọc theo khoảng thời gian, người thực hiện và loại hành động. Các điều kiện có thể kết hợp. Nếu từ ngày sau đến ngày, hệ thống báo lỗi và chưa áp dụng điều kiện thời gian. Hệ thống cập nhật danh sách, trở về trang đầu và cho phép xóa bộ lọc. **A2 — Không có kết quả theo bộ lọc (A1)** Hệ thống thông báo "Không có sự kiện đáp ứng điều kiện lọc" và cho phép xóa bộ lọc. **A3 — Bản ghi thiếu giá trị trước thay đổi (bước 4)** Với bản ghi cũ không lưu giá trị trước, hệ thống ghi "Không có dữ liệu trước thay đổi" thay vì để trống hoặc suy ra từ dữ liệu hiện hành. **A4 — Sự kiện của khu vực cha ảnh hưởng khu vực này (bước 4)** Khi khu vực bị tạm ngưng hoặc đổi đường dẫn do khu vực cha, sự kiện ghi rõ "Theo khu vực cha <mã>".
@row Dòng ngoại lệ
**E1 — Không có quyền xem nhật ký (bước 2)** Thẻ "Lịch sử biến động" không hiển thị với người dùng khác. Nếu mở bằng đường dẫn trực tiếp, hệ thống thông báo "Bạn không có quyền xem lịch sử biến động" và không trả về dữ liệu. **E2 — Khu vực không tồn tại (bước 2)** Hệ thống thông báo không tìm thấy khu vực. **E3 — Không thể tải nhật ký (bước 3)** Thẻ thông báo lỗi, giữ điều kiện lọc và cho phép tải lại; không hiển thị danh sách trống. **E4 — Yêu cầu sửa hoặc xóa nhật ký** Hệ thống không cung cấp chức năng sửa hoặc xóa; mọi yêu cầu sửa, xóa bản ghi nhật ký bị từ chối ở tầng dữ liệu (ARE-11). **E5 — Không thể xuất báo cáo (bước 8)** Hệ thống thông báo xuất thất bại, không tạo tập tin dở dang và cho phép thử lại.
