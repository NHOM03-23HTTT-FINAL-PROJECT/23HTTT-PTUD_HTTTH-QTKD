@title SYS-CUS-05 – Tìm khách hàng phục vụ công việc Kinh doanh
@row Tên Use Case (SYS-CUS-05)
5. Tìm khách hàng phục vụ công việc Kinh doanh
@row Tác nhân
Nhân viên Kinh doanh được giao quyền tra cứu khách hàng.
@row Mục tiêu
Xác định đúng khách hàng theo mã, tên, mã số thuế và trạng thái trong phạm vi được phép. Việc tra cứu không tạo, sửa hoặc đổi trạng thái khách hàng.
@row Kích hoạt
Nhân viên mở danh mục Quản lý khách hàng hoặc nhập tiêu chí tìm kiếm.
@row Tiền điều kiện
Nhân viên đã đăng nhập và có quyền xem danh sách khách hàng.
@row Hậu điều kiện
**Thành công**: Nhân viên nhận được danh sách khách hàng phù hợp tiêu chí tìm kiếm, có phân trang và chỉ gồm bản ghi trong phạm vi quyền; nếu chọn một khách hàng thì được chuyển sang SYS-CUS-06. Dữ liệu và trạng thái khách hàng không thay đổi.
**Thất bại:** Hệ thống không trả dữ liệu hoặc số lượng khách hàng ngoài quyền, thông báo rõ nguyên nhân (không có quyền, tham số không hợp lệ hoặc lỗi tải dữ liệu). Dữ liệu khách hàng không thay đổi.
@row Dòng cơ bản
Nhân viên mở danh mục Quản lý khách hàng. Hệ thống kiểm tra quyền và hiển thị danh sách mặc định khách hàng Hoạt động trong phạm vi được phép. Nhân viên nhập mã, tên hoặc mã số thuế và chọn bộ lọc trạng thái cần tìm. Hệ thống chuẩn hóa từ khóa, áp dụng đồng thời bộ lọc và phạm vi quyền, sau đó thực hiện tìm kiếm có phân trang. Hệ thống hiển thị mã khách hàng, tên, mã số thuế, trạng thái, số kết quả trong phạm vi quyền và các điều khiển chuyển trang. Nhân viên đối chiếu thông tin nhận diện và chọn một khách hàng cần xem. Hệ thống chuyển sang SYS-CUS-06 và kiểm tra quyền xem hồ sơ được chọn trước khi mở chi tiết.
@row Dòng thay thế
A3.1: Không nhập từ khóa. Hệ thống hiển thị danh sách theo trạng thái và phạm vi quyền hiện tại, không coi điều kiện tìm kiếm trống là lỗi. A3.2: Nhập một phần mã hoặc mã số thuế. Hệ thống vẫn tìm theo từ khóa, không áp dụng điều kiện đủ 10 hoặc 13 chữ số của biểu mẫu tạo. A3.3: Chọn Tạm ngưng hoặc cả hai trạng thái. Hệ thống trả khách phù hợp theo quyền. Có kết quả tra cứu không đồng nghĩa được phép phát sinh dịch vụ mới. A5.1: Không có kết quả phù hợp. Hệ thống hiển thị danh sách rỗng có thông báo rõ, cho phép sửa tiêu chí hoặc kết thúc việc tra cứu. A5.2: Nhân viên đổi trang, cách sắp xếp hoặc tiêu chí. Hệ thống giữ các điều kiện còn áp dụng, truy vấn lại và chỉ trả dữ liệu trong phạm vi quyền. A6: Danh sách đã đủ thông tin cần thiết. Nhân viên kết thúc tại danh sách, không bắt buộc mở chi tiết hoặc xem toàn bộ hồ sơ liên quan. A1: Người dùng chưa đăng nhập hoặc không có quyền tra cứu. Hệ thống từ chối trả danh sách, không để lộ bản ghi hoặc số lượng khách hàng ngoài quyền. A4.1: Bộ lọc hoặc tham số phân trang không hợp lệ. Hệ thống báo điều kiện cần sửa, không chạy truy vấn không giới hạn hoặc bỏ qua phạm vi quyền. A4.2: Lỗi tải dữ liệu. Hệ thống báo chưa truy xuất được và cho phép thử lại, không hiển thị thông báo không có khách hàng để thay cho lỗi.
