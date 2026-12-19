@title SYS-ARE-11 – Tra cứu bảng giá dịch vụ áp dụng theo khu vực
@note US-ARE-14
@note Tra cứu bảng giá dịch vụ áp dụng theo khu vực
@row Tên Use Case (SYS-ARE-11)
11. Tra cứu bảng giá dịch vụ áp dụng theo khu vực
@row Tác nhân
Nhân viên Kinh doanh; Trưởng phòng Kinh doanh; Trưởng phòng Kế toán; Ban Giám đốc (người được cấp quyền xem bảng giá).
@row Mục tiêu
Tra cứu bảng giá dịch vụ áp dụng tại một khu vực để biết đơn giá hiện hành, phục vụ lập bảng giá hoặc kiểm tra tính cước. (US-ARE-14 – Tra cứu bảng giá dịch vụ áp dụng theo khu vực)
@row Kích hoạt
Người dùng mở tab "Bảng giá" trên trang chi tiết khu vực.
@row Tiền điều kiện
Người dùng đã đăng nhập, được xem khu vực và có quyền xem bảng giá.
@row Hậu điều kiện
Hệ thống chỉ trả về bảng giá thuộc phạm vi được phép xem. Không làm thay đổi bảng giá, hợp đồng hoặc khu vực.
@row Dòng cơ bản
Người dùng mở trang chi tiết khu vực và chọn tab "Bảng giá".
Hệ thống lấy các bảng giá người dùng được xem theo phạm vi của phân hệ Bảng giá.
Hệ thống lọc các dòng giá gắn với khu vực, và các dòng giá không gắn khu vực nhưng dịch vụ đang được hợp đồng tương ứng thực hiện tại khu vực.
Hệ thống hiển thị mỗi dòng giá gồm: mã bảng giá, khách hàng, dịch vụ áp dụng, đơn giá, đơn vị tính, ngày bắt đầu, ngày kết thúc, trạng thái. Dòng đang áp dụng xếp lên đầu, sau đó theo ngày bắt đầu mới nhất.
Người dùng chọn mã bảng giá để mở chi tiết bảng giá.
@row Dòng thay thế
**A1 (Lọc):** Người dùng lọc theo khách hàng, dịch vụ, trạng thái.
**A2 (Không có bảng giá):** Hệ thống báo "Chưa có bảng giá nào áp dụng tại khu vực này."
**A3 (Không khớp bộ lọc):** Hệ thống báo "Không có dòng giá phù hợp bộ lọc."
@row Dòng ngoại lệ
**Không có quyền xem giá:** Tab "Bảng giá" không hiển thị; mở bằng đường dẫn thì hệ thống báo chưa được cấp quyền.
**Lỗi tải:** Tab báo lỗi và cho thử lại.
