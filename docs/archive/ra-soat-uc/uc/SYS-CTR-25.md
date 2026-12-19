@title SYS-CTR-25 – Gán khu vực thực hiện cho hợp đồng/phụ lục
@row Tên Use Case (SYS-CTR-25)
25. Gán khu vực thực hiện cho hợp đồng/phụ lục
@row Tác nhân
Trưởng phòng Khai thác.
@row Mục tiêu
Gán khu vực cho các hạng mục dịch vụ gắn mặt bằng của hợp đồng hoặc phụ lục đang soạn, để hồ sơ đủ điều kiện trình duyệt.
@row Kích hoạt
Trưởng phòng nhận thông báo có hạng mục chờ gán hoặc mở "Gán khu vực cho hợp đồng".
@row Tiền điều kiện
- Người dùng là trưởng Phòng Khai thác, có quyền quản lý khu vực.
- Có hồ sơ đang soạn với hạng mục dịch vụ yêu cầu khu vực.
@row Hậu điều kiện
- Hạng mục được gắn khu vực, ghi nhật ký và thông báo người phụ trách hồ sơ.
- Thất bại: hạng mục giữ nguyên.
@row Dòng cơ bản
1. Trưởng phòng mở "Gán khu vực cho hợp đồng".
2. Hệ thống hiển thị hồ sơ và hạng mục chờ gán cùng khu vực dùng được.
3. Trưởng phòng chọn khu vực cho hạng mục và chọn "Gán khu vực".
4. Hệ thống kiểm tra trạng thái, phiên bản hồ sơ, khu vực hoạt động, khu vực được gán dịch vụ và không trùng.
5. Hệ thống lưu, thông báo người phụ trách và hiển thị "Đã gán khu vực".
@row Dòng thay thế
A1 – Khu vực đã gán không còn dùng được: Hạng mục xuất hiện lại để gán khu vực khác.
@row Dòng ngoại lệ
E1 – Không phải trưởng Phòng Khai thác: Hệ thống từ chối.
E2 – Hồ sơ không còn chờ gán, đã đổi phiên bản hoặc đang có đề nghị hủy: Không lưu.
E3 – Khu vực tạm ngưng, không khai thác dịch vụ đó hoặc bị trùng: Hệ thống chỉ rõ hạng mục.
