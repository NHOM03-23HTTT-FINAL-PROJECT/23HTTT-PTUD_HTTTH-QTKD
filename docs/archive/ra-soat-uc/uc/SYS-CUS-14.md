@title SYS-CUS-14 – Tra cứu hợp đồng và phụ lục của khách hàng
@note US-CUS-08
@note Tra cứu hợp đồng và phụ lục
@row Tên Use Case (SYS-CUS-14)
Tra cứu hợp đồng và phụ lục của khách hàng
@row Tác nhân
Nhân sự Pháp chế.
@row Mục tiêu
Tìm đúng khách hàng, xem các hợp đồng và phụ lục của khách hàng đó để rà soát hiệu lực và điều khoản. (US-CUS-08)
@row Kích hoạt
Người dùng tìm khách hàng và chọn nhóm hồ sơ "Hợp đồng" trên màn hình chi tiết khách hàng.
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền xem hợp đồng.
@row Hậu điều kiện
- Hệ thống chỉ hiển thị khách hàng, hợp đồng và phụ lục thuộc phạm vi xem hợp đồng của người dùng.
- Không thay đổi dữ liệu hoặc trạng thái của khách hàng, hợp đồng, phụ lục.
- Nội dung cần làm rõ (nếu có) được lưu và gửi cho người phụ trách hợp đồng.
@row Dòng cơ bản
1. Người dùng mở chức năng tra cứu khách hàng và nhập mã khách hàng, tên hoặc mã số thuế.
2. Hệ thống hiển thị các khách hàng có ít nhất một hợp đồng thuộc phạm vi xem hợp đồng của người dùng, gồm mã, tên, mã số thuế và trạng thái.
3. Người dùng chọn một khách hàng. Hệ thống hiển thị thông tin nhận diện và trạng thái hợp tác của khách hàng.
4. Người dùng chọn nhóm hồ sơ "Hợp đồng".
5. Hệ thống hiển thị danh sách hợp đồng của khách hàng trong phạm vi được xem, gồm số hoặc mã hợp đồng, tên hợp đồng, thời gian hiệu lực và trạng thái.
6. Người dùng lọc theo khoảng thời gian hiệu lực hoặc trạng thái. Hệ thống cập nhật danh sách và hiển thị điều kiện đang áp dụng.
7. Người dùng chọn một hợp đồng. Hệ thống hiển thị danh sách phụ lục của hợp đồng, gồm mã, tên, loại điều chỉnh, ngày bắt đầu hiệu lực, ngày kết thúc áp dụng (nếu có) và trạng thái.
8. Người dùng chọn hợp đồng hoặc một phụ lục để xem nội dung. Hệ thống thực hiện chức năng xem chi tiết hợp đồng/phụ lục (SYS-CTR-06).
9. Người dùng sử dụng kết quả để rà soát. Use Case kết thúc.
@row Dòng thay thế
**A2 — Không tìm thấy khách hàng phù hợp** - Hệ thống thông báo không có kết quả và cho người dùng điều chỉnh thông tin tìm kiếm. **A3 — Khách hàng đang Tạm ngưng** - Hệ thống ghi rõ trạng thái Tạm ngưng và vẫn hiển thị các hợp đồng, phụ lục đã phát sinh trong phạm vi được xem. Tiếp tục bước 4. **A5 — Không có hợp đồng phù hợp** - Hệ thống hiển thị danh sách trống, giữ điều kiện lọc và cho người dùng điều chỉnh hoặc kết thúc. **A7 — Hợp đồng chưa có phụ lục** - Hệ thống hiển thị "Hợp đồng chưa có phụ lục". Người dùng tiếp tục bước 8 với hợp đồng. **A9 — Hồ sơ chưa đủ thông tin để rà soát** - Người dùng chọn "Đề nghị bổ sung", nhập nội dung cần làm rõ và gửi.
- Hệ thống lưu đề nghị kèm người gửi, thời điểm, hợp đồng hoặc phụ lục liên quan và thông báo cho người phụ trách hợp đồng. Nội dung hợp đồng, phụ lục không thay đổi.
@row Dòng ngoại lệ
**E1 — Không có quyền xem hợp đồng** - Hệ thống từ chối truy cập và không hiển thị dữ liệu khách hàng, hợp đồng. **E3 — Khách hàng hoặc hồ sơ ngoài phạm vi** - Hệ thống không cung cấp thông tin, kể cả khi người dùng mở bằng đường dẫn trực tiếp. **E5 — Không thể tải danh sách** - Hệ thống thông báo lỗi, giữ điều kiện lọc và cho phép tải lại; không hiển thị trạng thái danh sách trống. **E9 — Không thể gửi đề nghị bổ sung** - Hệ thống thông báo lỗi, giữ nội dung đã nhập và cho phép gửi lại.
