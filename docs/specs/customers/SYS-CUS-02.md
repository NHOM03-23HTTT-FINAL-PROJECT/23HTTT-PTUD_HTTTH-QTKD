# SYS-CUS-02 – Cập nhật thông tin khách hàng

## Tác nhân

Nhân viên Kinh doanh; Trưởng phòng Kinh doanh (người có thêm quyền thay đổi mã số thuế).

## Mục tiêu

Cập nhật thông tin khách hàng, bảo toàn thông tin định danh và truy vết được thay đổi.

## Kích hoạt

Nhân viên chọn Chỉnh sửa thông tin từ trang chi tiết hồ sơ khách hàng theo SYS-CUS-06.

## Tiền điều kiện

Nhân viên đã đăng nhập. Hồ sơ khách hàng đã tồn tại và nhân viên có quyền xem hồ sơ.

## Hậu điều kiện

**Khi lưu thành công,** thông tin khách hàng được cập nhật và phiên bản hồ sơ tăng. Lịch sử ghi nhận trường thay đổi, giá trị trước và sau, lý do hoặc căn cứ, người thực hiện và thời điểm cập nhật. Mã khách hàng, mã số thuế, trạng thái và nhân viên phụ trách được giữ nguyên. Hợp đồng, bảng giá và bảng thanh toán đã chốt tiếp tục sử dụng thông tin đã lưu trên từng hồ sơ. **Khi lưu thất bại,** hệ thống hoàn tác các thay đổi của lần lưu đó.

## Dòng cơ bản

Nhân viên mở chi tiết khách hàng và chọn Chỉnh sửa thông tin. Hệ thống nhận mã khách hàng của hồ sơ đang mở từ SYS-CUS-06. Hệ thống kiểm tra quyền trên hồ sơ. Nhân viên có quyền cập nhật thông tin hoặc quyền riêng thay đổi mã số thuế trên hồ sơ này được mở giao diện Chỉnh sửa thông tin. Hệ thống ghi nhận phiên bản hồ sơ đang mở và hiển thị các nhóm thông tin sau. **Thông tin doanh nghiệp** gồm tên khách hàng, mã số thuế, địa chỉ và người đại diện. **Thông tin liên hệ** gồm người liên hệ chính, chức vụ, số điện thoại và email. **Thông tin hợp tác** gồm nhóm khách hàng và nhóm dịch vụ quan tâm. **Thông tin quản lý** gồm mã khách hàng, trạng thái và nhân viên phụ trách. Mã khách hàng, mã số thuế, trạng thái và nhân viên phụ trách hiển thị ở chế độ chỉ đọc. Quyền cập nhật thông tin cho phép sửa và lưu các trường còn lại. Quyền riêng thay đổi mã số thuế cho phép mở thao tác Thay đổi mã số thuế tại ô mã số thuế. Nếu nhân viên chỉ có quyền này, toàn bộ trường trên biểu mẫu cập nhật hiển thị ở chế độ chỉ đọc. Nhân viên chọn thao tác cần thực hiện. Nếu cập nhật thông tin, nhân viên sửa các trường được phép và nhập lý do hoặc căn cứ thay đổi. Nếu cần đổi mã số thuế, xử lý theo A3.1. Nhân viên kiểm tra nội dung và chọn Lưu thay đổi. Hệ thống kiểm tra lại quyền cập nhật trên hồ sơ, các trường bắt buộc, định dạng dữ liệu, lý do hoặc căn cứ thay đổi và điều kiện có ít nhất một phương thức liên hệ hợp lệ. Hệ thống đối chiếu phiên bản đang sửa với phiên bản mới nhất để tránh ghi đè. Khi dữ liệu hợp lệ và có thay đổi thực tế, hệ thống lưu thông tin mới, tăng phiên bản và ghi lịch sử trong cùng một lần lưu. Hệ thống thông báo thành công và hiển thị thông tin khách hàng mới nhất.

## Dòng thay thế

**A2.1 – Nhân viên thiếu quyền mở giao diện chỉnh sửa.** Nếu hồ sơ ngoài phạm vi truy cập hoặc nhân viên thiếu cả hai quyền cần thiết, hệ thống từ chối mở giao diện và kết thúc use case.

**A2.2 – Khách hàng đang Tạm ngưng.** Hệ thống vẫn cho phép cập nhật thông tin theo quyền trên hồ sơ. Khách hàng vẫn ở trạng thái Tạm ngưng và tiếp tục chịu hạn chế phát sinh giao dịch dịch vụ mới.

**A3.1 – Nhân viên cần thay đổi mã số thuế.** Nhân viên chọn Thay đổi mã số thuế trên giao diện chỉnh sửa. Hệ thống chuyển mã khách hàng của hồ sơ đang mở sang SYS-CUS-07 để xử lý theo quyền riêng.

**A3.2 – Nhân viên cần thay đổi trạng thái khách hàng.** Trường trạng thái hiển thị ở chế độ chỉ đọc. Thao tác tạm ngưng được xử lý theo SYS-CUS-03, thao tác kích hoạt lại được xử lý theo SYS-CUS-04, theo quyền tương ứng.

**A3.3 – Nhân viên cần thay đổi người phụ trách.** Trường nhân viên phụ trách hiển thị ở chế độ chỉ đọc. Đề nghị chuyển người phụ trách được xử lý theo quy trình phân công nếu đã triển khai.

**A3.4 – Nhân viên bổ sung thông tin còn thiếu.** Nhân viên điền người liên hệ chính, chức vụ, nhóm khách hàng hoặc nhóm dịch vụ quan tâm vào các trường tương ứng và tiếp tục từ bước 4.

**A3.5 – Nhân viên hủy chỉnh sửa.** Nhân viên chọn Hủy trước khi lưu. Nếu có dữ liệu đã nhập, hệ thống yêu cầu xác nhận. Khi nhân viên xác nhận hủy, hệ thống đóng biểu mẫu và hiển thị thông tin đã lưu.

**A5.2 – Không còn phương thức liên hệ hợp lệ.** Hệ thống từ chối lưu và yêu cầu nhân viên bổ sung ít nhất một số điện thoại hoặc email hợp lệ tại bước 3.

**A5.3 – Hồ sơ đã được cập nhật trong lúc chỉnh sửa.** Hệ thống phát hiện phiên bản không còn khớp và từ chối ghi đè. Nhân viên tải lại từ bước 2 và đối chiếu dữ liệu mới trước khi tiếp tục.

**A5.4 – Yêu cầu chứa trường không được phép thay đổi.** Hệ thống từ chối lưu nếu yêu cầu cập nhật chứa thay đổi đối với mã khách hàng, mã số thuế, trạng thái hoặc nhân viên phụ trách.

**A5.5 – Nhân viên mất quyền cập nhật.** Nếu quyền đã bị thu hồi hoặc hồ sơ ra ngoài phạm vi được giao, hệ thống từ chối lưu, thông báo về quyền truy cập và kết thúc use case.

**A6.1 – Không có thay đổi thực tế.** Hệ thống thông báo chưa có nội dung cần cập nhật. Phiên bản và lịch sử hiện tại được giữ nguyên.

## Dòng ngoại lệ

**E2.1 – Hết phiên khi mở biểu mẫu.** Hệ thống yêu cầu đăng nhập lại. Sau khi đăng nhập, nhân viên mở lại hồ sơ từ bước 1.

**E2.2 – Lỗi tải biểu mẫu.** Hệ thống thông báo và cho thử lại từ bước 2.

**E5.1 – Hết phiên khi lưu.** Hệ thống dừng lần lưu và yêu cầu đăng nhập lại. Nhân viên mở lại hồ sơ từ bước 1.

**E5.2 – Thiếu thông tin bắt buộc hoặc sai định dạng.** Hệ thống chỉ rõ trường bị bỏ trống, chỉ chứa khoảng trắng hoặc có định dạng sai. Tên khách hàng, địa chỉ, người đại diện và lý do hoặc căn cứ thay đổi là thông tin bắt buộc. Số điện thoại và email phải đúng định dạng nếu được nhập. Hệ thống giữ dữ liệu trên biểu mẫu để nhân viên sửa tại bước 3.

**E6 – Lỗi ghi dữ liệu hoặc lịch sử thay đổi.** Hệ thống hoàn tác lần ghi, thông báo lỗi và giữ dữ liệu trên biểu mẫu để nhân viên thử lại từ bước 4.

**E7 – Mất kết nối trước khi nhận kết quả lưu.** Khi kết nối được khôi phục, hệ thống tra kết quả của lần gửi trước. Nếu đã lưu, hệ thống hiển thị kết quả ở bước 7. Nếu xác nhận chưa lưu, nhân viên có thể gửi lại từ bước 4 và hệ thống kiểm tra lại phiên bản tại bước 5.
