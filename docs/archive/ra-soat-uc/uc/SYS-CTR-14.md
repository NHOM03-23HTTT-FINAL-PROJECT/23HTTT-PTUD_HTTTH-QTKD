@title SYS-CTR-14 – Thông báo hợp đồng bị ảnh hưởng khi khu vực tạm ngưng
@note Nguồn: US-CTR-28 - Nhận thông báo khi khu vực của hợp đồng bị tạm ngưng; liên kết SYS-ARE-07 - Tạm ngưng khu vực (US-ARE-06, AC-05)
@row Tên Use Case (SYS-CTR-14)
14. Thông báo hợp đồng bị ảnh hưởng khi khu vực tạm ngưng
@row Tác nhân
Chính: Nhân viên Kinh doanh phụ trách hợp đồng và Trưởng phòng Kinh doanh (người nhận thông báo). Kích hoạt: Hệ thống khi Trưởng phòng Khai thác tạm ngưng hoặc mở lại khu vực (SYS-ARE-07, SYS-ARE-08).
@row Mục tiêu
Thông báo trong ứng dụng cho người phụ trách các hợp đồng có hạng mục tại khu vực bị tạm ngưng hoặc mở lại. Việc tạm ngưng không tự thay đổi hiệu lực hợp đồng.
@row Kích hoạt
Trưởng phòng Khai thác xác nhận tạm ngưng hoặc mở lại khu vực thành công.
@row Tiền điều kiện
Khu vực được đổi trạng thái; phạm vi gồm khu vực và các phân khu con bị ảnh hưởng.
@row Hậu điều kiện
- Mỗi hợp đồng bị ảnh hưởng (Đã duyệt, Đã ký hoặc Đang hiệu lực) có một thông báo gửi người phụ trách; mỗi Trưởng phòng Kinh doanh đang hoạt động nhận một thông báo về khu vực.
- Thông báo được ghi cùng lần lưu trạng thái khu vực.
- Hợp đồng và phụ lục giữ nguyên trạng thái.
@row Dòng cơ bản
1. Trưởng phòng Khai thác xác nhận tạm ngưng khu vực kèm lý do.
2. Hệ thống tìm hạng mục của hợp đồng Đã duyệt, Đã ký, Đang hiệu lực tại khu vực và phân khu con.
3. Với mỗi hợp đồng, hệ thống gửi người phụ trách thông báo gồm khu vực, thời điểm, mã hợp đồng, các hạng mục bị ảnh hưởng và gợi ý trao đổi khách hàng, lập phụ lục chuyển địa điểm.
4. Hệ thống gửi Trưởng phòng Kinh doanh thông báo gồm khu vực, lý do và số hợp đồng bị ảnh hưởng.
5. Người nhận mở thông báo và xem hợp đồng (SYS-CTR-06).
6. Chi tiết hợp đồng hiển thị cảnh báo "Khu vực thực hiện đang tạm ngưng" kèm từng hạng mục, khu vực và thời điểm.
@row Dòng thay thế
A1 – Không có hợp đồng bị ảnh hưởng: Chỉ Trưởng phòng Kinh doanh nhận thông báo về khu vực.
A2 – Một hợp đồng có nhiều hạng mục: Gộp trong một thông báo.
A3 – Người phụ trách không còn hoạt động: Gửi cho Trưởng phòng Kinh doanh của phòng phụ trách hợp đồng.
A4 – Mở lại khu vực: Thông báo cho biết các hạng mục có thể tiếp tục thực hiện; cảnh báo trên hợp đồng không còn hiển thị.
A5 – Cần chuyển địa điểm: Nhân viên Kinh doanh tự lập phụ lục (SYS-CTR-13).
@row Dòng ngoại lệ
E1 – Không ghi được thông báo: Trạng thái khu vực không được lưu; hệ thống báo "Không gửi được thông báo cho bộ phận Kinh doanh" và cho thử lại.
E2 – Người mở thông báo không còn quyền xem hợp đồng: Hệ thống từ chối hiển thị hồ sơ.
