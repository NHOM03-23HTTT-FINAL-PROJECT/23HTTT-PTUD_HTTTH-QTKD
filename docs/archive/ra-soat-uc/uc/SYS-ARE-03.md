@title SYS-ARE-03 – Cập nhật thông tin và quy chuẩn kỹ thuật khu vực
@row Tên UC
3 Cập nhật thông tin và quy chuẩn kỹ thuật khu vực
@row Use case ID
SYS-ARE-03
@row Mô tả
Cho phép Trưởng phòng Khai thác hoặc Nhân viên Khai thác được giao quyền cập nhật tên gọi, loại mặt bằng, tọa độ, diện tích, sức chứa và mô tả quy chuẩn kỹ thuật của khu vực, và đổi Mã khu vực khi khu vực chưa phát sinh tham chiếu. Hệ thống tự động khóa Mã khu vực nếu đã phát sinh dữ liệu liên kết, bảo vệ dữ liệu snapshot lịch sử trên các hợp đồng/bảng giá đã duyệt và ghi nhật ký kèm lý do cập nhật.
@row Actor
Trưởng phòng Khai thác; Nhân viên Khai thác (chỉ khu vực được phân công và phân khu bên dưới)
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn "Cập nhật thông tin" tại màn hình chi tiết khu vực (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập, có quyền cập nhật khu vực và được phép xem khu vực đó.
@row Hậu điều kiện
**Thành công:** Thông tin khu vực được cập nhật mới vào CSDL; giữ nguyên thông tin định danh snapshot trong các bảng giá, hợp đồng và phiếu sản lượng đã lập trước đó; ghi Audit log người thực hiện, thời điểm và lý do cập nhật; phiên bản hồ sơ tăng thêm 1. **Thất bại:** Dữ liệu hồ sơ khu vực được giữ nguyên không thay đổi.
@row Luồng cơ bản
Người dùng mở màn hình "Chỉnh sửa khu vực".
Hệ thống kiểm tra tham chiếu trong bảng giá, hợp đồng, kỳ sản lượng. Có tham chiếu thì khóa trường Mã khu vực; chưa có thì cho sửa mã.
Người dùng sửa Mã (khi được phép), Tên, Loại mặt bằng, Tọa độ GPS, Diện tích, Sức chứa, Mô tả quy chuẩn và nhập Lý do cập nhật (bắt buộc, tối đa 500 ký tự). Hệ thống liệt kê các thay đổi chưa lưu.
Người dùng chọn "Lưu thay đổi".
Hệ thống kiểm tra dữ liệu bắt buộc, số lớn hơn 0, phiên bản hồ sơ, tên không trùng trong cùng khu vực cha; khi đổi mã thì mã mới đúng định dạng, chưa tồn tại và khu vực chưa có tham chiếu.
Hệ thống lưu, tăng phiên bản, cập nhật đường dẫn của khu vực và phân khu con nếu đổi mã, ghi nhật ký giá trị trước/sau kèm lý do. Thông tin đã lưu trên bảng giá, hợp đồng, sản lượng cũ không đổi.
Hệ thống quay về chi tiết khu vực và hiển thị các thay đổi vừa lưu.
@row Luồng thay thế
**A3 (Đổi khu vực cấp cha):** Thực hiện tại chi tiết khu vực theo SYS-ARE-06.
**A5 (Hủy):** Người dùng chọn "Hủy". Nếu có thay đổi, hệ thống hỏi "Hủy chỉnh sửa khu vực?" với "Tiếp tục chỉnh sửa" hoặc "Hủy chỉnh sửa". Dữ liệu khu vực không đổi.
@row Luồng ngoại lệ
**Thiếu hoặc sai dữ liệu:** Hệ thống báo số trường cần kiểm tra, gồm "Vui lòng nhập lý do cập nhật."
**Không có thay đổi:** Hệ thống báo "Chưa có thay đổi nào để lưu" và không tạo phiên bản mới.
**Trùng Tên trong cùng khu vực cha:** Hệ thống cảnh báo kèm liên kết xem khu vực đang giữ tên.
**Mã đã có tham chiếu:** Hệ thống từ chối đổi mã và nêu số tham chiếu.
**Trùng Mã khu vực:** Hệ thống yêu cầu nhập mã khác hoặc giữ mã cũ.
**Người khác đã cập nhật:** Hệ thống báo xung đột, cho "Xem đối chiếu và tải lại trang"; thay đổi của người dùng chưa được lưu.
**Không còn quyền hoặc không lưu được:** Hệ thống thông báo và giữ dữ liệu trên biểu mẫu.
