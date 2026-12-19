@title SYS-CUS-08 – Bổ sung người liên hệ của khách hàng
@note nguồn từ us-cus-12, UI nhập vô sys-cus-02: chỉnh sửa thông tin
@row Tên Use Case (SYS-CUS-08)
8. Bổ sung người liên hệ của khách hàng
@row Tác nhân
Nhân viên Kinh doanh được giao quản lý thông tin liên hệ của khách hàng.
@row Mục tiêu
Ghi nhận người liên hệ theo vai trò công việc để các bộ phận biết cần liên hệ ai về vận hành, hồ sơ hoặc thanh toán.
@row Kích hoạt
Khách hàng cung cấp người liên hệ mới và nhân viên chọn “Thêm người liên hệ” trong hồ sơ khách hàng.
@row Tiền điều kiện
Nhân viên đã đăng nhập. Hồ sơ khách hàng đã tồn tại và thuộc phạm vi được giao.
@row Hậu điều kiện
Khi lưu thành công, người liên hệ xuất hiện trong danh sách hiện hành của khách hàng. Lịch sử ghi người thực hiện, thời điểm và nội dung bổ sung. Nếu nhân viên chọn người mới làm liên hệ chính, việc xác nhận và ghi lịch sử thực hiện theo SYS-CUS-11.
@row Dòng cơ bản
Nhân viên mở hồ sơ khách hàng và vào danh sách người liên hệ hiện hành. Hệ thống kiểm tra quyền quản lý người liên hệ trên hồ sơ và hiển thị nút “Thêm người liên hệ” khi nhân viên có quyền. Nhân viên chọn “Thêm người liên hệ”. Hệ thống mở biểu mẫu bổ sung người liên hệ. Nhân viên nhập họ tên, chức vụ, vai trò công việc, email và số điện thoại theo thông tin khách hàng cung cấp. Nhân viên chọn “Lưu”. Hệ thống kiểm tra lại quyền, hồ sơ và tính hợp lệ của thông tin. Hệ thống đối chiếu email, số điện thoại với danh sách người liên hệ hiện hành. Hệ thống lưu người liên hệ và lịch sử bổ sung trong cùng một lần ghi nhận. Hệ thống hiển thị người mới trong danh sách của khách hàng.
@row Dòng thay thế
**A1 – Nhận ra người liên hệ đã có** Nhân viên mở bản ghi hiện có để cập nhật theo SYS-CUS-09. Kết thúc thao tác bổ sung.
**A2 – Thiếu quyền quản lý người liên hệ** Hệ thống ẩn nút “Thêm người liên hệ” và kết thúc use case.
**A5 – Đặt người mới làm liên hệ chính** Nhân viên xác nhận theo A3 của SYS-CUS-11 rồi tiếp tục bước 6. Ở bước 8, hệ thống lưu người mới, lựa chọn liên hệ chính và lịch sử liên quan trong cùng một lần ghi nhận. Nếu nhân viên bỏ chọn làm liên hệ chính, vẫn có thể lưu người mới từ bước 6.
**A6 – Hủy trước khi lưu** Nhân viên chọn “Hủy”. Hệ thống đóng biểu mẫu, hiển thị lại danh sách đã lưu và kết thúc use case.
**A7.1 – Nhân viên không còn quyền hoặc hồ sơ không còn hợp lệ** Hệ thống từ chối lưu nếu quyền đã bị thu hồi, hồ sơ không còn tồn tại hoặc hồ sơ đã nằm ngoài phạm vi được giao. Hệ thống thông báo nguyên nhân và kết thúc use case.
**A7.2 – Thông tin người liên hệ cần xác minh** Hệ thống giữ dữ liệu đã nhập. Nhân viên xác minh lại thông tin với khách hàng rồi quay lại bước 5. **A7.3.1 – Email hoặc số điện thoại trùng** Hệ thống hiển thị các bản ghi trùng trong hồ sơ. Nếu là cùng một người, nhân viên mở bản ghi hiện có theo SYS-CUS-09 và kết thúc use case. **A7.3.2**
Nếu xác nhận là những người khác nhau dùng chung thông tin liên lạc, hệ thống tiếp tục bước 8. Nếu chưa xác định được, nhân viên xác minh lại và quay về bước 5. **A8. – Người liên hệ chính thay đổi sau khi đã đối chiếu** Nếu lần lưu có kèm lựa chọn liên hệ chính, hệ thống dừng lần ghi, giữ dữ liệu đã nhập và yêu cầu đối chiếu lại theo A5.
@row Dòng ngoại lệ
**E7.1 – Phiên đăng nhập hết hạn** Hệ thống từ chối lưu và yêu cầu nhân viên đăng nhập lại. Sau khi đăng nhập, nhân viên bắt đầu lại từ bước 1.
**E7.2 – Bỏ trống trường bắt buộc hoặc sai định dạng thông tin liên lạc** Hệ thống chỉ rõ trường bắt buộc còn trống hoặc email, số điện thoại đã nhập sai định dạng. Hệ thống giữ dữ liệu đã nhập và yêu cầu nhân viên quay lại bước 5 để sửa.
**E8 – Lỗi lưu người liên hệ hoặc lịch sử** Hệ thống hoàn tác toàn bộ lần ghi, thông báo lỗi và giữ dữ liệu trên biểu mẫu. Nhân viên có thể thử lại từ bước 6.
**E9 – Mất kết nối trước khi nhận kết quả** Khi kết nối khôi phục, hệ thống tra lại kết quả của yêu cầu đã gửi. Nếu đã lưu, hệ thống hiển thị kết quả ở bước 9. Chỉ cho gửi lại từ bước 6 khi xác nhận lần trước chưa được ghi nhận.
