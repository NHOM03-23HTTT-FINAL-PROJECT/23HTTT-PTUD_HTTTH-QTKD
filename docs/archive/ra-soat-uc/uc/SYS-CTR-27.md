@title SYS-CTR-27 – Trình duyệt và ký văn bản hủy ngang/chấm dứt
@row Tên Use Case (SYS-CTR-27)
27. Trình duyệt và ký văn bản hủy ngang/chấm dứt
@row Tác nhân
Nhân viên Kinh doanh phụ trách; thành viên Ban Giám đốc; người đại diện khách hàng.
@row Mục tiêu
Phê duyệt và ký Thỏa thuận hủy hợp đồng hoặc Biên bản chấm dứt và thanh lý để kết thúc hợp đồng gốc.
@row Kích hoạt
Người phụ trách chọn "Trình Giám đốc duyệt" trên hồ sơ đã đủ xác nhận.
@row Tiền điều kiện
- Pháp chế, Khai thác, Kế toán đã xác nhận và căn cứ còn hiệu lực.
- Ngày hủy/chấm dứt chưa qua.
@row Hậu điều kiện
- Ký xong thỏa thuận hủy: hợp đồng gốc Đã hủy, phụ lục đang xử lý và đề xuất gia hạn được đóng, bảng giá hết hiệu lực.
- Ký xong biên bản chấm dứt: hợp đồng Chấm dứt từ ngày chấm dứt.
- Người phụ trách và Trưởng phòng Pháp chế, Khai thác, Kế toán được thông báo.
@row Dòng cơ bản
1. Người phụ trách chọn "Trình Giám đốc duyệt".
2. Hệ thống kiểm tra các xác nhận, lập văn bản từ kết quả và chuyển Ban Giám đốc.
3. Ban Giám đốc phê duyệt (không qua rà soát kinh doanh và pháp lý; khoản phải thu từ 2 tỷ cần thêm Tổng Giám đốc).
4. Người phụ trách chọn "Gửi ký", nhập người đại diện khách hàng.
5. Người duyệt cuối ký phía công ty, sau đó khách hàng ký qua liên kết (SYS-CTR-12).
6. Hệ thống lưu bản đã ký và áp dụng hậu quả lên hợp đồng gốc.
@row Dòng thay thế
A1 – Ban Giám đốc từ chối: Hồ sơ khép lại, hợp đồng giữ nguyên hiệu lực.
A2 – Khách hàng từ chối ký: Văn bản trở về Đã duyệt, có thể gửi ký lại.
@row Dòng ngoại lệ
E1 – Hồ sơ chưa đủ xác nhận, căn cứ đã đổi hoặc ngày đã qua: Không trình được.
E2 – Hợp đồng gốc không còn đủ điều kiện: Không trình hoặc không ký được.
E3 – Hồ sơ đang trình hoặc đang ký: Không cho sửa.
