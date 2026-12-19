@title SYS-CUS-03 – Tạm ngưng giao dịch với khách hàng
@row Tên Use Case (SYS-CUS-03)
3.Tạm ngưng giao dịch với khách hàng
@row Tác nhân
Trưởng phòng kinh doanh
@row Mục tiêu
Chuyển khách hàng từ Hoạt động sang Tạm ngưng nhằm ngăn phát sinh giao dịch cung cấp dịch vụ mới, đồng thời ghi nhận lý do và hướng xử lý các công việc liên quan. Việc tạm ngưng không tự động hủy hợp đồng, thay đổi trạng thái các hồ sơ đã phát sinh hoặc ngăn xử lý công nợ, tính phí dịch vụ đã thực hiện.
@row Kích hoạt
Trưởng phòng Kinh doanh mở hồ sơ khách hàng và chọn “Tạm ngưng”.
@row Tiền điều kiện
Trưởng phòng Kinh doanh đã đăng nhập và có quyền đổi trạng thái khách hàng. Hồ sơ khách hàng tồn tại và đang Hoạt động.
@row Hậu điều kiện
**Thành công:** Khách hàng ở trạng thái Tạm ngưng, không thể phát sinh giao dịch dịch vụ mới. Quyết định và lịch sử được lưu. Các hồ sơ, nghĩa vụ và công việc đã phát sinh được giữ nguyên trạng thái để xử lý theo quy trình tương ứng. **Thất bại:** Trạng thái khách hàng không thay đổi và không phát sinh quyết định tạm ngưng có hiệu lực.
@row Dòng cơ bản
1. Trưởng phòng Kinh doanh mở hồ sơ khách hàng và chọn "Tạm ngưng".
2. Hệ thống kiểm tra quyền, trạng thái và rà soát các hồ sơ, công việc bị ảnh hưởng.
3. Trưởng phòng chọn nhóm lý do (Công nợ quá hạn, Vi phạm điều khoản hợp đồng, Tranh chấp đang giải quyết, Vấn đề vận hành/an toàn, Theo đề nghị của khách hàng, Lý do khác) và nhập nội dung cụ thể.
4. Trưởng phòng chọn phương án xử lý cho từng mục trong danh sách ảnh hưởng và nhập ghi chú phối hợp (bắt buộc khi có mục ảnh hưởng).
5. Trưởng phòng xác nhận tạm ngưng.
6. Hệ thống kiểm tra quyền, trạng thái, phiên bản hồ sơ và kết quả rà soát còn đúng.
7. Hệ thống chuyển khách hàng sang Tạm ngưng, lưu quyết định, phương án và lịch sử.
8. Hệ thống gửi thông báo cho các phòng liên quan, tạo yêu cầu phối hợp (SYS-CUS-17) và hiển thị kết quả.
@row Dòng thay thế
A1 – Không có hồ sơ bị ảnh hưởng: Không cần phương án và ghi chú phối hợp.
A2 – Hủy thao tác: Trạng thái khách hàng giữ nguyên.
@row Dòng ngoại lệ
E1 – Không có quyền: Hệ thống từ chối.
E2 – Khách hàng đã Tạm ngưng: Không thực hiện lại.
E3 – Thiếu lý do hoặc dữ liệu không hợp lệ: Yêu cầu bổ sung.
E4 – Không rà soát được đầy đủ: Không cho xác nhận.
E5 – Phương án chưa đủ: Yêu cầu chọn đủ cho từng mục.
E6 – Hồ sơ hoặc kết quả rà soát đã thay đổi: Yêu cầu rà soát lại.
E7 – Lưu không thành công hoặc mất kết nối: Hoàn tác; gửi lại cùng yêu cầu không ghi trùng.
