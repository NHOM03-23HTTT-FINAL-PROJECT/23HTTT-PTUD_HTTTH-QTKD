@title SYS-CTR-05 – Hủy hồ sơ dự thảo
@note Nguồn: US-CTR-18 - Hủy hồ sơ dự thảo
@row Tên Use Case (SYS-CTR-05)
5. Hủy hồ sơ dự thảo
@row Tác nhân
Nhân viên Kinh doanh phụ trách hồ sơ.
@row Mục tiêu
Hủy hợp đồng hoặc phụ lục Draft khi không còn nhu cầu xử lý, lưu dấu vết người hủy và lý do. (US-CTR-18 - Hủy hồ sơ dự thảo)
@row Kích hoạt
Người dùng chọn "Hủy hồ sơ" tại chi tiết hợp đồng, hoặc chức năng hủy tại chi tiết phụ lục.
@row Tiền điều kiện
- Hồ sơ đang ở trạng thái Nháp.
- Người dùng là người phụ trách hồ sơ.
@row Hậu điều kiện
- Thành công: hồ sơ chuyển Cancelled, không thể chỉnh sửa, trình duyệt hoặc gửi ký.
- Lưu lý do, người hủy, thời điểm hủy; xử lý thông báo qua chức năng dùng chung.
- Thất bại: giữ trạng thái hiện hành.
@row Dòng cơ bản
1. Người dùng mở chi tiết hồ sơ Nháp do mình phụ trách.
2. Người dùng chọn hủy hồ sơ.
3. Hệ thống hiển thị hộp thoại "Hủy hồ sơ dự thảo?" (hoặc "Hủy phụ lục dự thảo?"), cảnh báo hồ sơ bị hủy không thể sửa hoặc trình duyệt và trường "Lý do hủy".
4. Người dùng nhập lý do (bắt buộc, tối đa 4000 ký tự) và chọn "Xác nhận hủy".
5. Hệ thống kiểm tra người phụ trách, trạng thái Nháp, phiên bản và lý do.
6. Hệ thống chuyển hồ sơ sang Đã hủy, ghi người hủy, thời điểm, lý do.
7. Hệ thống thông báo "Hủy hồ sơ thành công".
@row Dòng thay thế
A1 - Người dùng không xác nhận hủy hồ sơ - Người dùng chọn "Không" hoặc đóng hộp thoại xác nhận.
- Hệ thống không chuyển trạng thái, không ghi nhận một lần hủy.
- Use Case kết thúc; hồ sơ tiếp tục ở Draft.
A2 - Người dùng muốn xem lại hồ sơ trước khi quyết định - Người dùng đóng yêu cầu xác nhận và trở lại màn hình chi tiết.
- Hệ thống giữ nguyên trạng thái Draft.
- Nếu vẫn muốn hủy, người dùng có thể chọn lại chức năng hủy hồ sơ.
@row Dòng ngoại lệ
E1 - Không phải người phụ trách: Hệ thống từ chối.
E2 - Hồ sơ không còn Nháp hoặc đã bị thay đổi: Hệ thống từ chối và yêu cầu xem trạng thái mới nhất.
E3 - Thiếu lý do: Hệ thống yêu cầu nhập lý do.
E4 - Phụ lục đang có hồ sơ khác phụ thuộc: Hệ thống từ chối hủy và nêu mã hồ sơ phụ thuộc.
E5 - Không cập nhật được: Hệ thống báo hủy không thành công, giữ trạng thái cũ.
