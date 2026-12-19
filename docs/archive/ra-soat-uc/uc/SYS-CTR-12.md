@title SYS-CTR-12 – Ký điện tử hợp đồng/phụ lục
@note Nguồn: US-CTR-07 - Quản lý quá trình ký kết hợp đồng; US-CTR-15 - Quản lý ký kết và hiệu lực phụ lục hợp đồng.
@row Tên Use Case (SYS-CTR-12)
12. Ký điện tử hợp đồng/phụ lục
@row Tác nhân
Nhân viên Kinh doanh phụ trách; người ký phía công ty (thành viên Ban Giám đốc đã ký duyệt); người đại diện khách hàng.
@row Mục tiêu
Ký điện tử (mô phỏng trên bảng trắng) hợp đồng hoặc phụ lục, công ty ký trước, khách hàng ký sau, và lưu bản đã ký.
@row Kích hoạt
Ban Giám đốc ký duyệt (SYS-CTR-09), hoặc người phụ trách chọn "Gửi ký" khi hồ sơ Đã duyệt mà chưa có phiên ký đang chạy.
@row Tiền điều kiện
- Luồng gửi ký lại: người dùng là người phụ trách, hồ sơ ở trạng thái Đã duyệt, không có phiên ký đang chạy hoặc đã thành công.
- Người ký phía công ty là người đã ký duyệt bước cuối.
- Hệ thống đã cấu hình địa chỉ công khai cho liên kết ký.
@row Hậu điều kiện
- Thành công: cả hai bên đã ký, lưu bản đã ký, hồ sơ chuyển Đã ký.
- Đang chờ: hồ sơ Đang ký.
- Khách hàng từ chối hoặc hủy phiên: hồ sơ trở về Đã duyệt.
@row Dòng cơ bản
1. Sau khi Ban Giám đốc ký duyệt, công ty đã ký; hệ thống chuyển hồ sơ sang Đang ký.
2. Hệ thống gửi email cho khách hàng kèm liên kết ký riêng có thời hạn.
3. Khách hàng mở liên kết, xem hồ sơ và ký trên bảng trắng.
4. Hệ thống ghi chữ ký và thời điểm, tạo và lưu bản đã ký, chuyển hồ sơ sang Đã ký.
5. Hệ thống thông báo cho người phụ trách.
6. Người dùng xem tiến độ, lịch sử phiên ký, gửi email và tải bản đã ký tại "Theo dõi ký kết".
@row Dòng thay thế
A1 – Gửi ký lại: Người phụ trách chọn "Gửi ký", kiểm tra hồ sơ, nhập họ tên, chức danh, email người đại diện khách hàng và gửi yêu cầu. Người ký công ty nhận thư mời ký trước (hoặc ký từ hộp chờ ký); sau đó khách hàng được mời ký.
A2 – Khách hàng từ chối ký: Khách hàng nhập lý do; phiên chuyển Từ chối ký, hồ sơ trở về Đã duyệt, người phụ trách được thông báo.
A3 – Hủy phiên ký: Người phụ trách chọn "Hủy phiên", nhập lý do; liên kết không còn ký được.
A4 – Gửi email thất bại: Chọn "Gửi lại email ký".
@row Dòng ngoại lệ
E1 – Không phải người phụ trách khi gửi ký: Hệ thống từ chối.
E2 – Hồ sơ chưa được duyệt hoặc đã có phiên ký: Không tạo phiên mới.
E3 – Không còn người ký công ty hợp lệ hoặc chưa cấu hình ký: Hệ thống báo lỗi.
E4 – Liên kết sai, hết hạn hoặc phiên đã đóng: Trang ký báo lỗi, không ghi chữ ký.
E5 – Khách hàng ký khi công ty chưa ký: Hệ thống từ chối.
E6 – Hồ sơ đổi phiên bản sau khi tạo phiên: Không cho ký.
E7 – Không lưu được bản đã ký: Không ghi nhận chữ ký, hồ sơ giữ nguyên.
