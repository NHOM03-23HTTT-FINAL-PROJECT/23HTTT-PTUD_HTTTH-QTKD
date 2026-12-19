@title SYS-ARE-04 – Tra cứu danh sách và tìm kiếm khu vực khai thác
@row Tên UC
4 Tra cứu danh sách và tìm kiếm khu vực khai thác
@row Use case ID
SYS-ARE-04
@row Mô tả
Tìm kiếm, lọc danh mục khu vực; xem dạng bảng hoặc sơ đồ cây phân cấp.
@row Actor
Người dùng có quyền xem khu vực (Khai thác, Kinh doanh, Kế toán, Pháp chế, Ban Giám đốc). Nhân viên Khai thác chỉ thấy khu vực được phân công và phân khu bên dưới.
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn menu "Tra cứu khu vực" hoặc "Sơ đồ phân cấp".
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống và có quyền xem danh mục mặt bằng khu vực.
@row Hậu điều kiện
**Thành công:** Hiển thị danh sách hoặc sơ đồ khu vực khớp điều kiện; dữ liệu không thay đổi.
@row Luồng cơ bản
Người dùng mở màn hình tra cứu khu vực.
Hệ thống hiển thị khu vực đang Hoạt động theo thứ tự phân cấp, 10 khu vực mỗi trang.
Người dùng nhập từ khóa theo mã hoặc tên (không phân biệt hoa/thường, dấu).
Người dùng lọc theo Trạng thái (Hoạt động, Tạm ngưng, Tất cả), Loại mặt bằng, Khu vực cấp cha; hoặc mở "Nâng cao" để lọc theo khách hàng, hợp đồng, thiếu diện tích/sức chứa.
Hệ thống tự tìm khi người dùng ngừng gõ hoặc đổi bộ lọc.
Hệ thống hiển thị tổng số kết quả và các cột Mã khu vực, Tên khu vực, Loại mặt bằng, Khu vực cấp cha, Diện tích (m²), Sức chứa, Trạng thái.
Người dùng chọn một dòng để xem chi tiết (SYS-ARE-05).
@row Luồng thay thế
**A3 (Sơ đồ cây):** Người dùng chọn kiểu hiển thị "Sơ đồ cây"; hệ thống hiển thị cây Cấp 1 → 2 → 3, khu vực cha không khớp điều kiện được giữ để làm ngữ cảnh.
**A4 (Đặt lại):** Người dùng chọn "Đặt lại"; bộ lọc trở về mặc định.
**A5 (Lọc theo phân công):** Nhân viên Khai thác lọc "Phân công trực tiếp"; Trưởng phòng Khai thác lọc "Chưa có người phụ trách" hoặc "Sắp hết hạn (30 ngày)".
**A6 (Lối tắt quản lý):** Trưởng phòng Khai thác mở "Đổi khu vực cha" hoặc "Phân công nhân sự" từ menu, chọn khu vực để mở thẳng thao tác tương ứng (SYS-ARE-06, SYS-ARE-10).
**A7 (Thêm khu vực):** Người có quyền tạo chọn "Thêm mới khu vực" (SYS-ARE-01) hoặc "Nhập từ tập tin" (SYS-ARE-13).
@row Luồng ngoại lệ
**Không tìm thấy:** Hệ thống báo "Không tìm thấy khu vực nào phù hợp với điều kiện tìm kiếm" kèm "Đặt lại bộ lọc".
**Không có quyền:** Hệ thống báo "Không có quyền tra cứu khu vực".
**Lỗi tải:** Hệ thống báo "Không tải được danh sách khu vực" kèm nút "Tải lại trang", giữ điều kiện tìm kiếm.
