# Vấn đề cần xem

Ghi lại khi rà đặc tả theo code, hoàn tất ngày 19–20/12/2026. Chưa kiểm tra lại với code hiện tại; mục nào đã xử lý thì xóa khỏi danh sách.

- Phòng ban và Thông báo gửi lỗi (SYS-ADM-07, 08) có route nhưng không có menu; AdminWorkspace (nơi từng liên kết) không còn được dùng.
- API có nhưng chưa có giao diện nên chưa viết UC: PUT /users/{id}, POST/PUT /departments, cấp quyền vai trò. Menu “Vai trò & phân quyền” cần kiểm tra khi quét UC thiếu.
- IdentityService.UpdateUser không ghi nhật ký kiểm toán (chỉ log ứng dụng).
- Tạo/sửa khu vực: giao diện cho để trống Diện tích, Sức chứa nhưng AreaValidator.Technical bắt buộc > 0; lỗi VALIDATION này không hiện thông báo trên form (useCreateAreaForm).
- Mã khu vực: giao diện không cho dấu gạch dưới, backend cho phép.
- LỖI: form "Chỉnh sửa khu vực" cho đổi Khu vực cấp cha nhưng areasApi.update không gửi trường này, thay đổi bị bỏ qua dù banner báo đã lưu.
- Đổi khu vực cha: không có cách đưa khu vực đang có lên Cấp 1 (backend hỗ trợ, hộp thoại không có lựa chọn); bảng "trước → sau" sau khi lưu hiển thị hai cột giống nhau (areasApi.changeParent).
- Gán dịch vụ: "Áp dụng từ ngày" và "Ghi chú" không được gửi lên máy chủ.
- Hộp thoại mở lại khi khu vực cha đang tạm ngưng ghi "tiếp tục chịu hạn chế" nhưng backend từ chối mở lại; lỗi NOTIFICATION_FAILED khi mở lại vẫn ghi "Việc tạm ngưng chưa được lưu".
- Tạo hợp đồng: giao diện ghi "Giá trị hợp đồng phải lớn hơn 0" nhưng ContractValidator và kiểm tra phía giao diện không bắt buộc giá trị.
- Khu vực tạm ngưng: thông báo gợi ý "lập phụ lục chuyển địa điểm" nhưng chi tiết hợp đồng không có nút lập phụ lục chuyển địa điểm chọn sẵn hạng mục.
- OUT: các cặp gần trùng nội dung nhưng khác mã, đang giữ cả hai: SYS-OUT-02/04, SYS-OUT-05/13, SYS-OUT-03/06/07.
