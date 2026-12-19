@title SYS-CTR-06 – Xem chi tiết hợp đồng/phụ lục
@row Tên Use Case (SYS-CTR-06)
6. Xem chi tiết hợp đồng/phụ lục
@row Tác nhân
Người dùng có quyền xem hợp đồng.
@row Mục tiêu
Xem đầy đủ thông tin của một hợp đồng thuộc phạm vi được phân quyền để nắm nội dung, trạng thái và các tài liệu liên quan. (US-CTR-02 - Xem danh sách và thông tin hợp đồng theo quyền hạn)
@row Kích hoạt
Người dùng chọn một hợp đồng từ danh sách hợp đồng.
@row Tiền điều kiện
- Người dùng đã đăng nhập và có quyền xem hồ sơ.
- Hợp đồng tồn tại trong hệ thống và thuộc phạm vi truy cập của người dùng.
@row Hậu điều kiện
- Hệ thống hiển thị thông tin chi tiết của đúng hồ sơ được chọn.
- Không làm thay đổi dữ liệu hoặc trạng thái hồ sơ.
@row Dòng cơ bản
1. Người dùng chọn hợp đồng hoặc phụ lục.
2. Hệ thống kiểm tra quyền xem theo phạm vi và tải hồ sơ.
3. Hệ thống hiển thị mã, tiêu đề, trạng thái, khách hàng, loại hợp đồng.
4. Với hợp đồng, hệ thống hiển thị các mục: Khách hàng; Thông tin chung; Nội dung đang áp dụng (theo hợp đồng và phụ lục có hiệu lực, khi có); Phạm vi dịch vụ và khu vực thực hiện; Nội dung hợp đồng; Lịch sử thay đổi. Với phụ lục: hợp đồng gốc và nội dung điều chỉnh.
5. Hệ thống hiển thị khung bên: hồ sơ liên quan (bảng giá, phụ lục, sản lượng đã khóa), tiến độ phê duyệt, thông tin quản lý, liên hệ khách hàng (hợp đồng đã ký, đang hiệu lực, hết hiệu lực), tệp đính kèm.
6. Hệ thống hiển thị thao tác theo quyền và trạng thái: Chỉnh sửa, Gửi trình duyệt/Trình lại, Hủy hồ sơ, Gửi ký, Theo dõi ký kết, Xem nhật ký (người có quyền), Lập phụ lục, hủy hoặc chấm dứt hợp đồng, gia hạn.
@row Dòng thay thế
A1 – Không có tệp hoặc hồ sơ liên quan: Danh sách tương ứng để trống.
A2 – Khu vực thực hiện đang tạm ngưng: Hệ thống cảnh báo, hợp đồng giữ nguyên hiệu lực.
A3 – Hồ sơ Đã trình: Hệ thống báo hồ sơ bị khóa chỉnh sửa.
A4 – Hồ sơ Yêu cầu chỉnh sửa, Bị từ chối hoặc Đã hủy: Hệ thống hiển thị lý do tương ứng.
A5 – Chỉ có quyền xem: Hệ thống ẩn thao tác không được phép.
@row Dòng ngoại lệ
E1 – Không có quyền hoặc không tìm thấy hồ sơ: Hệ thống thông báo và không hiển thị dữ liệu.
E2 – Không tải được hồ sơ: Hệ thống báo lỗi và cho tải lại.
E3 – Không tải được nội dung áp dụng hoặc tệp: Hệ thống báo lỗi tại khu vực đó và cho thử lại.
