@title SYS-CTR-01 – Tạo hợp đồng
@note Nguồn: US-CTR-01 - Tạo hồ sơ hợp đồng
@row Tên Use Case (SYS-CTR-01)
1 .Tạo hợp đồng
@row Tác nhân
Nhân viên Kinh doanh.
@row Mục tiêu
Tạo và lưu hợp đồng Draft với thông tin khách hàng, điều khoản và nội dung hợp đồng, nhằm chuẩn bị cho quy trình phê duyệt. (US-CTR-01 - Tạo hồ sơ hợp đồng)
@row Kích hoạt
Người dùng chọn "Tạo hợp đồng".
@row Tiền điều kiện
Người dùng đã đăng nhập, là Nhân viên Kinh doanh có quyền tạo hợp đồng. Khách hàng cần chọn đang Hoạt động.
@row Hậu điều kiện
Thành công: tạo hồ sơ có mã duy nhất, trạng thái Nháp, người lập là người phụ trách. Thất bại: không tạo hồ sơ.
@row Dòng cơ bản
Người dùng chọn "Tạo hợp đồng".
Hệ thống hiển thị biểu mẫu: khách hàng, cách lập hợp đồng (theo mẫu hoặc dự thảo trống), thông tin hợp đồng, hạng mục dịch vụ, nội dung, tệp đính kèm. Dữ liệu đang nhập được tự lưu nháp biểu mẫu.
Người dùng chọn khách hàng đang Hoạt động; hệ thống hiển thị thông tin định danh và liên hệ của khách hàng.
Người dùng chọn mẫu hợp đồng; hệ thống điền nội dung từ mẫu.
Người dùng nhập tên hợp đồng, loại hợp đồng, ngày bắt đầu và kết thúc hiệu lực, giá trị hợp đồng (đã gồm thuế), điều khoản thanh toán, nội dung hợp đồng và từ 1 đến 100 hạng mục dịch vụ (số lượng ước tính không bắt buộc). Khu vực thực hiện của hạng mục gắn mặt bằng do Trưởng phòng Khai thác gán, Nhân viên Kinh doanh không chọn.
Người dùng có thể chọn tệp đính kèm (PDF, Word, Excel, ảnh; tối đa 20 MB mỗi tệp).
Người dùng chọn "Lưu nháp".
Hệ thống kiểm tra dữ liệu bắt buộc, khách hàng còn Hoạt động, dịch vụ hợp lệ và không trùng.
Hệ thống tạo hồ sơ, sinh mã, lưu thông tin khách hàng tại thời điểm lập, ghi lịch sử, tải tệp đã chọn lên.
Hệ thống mở chi tiết hợp đồng và thông báo "Tạo hợp đồng thành công".
@row Dòng thay thế
**A1 (Lập dự thảo trống):** Người dùng không dùng mẫu và tự nhập nội dung.
**A2 (Thêm bảng giá ngay):** Người dùng chọn "Thêm bảng giá"; hệ thống lưu nháp hợp đồng rồi mở biểu mẫu lập bảng giá cho hợp đồng.
**A3 (Rời biểu mẫu):** Hệ thống hỏi xác nhận "Rời biểu mẫu tạo hợp đồng?"; thông tin đã nhập được giữ trong bản nháp, chưa tạo hồ sơ; tệp đã chọn phải chọn lại.
@row Dòng ngoại lệ
**Không có quyền:** Hệ thống từ chối tạo hợp đồng.
**Khách hàng không còn Hoạt động:** Hệ thống báo lỗi, không tạo hồ sơ.
**Thiếu hoặc sai dữ liệu:** Hệ thống đánh dấu trường lỗi (ví dụ ngày kết thúc trước ngày bắt đầu), giữ dữ liệu đã nhập.
**Một số tệp không tải lên được:** Hồ sơ vẫn được tạo; hệ thống báo "Một số tệp chưa tải lên".
**Lưu không thành công hoặc mất kết nối:** Hệ thống báo lỗi và cho thử lại; yêu cầu gửi lặp không tạo hồ sơ trùng.
