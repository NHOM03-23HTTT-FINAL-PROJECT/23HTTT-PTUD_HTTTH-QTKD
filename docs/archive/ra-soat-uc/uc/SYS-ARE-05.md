@title SYS-ARE-05 – Xem hồ sơ chi tiết và thông tin liên kết của khu vực
@row Tên UC
5 Xem hồ sơ chi tiết và thông tin liên kết của khu vực
@row Use case ID
SYS-ARE-05
@row Mô tả
Hiển thị hồ sơ chi tiết của khu vực và các thông tin liên kết; nút tác vụ và tab hiển thị theo quyền.
@row Actor
Người dùng có quyền xem khu vực (Nhân viên Khai thác chỉ khu vực được phân công và phân khu bên dưới).
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn một khu vực từ màn hình tra cứu (SYS-ARE-04) hoặc liên kết từ màn hình khác.
@row Tiền điều kiện
Người dùng đã đăng nhập, có quyền xem khu vực; khu vực tồn tại và thuộc phạm vi được xem.
@row Hậu điều kiện
**Thành công:** Hiển thị hồ sơ và các tab được phép. **Thất bại:** Báo hồ sơ không tồn tại.
@row Luồng cơ bản
Người dùng mở một khu vực.
Hệ thống hiển thị tên, trạng thái (Hoạt động/Tạm ngưng) và cảnh báo nếu đang tạm ngưng.
Hệ thống hiển thị các tab theo quyền: Tổng quan; Phân khu; Dịch vụ; Nhân sự; Bảng giá (quyền xem giá); Hợp đồng (quyền xem hợp đồng hoặc Phòng Khai thác); Sản lượng (Phòng Khai thác, Kế toán, Ban Giám đốc); Lịch sử biến động (Trưởng phòng Khai thác, Ban Giám đốc).
Tab Tổng quan hiển thị thẻ tóm tắt, mã, loại, khu vực cấp cha, cấp, diện tích, sức chứa, tọa độ, quy chuẩn kỹ thuật, sơ đồ phân cấp, phiên bản, người tạo, ngày tạo.
Người dùng chuyển tab để xem thông tin liên kết.
Với người có quyền cập nhật, hệ thống hiển thị menu thao tác: Cập nhật thông tin (SYS-ARE-03), Điều chỉnh phân cấp (SYS-ARE-06).
Với Trưởng phòng Khai thác, menu có thêm: Phân công nhân sự (SYS-ARE-10), Gán dịch vụ (SYS-ARE-09), Tạm ngưng khu vực hoặc Mở lại hoạt động (SYS-ARE-07, SYS-ARE-08).
@row Luồng thay thế
**A2 (Xem phân khu con):** Tại tab Phân khu, người dùng chọn một phân khu để mở chi tiết.
**A3 (Xuất lý lịch):** Người dùng chọn "Xuất lý lịch", chọn mục cần xuất (định danh và thông số, sơ đồ phân cấp và phân khu con, dịch vụ, nhân sự, bảng giá đang hiệu lực, hợp đồng liên kết, lịch sử biến động); hệ thống mở cửa sổ in để in hoặc lưu PDF.
**A4 (Kết thúc phân công):** Tại tab Nhân sự, Trưởng phòng Khai thác kết thúc phân công theo SYS-ARE-10.
**A6 (Bàn giao sản lượng):** Tại tab Sản lượng, người có quyền chuyển sang chế độ "Bàn giao" (SYS-ARE-15).
@row Luồng ngoại lệ
**Khu vực không tồn tại hoặc ngoài phạm vi:** Hệ thống báo "Hồ sơ khu vực không tồn tại hoặc đã bị gỡ bỏ khỏi hệ thống" kèm nút quay lại tra cứu.
**Mở tab không được phép:** Hệ thống báo chưa được cấp quyền xem.
**Lỗi tải dữ liệu một tab:** Tab đó báo lỗi và cho thử lại, không ảnh hưởng thông tin chung.
**Trình duyệt chặn cửa sổ in:** Hệ thống cảnh báo khi xuất lý lịch.
