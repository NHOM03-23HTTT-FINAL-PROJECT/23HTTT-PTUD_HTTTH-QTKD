@title SYS-CUS-06 – Xem thông tin và hồ sơ khách hàng để chuẩn bị giao dịch
@row Tên Use Case (SYS-CUS-06)
6. Xem thông tin và hồ sơ khách hàng để chuẩn bị giao dịch
@row Tác nhân
Nhân viên Kinh doanh.
@row Mục tiêu
Xem thông tin khách hàng, đầu mối liên hệ và các hồ sơ cần thiết để chuẩn bị giao dịch.
@row Kích hoạt
Nhân viên chọn khách hàng từ kết quả tìm kiếm theo SYS-CUS-05 hoặc mở đường dẫn trực tiếp đến hồ sơ.
@row Tiền điều kiện
Nhân viên đã đăng nhập và có quyền tra cứu khách hàng.
@row Hậu điều kiện
**Nhân viên xem được** thông tin khách hàng và các hợp đồng, bảng giá, bảng thanh toán trong phạm vi quyền. Thông tin đã chốt hiển thị theo bản lưu của từng hồ sơ. Hệ thống chỉ đọc dữ liệu trong quá trình tra cứu. **Nếu hồ sơ hoặc nhóm hồ sơ không mở được,** hệ thống thông báo tình trạng và chỉ hiển thị dữ liệu thuộc phạm vi được phép.
@row Dòng cơ bản
Nhân viên chọn khách hàng từ danh sách hoặc mở đường dẫn trực tiếp có mã khách hàng. Hệ thống kiểm tra hồ sơ có tồn tại và nhân viên có quyền xem đúng hồ sơ được yêu cầu. Hệ thống hiển thị thông tin nhận diện, người đại diện, đầu mối liên hệ, trạng thái hợp tác và thông tin tạo, cập nhật theo quyền. Nếu nhân viên có quyền cập nhật thông tin hoặc quyền riêng thay đổi mã số thuế trên hồ sơ này, hệ thống hiển thị nút Chỉnh sửa thông tin. Khi nhân viên chọn nút, xử lý theo A3.3. Nhân viên chọn xem hợp đồng, bảng giá hoặc bảng thanh toán và xác định thời điểm hoặc kỳ cần đối chiếu. Hệ thống kiểm tra quyền xem từng loại hồ sơ và quan hệ của hồ sơ với khách hàng hoặc hợp đồng của khách hàng, sau đó truy xuất dữ liệu phù hợp. Hệ thống hiển thị danh sách hồ sơ được phép xem cùng mã, thời gian áp dụng, kỳ và trạng thái tương ứng. Nhân viên chọn một hồ sơ để xem chi tiết. Hệ thống kiểm tra lại quyền xem và quan hệ với khách hàng trước khi hiển thị nội dung. Thông tin đã chốt hiển thị theo bản lưu của hồ sơ đó. Nhân viên sử dụng kết quả để chuẩn bị công việc hoặc quay lại danh sách khách hàng.
@row Dòng thay thế
A2 – Khách hàng không tồn tại hoặc ngoài quyền truy cập. Hệ thống từ chối mở hồ sơ, thông báo tình trạng và cho nhân viên quay lại danh sách.
A3.1 – Khách hàng đang Tạm ngưng. Hệ thống vẫn hiển thị thông tin theo quyền và ghi rõ trạng thái Tạm ngưng. Hạn chế phát sinh giao dịch mới tiếp tục được áp dụng.
A3.2 – Thông tin tổng quát đã đủ. Nhân viên kết thúc sau bước 3.
A3.3 – Nhân viên chọn Chỉnh sửa thông tin. Hệ thống chuyển mã khách hàng đang xem sang SYS-CUS-02 để mở giao diện chỉnh sửa. Việc kiểm tra quyền theo thao tác được thực hiện tại SYS-CUS-02.
A5.1 – Không có hồ sơ phù hợp trong phạm vi được xem. Hệ thống hiển thị kết quả trống và cho nhân viên điều chỉnh điều kiện tra cứu tại bước 4.
A5.2 – Nhân viên cần xem giá kỳ trước. Hệ thống đối chiếu thời điểm, phạm vi dịch vụ và phiên bản đã áp dụng. Kết quả ghi rõ đây là giá lịch sử.
A5.3 – Chưa có giá phù hợp hoặc nhiều bảng giá trùng hiệu lực và phạm vi. Hệ thống hiển thị tình trạng cần làm rõ để nhân viên đối chiếu.
A5.4 – Bảng giá gắn với hợp đồng. Hệ thống kiểm tra hợp đồng có thuộc khách hàng và bảng giá có đúng phạm vi áp dụng trước khi đưa vào kết quả.
A8.1 – Thông tin trên bảng thanh toán khác thông tin khách hàng hiện tại. Hệ thống hiển thị thông tin đã lưu trên bảng thanh toán và ghi rõ nguồn dữ liệu để nhân viên đối chiếu.
A8.2 – Nhân viên phát hiện sai lệch trên bảng thanh toán. Nhân viên ghi nhận mã hồ sơ và nội dung sai lệch rồi chuyển Kế toán theo quy trình phối hợp. Màn hình tra cứu chỉ hiển thị dữ liệu.
A8.3 – Hồ sơ liên quan sai khách hàng hoặc ngoài quyền xem. Hệ thống từ chối mở chi tiết, kể cả khi nhân viên truy cập bằng đường dẫn trực tiếp.
A8.4 – Quyền hoặc quan hệ hồ sơ thay đổi trước khi mở chi tiết. Hệ thống kiểm tra dữ liệu mới nhất. Nếu hồ sơ còn thuộc phạm vi được xem, tiếp tục bước 8. Nếu không, xử lý theo A8.3.
@row Dòng ngoại lệ
E2 – Hết phiên khi mở hồ sơ khách hàng. Hệ thống yêu cầu đăng nhập lại. Sau khi đăng nhập, nhân viên quay lại bước 1 để kiểm tra lại quyền trên hồ sơ.
E3 – Lỗi tải thông tin khách hàng. Hệ thống thông báo lỗi và cho thử lại từ bước 2.
E5.1 – Hết phiên khi tải nhóm hồ sơ. Hệ thống dừng tải và xử lý đăng nhập lại theo E2.
E5.2 – Lỗi tải một nhóm hồ sơ. Hệ thống báo lỗi tại nhóm đó, tiếp tục hiển thị các phần đã tải hợp lệ và cho thử lại từ bước 5.
E8.1 – Hết phiên khi mở chi tiết hồ sơ liên quan. Hệ thống dừng mở và xử lý đăng nhập lại theo E2.
E8.2 – Lỗi tải chi tiết hồ sơ liên quan. Hệ thống thông báo lỗi và cho thử lại từ bước 8.
