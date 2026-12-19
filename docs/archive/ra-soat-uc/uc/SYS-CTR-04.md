@title SYS-CTR-04 – Trình duyệt hợp đồng / phụ lục hợp đồng
@note Nguồn: US-CTR-03 - Trình duyệt hợp đồng
@row Tên Use Case (SYS-CTR-04)
4. Trình duyệt hợp đồng / phụ lục hợp đồng
@row Tác nhân
Nhân viên Kinh doanh phụ trách hồ sơ.
@row Mục tiêu
Gửi hồ sơ hợp đồng hoặc phụ lục hợp đồng đã hoàn thiện vào quy trình phê duyệt để Trưởng phòng Kinh doanh, Pháp chế và Ban Giám đốc lần lượt rà soát và quyết định. Hợp đồng đã duyệt không được sửa trực tiếp, nên mọi thay đổi phải lập thành phụ lục và trình duyệt theo cùng quy trình. (US-CTR-03 - Trình duyệt hợp đồng)
@row Kích hoạt
Người dùng chọn “Gửi trình duyệt” trên màn hình chi tiết hợp đồng hoặc chi tiết phụ lục hợp đồng.
@row Tiền điều kiện
- Người dùng đã đăng nhập và là người phụ trách hồ sơ.
- Hồ sơ ở trạng thái Nháp hoặc Yêu cầu chỉnh sửa, không có đề nghị hủy đang chờ.
- Hồ sơ đủ điều kiện trình: hợp đồng có ít nhất một hạng mục dịch vụ, mọi hạng mục gắn mặt bằng đã được gán khu vực đang Hoạt động, có ít nhất một tệp đính kèm, có ít nhất một bảng giá và khách hàng đã đồng ý bảng giá.
- Phòng của người phụ trách có Trưởng phòng Kinh doanh.
@row Hậu điều kiện
Thành công: hồ sơ chuyển sang Đã trình (Submitted) và được giao cho Trưởng phòng Kinh doanh ở bước duyệt đầu tiên; hệ thống ghi nhận người trình và thời điểm trình; hồ sơ không được chỉnh sửa trực tiếp. Với phụ lục, hợp đồng gốc giữ nguyên trạng thái và nội dung cho đến khi phụ lục được duyệt và có hiệu lực. Thất bại: hồ sơ giữ nguyên trạng thái và nội dung đã lưu; không tạo lượt duyệt.
@row Dòng cơ bản
1. Người dùng mở chi tiết hợp đồng cần trình.
2. Người dùng chọn "Gửi trình duyệt" (hoặc "Trình lại").
3. Hệ thống kiểm tra người phụ trách, trạng thái và đề nghị hủy.
4. Hệ thống kiểm tra hạng mục dịch vụ, khu vực thực hiện, tệp đính kèm, bảng giá và xác nhận bảng giá của khách hàng.
5. Hệ thống hiển thị hộp thoại xác nhận gồm thông tin hồ sơ, người rà soát đầu tiên và tuyến duyệt Trưởng phòng Kinh doanh → Pháp chế → Ban Giám đốc.
6. Người dùng chọn "Xác nhận trình".
7. Hệ thống tạo lượt duyệt, giao bước Rà soát kinh doanh cho Trưởng phòng Kinh doanh.
8. Hệ thống chuyển hồ sơ sang Đã trình, khóa chỉnh sửa trực tiếp, ghi lịch sử người trình và thời điểm.
9. Hệ thống thông báo cho Trưởng phòng Kinh doanh và hiển thị "Gửi trình duyệt thành công".
@row Dòng thay thế
A1 - Trình lại sau khi chỉnh sửa: Hệ thống tạo lượt duyệt mới bắt đầu lại từ Trưởng phòng Kinh doanh; kết quả lượt trước được giữ trong lịch sử.
A2 - Không xác nhận: Người dùng chọn "Hủy" hoặc đóng hộp thoại; hồ sơ giữ nguyên.
A3 - Trình duyệt phụ lục: Người dùng gửi trình tại chi tiết phụ lục. Hệ thống kiểm tra hợp đồng gốc còn ở trạng thái cho phép (Đã duyệt, Đang ký, Đã ký, Đang hiệu lực) và còn hiệu lực; khách hàng Hoạt động; không có phụ lục khác của hợp đồng đang trong quy trình duyệt; loại điều chỉnh và ngày hiệu lực hợp lệ; có ít nhất một tệp đính kèm; dịch vụ bổ sung đã có bảng giá; khách hàng đã đồng ý bảng giá. Sau đó tạo lượt duyệt như bước 7.
@row Dòng ngoại lệ
E1 - Không phải người phụ trách: Hệ thống từ chối.
E2 - Trạng thái không cho phép hoặc đang có đề nghị hủy: Hệ thống hiển thị trạng thái mới nhất và không tạo lượt duyệt.
E3 - Thiếu điều kiện trình: Hệ thống liệt kê các mục còn thiếu (dịch vụ, khu vực, tệp đính kèm, bảng giá, khách hàng đồng ý bảng giá).
E4 - Khu vực của hạng mục đang tạm ngưng: Hệ thống chặn trình và chỉ rõ hạng mục.
E5 - Không có người duyệt bước đầu: Hệ thống báo phòng chưa có Trưởng phòng Kinh doanh.
E6 - Không lưu được: Hệ thống báo trình duyệt thất bại, không tạo lượt duyệt dở dang hoặc trùng.
E7 - Phụ lục khác đang được duyệt: Hệ thống chặn và hiển thị mã phụ lục đó.
E8 - Ngày phụ lục nằm ngoài thời hạn hợp đồng hoặc mốc gia hạn đã thay đổi: Hệ thống chỉ rõ lỗi, không tạo lượt duyệt.
