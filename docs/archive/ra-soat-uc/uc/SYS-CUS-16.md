@title SYS-CUS-16 – Hoàn thiện hồ sơ tính phí cho khách hàng tạm ngưng
@note US-CUS-16
@note Hoàn thiện hồ sơ tính phí khi khách hàng tạm ngưng
@row Tên Use Case (SYS-CUS-16)
Hoàn thiện hồ sơ tính phí cho khách hàng tạm ngưng
@row Tác nhân
Nhân viên Kế toán.
@row Mục tiêu
Xác định phần dịch vụ đã thực hiện đủ điều kiện tính phí của khách hàng Tạm ngưng và chuyển sang lập hoặc xử lý bảng thanh toán, không kích hoạt lại khách hàng. (US-CUS-16)
@row Kích hoạt
Người dùng chọn "Hồ sơ tính phí" trên màn hình chi tiết khách hàng đang Tạm ngưng.
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền lập hoặc xử lý bảng thanh toán.
- Khách hàng đang ở trạng thái Tạm ngưng.
@row Hậu điều kiện
- Trạng thái khách hàng và hợp đồng không thay đổi; không phát sinh dịch vụ mới.
- Bảng thanh toán được lập hoặc xử lý qua các chức năng thanh toán hiện có.
- Nội dung cần làm rõ (nếu có) được lưu; sản lượng và chứng từ liên quan được giữ nguyên.
@row Dòng cơ bản
1. Người dùng mở chi tiết khách hàng Tạm ngưng và chọn "Hồ sơ tính phí".
2. Hệ thống hiển thị ngày tạm ngưng và phương án xử lý công việc đang có đã xác nhận khi tạm ngưng (SYS-CUS-03).
3. Hệ thống liệt kê sản lượng dịch vụ đã được Khai thác xác nhận, thuộc hợp đồng của khách hàng và chưa nằm trên bảng thanh toán còn hiệu lực, chia hai nhóm: thực hiện trước ngày tạm ngưng và thực hiện sau ngày tạm ngưng. Mỗi dòng gồm hợp đồng, dịch vụ, ngày thực hiện, sản lượng, kỳ tính phí và chứng từ.
4. Với nhóm thực hiện sau ngày tạm ngưng, người dùng đối chiếu từng dòng với phương án đã xác nhận và đánh dấu "Đúng phương án" hoặc "Cần làm rõ".
5. Hệ thống hiển thị các bảng thanh toán hiện có của khách hàng liên quan đến cùng phần dịch vụ, kèm trạng thái.
6. Người dùng chọn hợp đồng, kỳ tính phí và các dòng đủ điều kiện, rồi chọn "Lập bảng thanh toán". Hệ thống chuyển sang chức năng lập bảng thanh toán (SYS-PAY-01) với khách hàng, hợp đồng, kỳ và các dòng đã chọn; đơn giá được xác định theo ngày phát sinh dịch vụ.
7. Hệ thống ghi nhận kết quả, không thay đổi trạng thái khách hàng và hợp đồng. Use Case kết thúc.
@row Dòng thay thế
**A3 — Không còn sản lượng chưa tính phí** - Hệ thống thông báo không có phần dịch vụ cần hoàn thiện hồ sơ. Use Case kết thúc. **A4 — Dòng cần làm rõ** - Người dùng nhập nội dung cần làm rõ. Hệ thống lưu nội dung, giữ sản lượng và chứng từ, không cho chọn dòng này ở bước 6 cho đến khi được làm rõ; không xóa dòng. **A5.1 — Có bảng đang chờ duyệt** - Bảng tiếp tục quy trình duyệt hiện có. Các dòng đã nằm trên bảng này không được chọn lại. **A5.2 — Có bảng bị từ chối cần lập lại** - Người dùng chọn "Lập bảng thay thế". Hệ thống chuyển sang SYS-PAY-01 kèm liên kết tới bảng bị từ chối, chỉ cho chọn các dòng chưa có trên bảng còn hiệu lực khác. **A5.3 — Bảng đã duyệt hoặc đã ký có sai sót** - Người dùng xử lý theo yêu cầu chỉnh sửa (US-PAY-10) hoặc hủy bảng (SYS-PAY-12). Không sửa trực tiếp bảng. **A6 — Thiếu hoặc có nhiều căn cứ giá** - Hệ thống chỉ rõ dịch vụ và khoảng ngày bị thiếu hoặc trùng giá. Người dùng gửi thông báo cho Phòng Kinh doanh; các dòng này chưa được chốt phí.
@row Dòng ngoại lệ
**E1.1 — Không có quyền** - Hệ thống từ chối truy cập. **E1.2 — Khách hàng không còn Tạm ngưng** - Hệ thống thông báo khách hàng đã được kích hoạt lại và hướng người dùng sang chức năng lập bảng thanh toán thông thường (SYS-PAY-01). **E3 — Không thể tải hoặc lưu dữ liệu** - Hệ thống thông báo lỗi, giữ lựa chọn và nội dung đã nhập, cho phép thử lại. **E6 — Dòng đã được đưa vào bảng khác** - Hệ thống thông báo, bỏ các dòng đó khỏi lựa chọn và tải lại danh sách.
