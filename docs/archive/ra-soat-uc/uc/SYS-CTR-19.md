@title SYS-CTR-19 – Rà soát và xác nhận căn cứ, nghĩa vụ pháp lý
@row Tên Use Case (SYS-CTR-19)
19. Rà soát và xác nhận căn cứ, nghĩa vụ pháp lý
@row Tác nhân
Người được phân công xử lý phần Pháp chế (Nhân viên Pháp chế).
@row Mục tiêu
Rà soát căn cứ hủy ngang/chấm dứt hợp đồng, xác định trách nhiệm và nghĩa vụ của các bên, ghi nhận kết quả làm căn cứ xác định nghĩa vụ tài chính. (US-CTR-22)
@row Kích hoạt
Người dùng nhận thông báo phân công hoặc mở hồ sơ hủy ngang/chấm dứt cần rà soát.
@row Tiền điều kiện
- Người dùng đã đăng nhập; Trưởng bộ phận đã phân công việc cho người dùng (SYS-CTR-26).
- Hồ sơ đã gửi yêu cầu xác nhận; việc Pháp chế đang xử lý.
@row Hậu điều kiện
- Xác nhận: lưu kết quả, nhận xét, thời điểm và phiên bản căn cứ; người phụ trách được thông báo.
- Khi Pháp chế và Khai thác đều xác nhận, hệ thống tạo việc cho Kế toán.
- Hợp đồng gốc giữ nguyên.
@row Dòng cơ bản
1. Người dùng mở "Hồ sơ hủy ngang / chấm dứt" và chọn hồ sơ.
2. Hệ thống hiển thị thông tin đề nghị, tài liệu, hợp đồng gốc và căn cứ để đối chiếu.
3. Người dùng ghi từng mục nghĩa vụ: điều khoản áp dụng, bên chịu nghĩa vụ, loại nghĩa vụ, căn cứ tính; miễn trừ (nếu có) kèm căn cứ và tài liệu.
4. Người dùng nhập nhận xét và chọn xác nhận.
5. Hệ thống kiểm tra người được giao, phiên bản căn cứ và tính đầy đủ (từ 1 đến 50 mục).
6. Hệ thống lưu kết quả, chuyển việc sang đã xác nhận và thông báo người phụ trách.
@row Dòng thay thế
A1 – Lưu nháp kết quả: Lưu nội dung, việc vẫn đang xử lý.
A2 – Yêu cầu Kinh doanh bổ sung: Chọn nội dung cần bổ sung; chờ người phụ trách phản hồi.
A3 – Yêu cầu đàm phán: Người phụ trách làm việc với khách hàng và ghi kết quả thống nhất hoặc chưa thống nhất.
A4 – Kế toán yêu cầu xác nhận lại hoặc căn cứ thay đổi: Việc trở về đang xử lý, kết quả cũ được giữ trong lịch sử.
@row Dòng ngoại lệ
E1 – Không phải người được giao: Hệ thống từ chối.
E2 – Thiếu mục nghĩa vụ, thông tin bắt buộc hoặc nhận xét: Không xác nhận.
E3 – Căn cứ đã thay đổi hoặc chưa đủ: Yêu cầu tải lại căn cứ.
E4 – Hồ sơ đang trình Giám đốc hoặc đã đổi phiên bản: Không cho sửa.
