@title SYS-CTR-02 – Xem danh sách hợp đồng/phụ lục theo quyền hạn
@row Tên Use Case (SYS-CTR-02)
2.Xem danh sách hợp đồng/phụ lục theo quyền hạn
@row Tác nhân
Người dùng có quyền truy cập phân hệ hợp đồng/phụ lục (Nhân viên Kinh doanh phụ trách; Trưởng phòng Kinh doanh, Ban Giám đốc được giao duyệt hoặc theo dõi).
@row Mục tiêu
Tra cứu danh sách hợp đồng/phụ lục thuộc phạm vi phụ trách hoặc quản lý được cấp quyền.
@row Kích hoạt
Người dùng mở menu "Hợp đồng" (Danh sách hợp đồng và phụ lục).
@row Tiền điều kiện
- Người dùng đã đăng nhập và có quyền truy cập phân hệ hợp đồng.
- Người dùng được phân quyền truy cập các hồ sơ hợp đồng/phụ lục tương ứng.
@row Hậu điều kiện
- Hệ thống chỉ hiển thị hợp đồng/phụ lục thuộc phạm vi được phép xem.
- Không thay đổi nội dung hoặc trạng thái hồ sơ.
@row Dòng cơ bản
1. Người dùng mở danh sách hợp đồng.
2. Hệ thống xác định phạm vi: Nhân viên Kinh doanh xem hồ sơ mình phụ trách; Trưởng phòng Kinh doanh xem hồ sơ của phòng; Pháp chế xem hồ sơ đã vào quy trình duyệt được giao theo dõi; vai trò khác theo phạm vi được cấp.
3. Hệ thống hiển thị 10 hồ sơ mỗi trang: mã hồ sơ, tiêu đề và loại hợp đồng, loại hồ sơ, khách hàng, thời gian hiệu lực, trạng thái, người phụ trách.
4. Người dùng tìm theo mã, tiêu đề hoặc khách hàng; lọc theo loại hồ sơ, trạng thái, khu vực thực hiện, loại hợp đồng, người phụ trách (Trưởng phòng); sắp xếp theo cột; nhóm theo khách hàng hoặc loại hồ sơ.
5. Hệ thống hiển thị kết quả trong phạm vi truy cập và các điều kiện đang áp dụng.
6. Người dùng chọn một dòng để xem nhanh hoặc chọn mã hồ sơ để mở chi tiết (SYS-CTR-06).
@row Dòng thay thế
A1 – Hợp đồng cần chỉnh sửa: Hệ thống chỉ hiển thị hồ sơ Yêu cầu chỉnh sửa.
A2 – Hợp đồng sắp hết hạn: Hệ thống hiển thị hợp đồng kết thúc trong 30 ngày tới, có số ngày còn lại và tình trạng gia hạn; lọc được theo tình trạng gia hạn.
A3 – Theo dõi tiến độ: Hệ thống hiển thị hồ sơ đã gửi trình duyệt; chọn hồ sơ để xem tiến độ phê duyệt.
A4 – Xóa bộ lọc: Người dùng chọn "Xóa bộ lọc".
A5 – Không có kết quả: Hệ thống thông báo không có hợp đồng đáp ứng điều kiện, hoặc chưa có hợp đồng trong phạm vi.
@row Dòng ngoại lệ
E1 – Không có quyền: Hệ thống thông báo không có quyền truy cập phân hệ hợp đồng và không trả dữ liệu.
E2 – Không tải được danh sách: Hệ thống báo lỗi, giữ điều kiện tìm kiếm và cho "Tải lại".
E3 – Không tải được bộ lọc: Danh sách vẫn hiển thị, hệ thống cho tải lại bộ lọc.
