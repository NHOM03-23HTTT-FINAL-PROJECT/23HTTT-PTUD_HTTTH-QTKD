@title SYS-CTR-21 – Rà soát và xác nhận nghĩa vụ tài chính
@row Tên Use Case (SYS-CTR-21)
21. Rà soát và xác nhận nghĩa vụ tài chính
@row Tác nhân
Người được phân công xử lý phần Kế toán.
@row Mục tiêu
Đối soát và xác nhận chi phí hủy, thanh toán kỳ cuối, công nợ, tiền phạt và bồi thường, làm căn cứ lập Thỏa thuận hủy hoặc Biên bản chấm dứt và thanh lý hợp đồng. (US-CTR-24)
@row Kích hoạt
Người dùng nhận thông báo phân công hoặc mở hồ sơ cần xác nhận nghĩa vụ tài chính.
@row Tiền điều kiện
- Người dùng đã đăng nhập; Trưởng bộ phận đã phân công việc cho người dùng (SYS-CTR-26).
- Pháp chế và Khai thác đã xác nhận và căn cứ còn hiệu lực.
@row Hậu điều kiện
- Lưu các khoản, tổng phải thu và phải trả, nhận xét và phiên bản căn cứ.
- Hồ sơ chuyển sang sẵn sàng trình duyệt; người phụ trách được thông báo.
@row Dòng cơ bản
1. Người dùng mở hồ sơ; hệ thống hiển thị kết quả Pháp chế, Khai thác, bảng thanh toán, kỳ sản lượng và bảng giá.
2. Người dùng ghi các khoản (phí hủy hoặc phí chấm dứt, phạt, bồi thường, hoàn cọc, khác): bên phải thu/phải trả, căn cứ, số tiền, hạn.
3. Với hồ sơ chấm dứt: phân loại bảng thanh toán, kỳ sản lượng còn lại và công nợ khác kèm chứng từ.
4. Người dùng nhập nhận xét và xác nhận.
5. Hệ thống kiểm tra dữ liệu, trùng lặp và phiên bản căn cứ; tính tổng phải thu, phải trả.
6. Hệ thống lưu và thông báo người phụ trách.
@row Dòng thay thế
A1 – Không phát sinh khoản nào: Chọn không phát sinh và nhập căn cứ.
A2 – Yêu cầu xác nhận lại: Chọn Pháp chế hoặc Khai thác, nhập lý do; việc đó trở về đang xử lý.
A3 – Lưu nháp, yêu cầu bổ sung hoặc đàm phán: Như SYS-CTR-19.
@row Dòng ngoại lệ
E1 – Không phải người được giao: Hệ thống từ chối.
E2 – Pháp chế hoặc Khai thác chưa xác nhận, hoặc căn cứ đã thay đổi: Không cho xử lý.
E3 – Khoản tiền không hợp lệ, trùng, hoặc thiếu căn cứ, chứng từ công nợ: Không xác nhận.
