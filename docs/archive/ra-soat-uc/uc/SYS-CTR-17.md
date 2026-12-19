@title SYS-CTR-17 – Đề xuất hủy ngang hợp đồng
@row Tên Use Case (SYS-CTR-17)
17. Đề xuất hủy ngang hợp đồng
@row Tác nhân
Nhân viên Kinh doanh phụ trách hợp đồng.
@row Mục tiêu
Tạo và lưu hồ sơ hủy ngang hợp đồng đã ký nhưng chưa đến ngày hiệu lực, làm căn cứ rà soát nghĩa vụ và lập Thỏa thuận hủy hợp đồng. (US-CTR-20)
@row Kích hoạt
Người dùng chọn "Hủy hợp đồng" tại chi tiết hợp đồng.
@row Tiền điều kiện
- Người dùng đã đăng nhập, là người phụ trách hợp đồng và có quyền tạo hợp đồng.
- Hợp đồng Đã ký và chưa đến ngày hiệu lực.
- Hợp đồng không có hồ sơ hủy ngang/chấm dứt khác đang xử lý.
@row Hậu điều kiện
- Thành công: hồ sơ mã HN-năm-số, trạng thái Nháp, gắn với hợp đồng gốc.
- Sau khi gửi yêu cầu xác nhận: hồ sơ chuyển sang xử lý bởi Pháp chế và Khai thác; hợp đồng gốc giữ nguyên.
@row Dòng cơ bản
1. Người dùng mở chi tiết hợp đồng và chọn "Hủy hợp đồng".
2. Hệ thống hiển thị hợp đồng gốc và biểu mẫu: tên hồ sơ, bên đề nghị (công ty, khách hàng, hai bên), ngày nhận/lập đề nghị, ngày hủy dự kiến, lý do.
3. Người dùng nhập và chọn "Lưu nháp".
4. Hệ thống kiểm tra điều kiện hợp đồng, phiên bản và ngày: ngày đề nghị từ ngày ký đến hôm nay; ngày hủy không trước ngày đề nghị và trước ngày bắt đầu hiệu lực.
5. Hệ thống tạo hồ sơ Nháp và ghi nhật ký.
6. Người dùng tải tài liệu (PDF, Word, Excel, ảnh; tối đa 20 MB) và chọn "Gửi yêu cầu xác nhận".
7. Hệ thống tạo việc cho Pháp chế và Khai thác và thông báo hai bộ phận.
@row Dòng thay thế
A1 – Đã có hồ sơ đang xử lý: Hệ thống hiển thị hồ sơ hiện có, không tạo mới.
A2 – Chưa gửi: Hồ sơ giữ Nháp, sửa được.
A3 – Bộ phận yêu cầu bổ sung hoặc đàm phán: Người phụ trách bổ sung, ghi kết quả làm việc với khách hàng và gửi lại.
@row Dòng ngoại lệ
E1 – Không phải người phụ trách: Hệ thống từ chối.
E2 – Hợp đồng không đủ điều kiện (không Đã ký hoặc đã đến ngày hiệu lực): Không tạo hồ sơ; hợp đồng đang hiệu lực dùng SYS-CTR-18.
E3 – Ngày hoặc dữ liệu không hợp lệ: Hệ thống chỉ rõ lỗi.
E4 – Hợp đồng hoặc hồ sơ đã thay đổi: Yêu cầu tải lại.
E5 – Tệp không hợp lệ: Không tải lên.
