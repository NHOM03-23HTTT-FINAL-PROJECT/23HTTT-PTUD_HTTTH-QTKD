@title SYS-CTR-20 – Rà soát và xác nhận sản lượng, chi phí vận hành
@row Tên Use Case (SYS-CTR-20)
20. Rà soát và xác nhận sản lượng, chi phí vận hành
@row Tác nhân
Người được phân công xử lý phần Khai thác (Nhân viên Khai thác).
@row Mục tiêu
Rà soát và xác nhận sản lượng thực hiện hoặc chi phí vận hành liên quan đến việc hủy ngang/chấm dứt hợp đồng, làm căn cứ xác định nghĩa vụ tài chính. (US-CTR-23)
@row Kích hoạt
Người dùng nhận thông báo phân công hoặc mở hồ sơ hủy ngang/chấm dứt cần xác nhận.
@row Tiền điều kiện
- Người dùng đã đăng nhập; Trưởng bộ phận đã phân công việc cho người dùng (SYS-CTR-26).
- Hồ sơ đã gửi yêu cầu xác nhận; việc Khai thác đang xử lý.
@row Hậu điều kiện
- Lưu kết quả sản lượng hoặc chi phí, nhận xét, thời điểm và phiên bản căn cứ.
- Khi Pháp chế và Khai thác đều xác nhận, hệ thống tạo việc cho Kế toán.
@row Dòng cơ bản
1. Người dùng mở hồ sơ được giao; hệ thống hiển thị căn cứ (kỳ sản lượng và trạng thái khóa với hồ sơ chấm dứt).
2. Người dùng rà soát và đánh dấu đã rà soát các cam kết, nguồn lực chuẩn bị.
3. Với hồ sơ chấm dứt: nhập ngày ngừng dịch vụ (bằng ngày chấm dứt), phương án sản lượng và căn cứ quyết toán.
4. Người dùng nhập nhận xét và xác nhận.
5. Hệ thống kiểm tra người được giao, căn cứ và dữ liệu.
6. Hệ thống lưu, chuyển việc sang đã xác nhận và thông báo người phụ trách.
@row Dòng thay thế
A1 – Hồ sơ hủy ngang: Nhập chi phí vận hành đã phát sinh từ ngày ký (mô tả, ngày, số tiền, chứng từ) hoặc chọn không phát sinh chi phí.
A2 – Phương án sản lượng: Đã chốt toàn bộ (các kỳ liên quan đã khóa); sẽ quyết toán bổ sung (nhập hạn và bên phụ trách); không phát sinh (chỉ khi chưa có sản lượng ghi nhận).
A3 – Lưu nháp, yêu cầu bổ sung hoặc đàm phán: Như SYS-CTR-19.
@row Dòng ngoại lệ
E1 – Không phải người được giao: Hệ thống từ chối.
E2 – Chưa rà soát cam kết chuẩn bị, thiếu chi phí hoặc chứng từ: Không xác nhận.
E3 – Kỳ sản lượng cần thiết chưa khóa: Không cho chọn đã chốt toàn bộ.
E4 – Đã có sản lượng mà chọn không phát sinh: Hệ thống từ chối.
E5 – Căn cứ đã thay đổi: Yêu cầu tải lại.
