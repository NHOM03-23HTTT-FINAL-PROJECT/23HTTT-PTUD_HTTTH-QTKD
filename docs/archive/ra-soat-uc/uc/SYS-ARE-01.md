@title SYS-ARE-01 – Tạo mới khu vực khai thác
@note 1 hợp đồng có nhiều dịch vụ, 1 dịch vụ có nhiều khu vực
@row Tên UC
1.Tạo mới khu vực khai thác
@row Use case ID
SYS-ARE-01
@row Mô tả
Cho phép Trưởng phòng Khai thác hoặc Nhân viên Khai thác được phân quyền khai báo một khu vực mặt bằng/bến bãi mới vào hệ thống với đầy đủ thông số kỹ thuật (mã, tên, loại mặt bằng, tọa độ, diện tích, sức chứa thiết kế). Hệ thống kiểm tra tính duy nhất của mã hiệu, kiểm tra tính hợp lệ dữ liệu, khởi tạo trạng thái Hoạt động và tự động ghi nhật ký truy vết.
@row Actor
Trưởng phòng Khai thác (người được cấp quyền tạo khu vực)
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn menu "Tạo khu vực" hoặc nút "Thêm mới khu vực" tại màn hình tra cứu khu vực.
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền tạo khu vực.
@row Hậu điều kiện
**Thành công:** Hồ sơ khu vực mới được lưu vào CSDL với trạng thái mặc định là Hoạt động; mã khu vực duy nhất được xác lập; hệ thống tự động ghi nhận nhật ký (Audit log) lưu người tạo, thời điểm và các thông số ban đầu. **Thất bại:** Không có bản ghi mới nào được lưu vào CSDL, giữ nguyên hiện trạng danh mục.
@row Luồng cơ bản
Người dùng mở màn hình "Tạo khu vực khai thác".
Hệ thống hiển thị biểu mẫu: Mã khu vực, Tên khu vực, Loại mặt bằng (Cảng, Cầu bến, Bãi CY, Kho CFS, Kho lạnh, Bãi phụ), Khu vực cấp cha, Tọa độ GPS (nhập tay hoặc chọn trên bản đồ), Diện tích mặt bằng (m²), Sức chứa thiết kế (TEU), Mô tả quy chuẩn kỹ thuật. Dữ liệu đang nhập được tự lưu nháp.
Người dùng nhập thông tin; có thể để trống Mã khu vực (A4) và chọn khu vực cấp cha (SYS-ARE-02).
Người dùng chọn "Lưu hồ sơ".
Hệ thống kiểm tra: bắt buộc Tên (tối đa 150 ký tự) và Loại mặt bằng; Mã nếu nhập (tối đa 30 ký tự) chỉ gồm chữ, chữ số, dấu gạch ngang và được đổi thành chữ in hoa; Diện tích và Sức chứa phải là số lớn hơn 0.
Hệ thống kiểm tra Mã khu vực duy nhất, Tên không trùng trong cùng khu vực cấp cha, khu vực cấp cha còn tồn tại và ở Cấp 1 hoặc Cấp 2.
Hệ thống lưu khu vực với trạng thái Hoạt động, phiên bản 1, tính Cấp và Đường dẫn phân cấp, ghi nhật ký và xóa bản nháp.
Hệ thống chuyển đến màn hình chi tiết khu vực vừa tạo (SYS-ARE-05) và thông báo tạo thành công.
@row Luồng thay thế
**A3 (Hủy):** Người dùng chọn "Hủy". Nếu đã nhập dữ liệu, hệ thống hỏi "Hủy tạo khu vực?" với hai lựa chọn "Tiếp tục nhập" và "Hủy tạo khu vực". Không tạo hồ sơ; bản nháp đã tự lưu được giữ để tiếp tục lần sau.
**A4 (Tự cấp mã):** Người dùng để trống Mã khu vực, hệ thống cấp mã dạng KV- kèm 6 ký tự.
@row Luồng ngoại lệ
**Thiếu thông tin hoặc sai định dạng:** Hệ thống báo số trường cần kiểm tra, đánh dấu từng trường; người dùng sửa và lưu lại.
**Để trống Diện tích hoặc Sức chứa:** Máy chủ từ chối và hồ sơ không được tạo; người dùng nhập giá trị lớn hơn 0 rồi lưu lại.
**Trùng Tên trong cùng khu vực cha:** Hệ thống báo "Tên khu vực đã tồn tại trong cùng khu vực trực thuộc" kèm liên kết xem khu vực đang giữ tên.
**Trùng Mã khu vực:** Hệ thống báo "Mã khu vực đã tồn tại trên toàn hệ thống" kèm liên kết xem khu vực đang giữ mã.
**Khu vực cấp cha không còn hợp lệ:** Hệ thống báo "Khu vực cấp cha không còn hợp lệ" và yêu cầu chọn lại.
**Không còn quyền:** Hệ thống báo "Không còn quyền tạo khu vực".
**Không lưu được:** Hệ thống báo "Không lưu được hồ sơ khu vực", giữ dữ liệu và cho "Kiểm tra kết quả và thử lại"; không tạo hồ sơ trùng.
