@title SYS-CTR-03 – Chỉnh sửa hồ sơ hợp đồng/phụ lục hợp đồng
@note Nguồn: US-CTR-16 - Chỉnh sửa hồ sơ hợp đồng hoặc phụ lục (bổ sung vào sys-ctr-03 trong sprint 1)
@row Tên Use Case (SYS-CTR-03)
3. Chỉnh sửa hồ sơ hợp đồng/phụ lục hợp đồng
@row Tác nhân
Nhân viên Kinh doanh phụ trách hồ sơ.
@row Mục tiêu
Chỉnh sửa hợp đồng hoặc phụ lục khi còn được phép để hoàn thiện hồ sơ trước khi trình duyệt hoặc theo yêu cầu chỉnh sửa.
@row Kích hoạt
Người dùng chọn "Chỉnh sửa" tại màn hình chi tiết hợp đồng hoặc phụ lục.
@row Tiền điều kiện
- Người dùng là người phụ trách hồ sơ và có quyền tạo hợp đồng.
- Hồ sơ ở trạng thái Nháp hoặc Yêu cầu chỉnh sửa.
- Không có đề nghị hủy đang chờ xử lý. Với phụ lục: hợp đồng gốc còn ở trạng thái cho phép và còn hiệu lực.
@row Hậu điều kiện
- Thành công: nội dung được cập nhật, tăng phiên bản, ghi lịch sử; trạng thái giữ nguyên.
- Thất bại: dữ liệu đã lưu không thay đổi; hợp đồng gốc không bị ảnh hưởng.
@row Dòng cơ bản
1. Người dùng mở chi tiết hồ sơ (SYS-CTR-06) và chọn "Chỉnh sửa".
2. Hệ thống kiểm tra quyền, người phụ trách, trạng thái và đề nghị hủy.
3. Hệ thống hiển thị biểu mẫu với dữ liệu hiện tại; mã hồ sơ, trạng thái, người phụ trách chỉ đọc. Hợp đồng dùng cùng các trường như khi tạo (SYS-CTR-01); phụ lục gồm tiêu đề, lý do, loại điều chỉnh và nội dung điều chỉnh tương ứng.
4. Người dùng chỉnh sửa và lưu.
5. Hệ thống kiểm tra dữ liệu và phiên bản hồ sơ đang sửa.
6. Hệ thống lưu, ghi lịch sử, mở lại chi tiết và thông báo cập nhật thành công.
@row Dòng thay thế
A1 – Tệp đính kèm hợp đồng: Người dùng thêm hoặc xóa tệp ngay tại màn hình chi tiết khi hồ sơ còn được sửa.
A2 – Hồ sơ Yêu cầu chỉnh sửa: Hệ thống hiển thị yêu cầu chỉnh sửa và bước đã yêu cầu.
A3 – Hủy chỉnh sửa: Nếu có thay đổi, hệ thống hỏi "Hủy các thay đổi chưa lưu?" rồi quay về chi tiết.
@row Dòng ngoại lệ
E1 – Không đủ quyền: Hệ thống thông báo không đủ quyền chỉnh sửa.
E2 – Trạng thái không cho phép hoặc đang có đề nghị hủy: Hệ thống không cho sửa và nêu lý do.
E3 – Dữ liệu không hợp lệ: Hệ thống nêu số trường cần kiểm tra, giữ dữ liệu đã nhập.
E4 – Hồ sơ đã thay đổi đồng thời: Hệ thống yêu cầu tải lại hồ sơ.
E5 – Khu vực đã gán đang tạm ngưng hoặc lưu không thành công: Hệ thống báo lỗi, không lưu và cho thử lại.
