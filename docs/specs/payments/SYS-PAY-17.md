# Đặc tả use case SYS-PAY-17 – Tra cứu bảng thanh toán

Nguồn: Tra cứu bảng thanh toán (UC-SYS-10)

## Tên Use Case (SYS-PAY-17)

Tra cứu bảng thanh toán

## Tác nhân

Người dùng có quyền xem bảng thanh toán: Nhân viên Kế toán, Kế toán trưởng, thành viên Ban Giám đốc, Nhân viên Kinh doanh, Nhân viên Khai thác.

## Mục tiêu

Tìm bảng thanh toán thuộc phạm vi được phép và xem chi tiết số liệu, tiến độ phê duyệt, phiên ký và lịch sử để theo dõi, phối hợp và truy vết.

## Kích hoạt

Người dùng chọn "Danh sách bảng thanh toán", hoặc mở bảng từ thông báo, hồ sơ khách hàng hay hợp đồng.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền xem bảng thanh toán.

## Hậu điều kiện

- Hệ thống chỉ hiển thị bảng thanh toán và thông tin mà người dùng được phép xem.
- Không làm thay đổi dữ liệu, trạng thái bảng, người được giao hoặc lịch sử đã ghi nhận.

## Dòng cơ bản

1. Người dùng chọn "Danh sách bảng thanh toán".
2. Hệ thống xác định vai trò và phạm vi truy cập của người dùng.
3. Hệ thống hiển thị danh sách bảng thanh toán trong phạm vi được phép gồm mã bảng, khách hàng, hợp đồng, kỳ tính phí, tổng tiền, trạng thái, bước đang xử lý và thời điểm cập nhật; bảng có cảnh báo dữ liệu nguồn hoặc yêu cầu đang chờ được đánh dấu.
4. Người dùng nhập từ khóa hoặc lọc theo khách hàng, hợp đồng, kỳ tính phí, trạng thái.
5. Hệ thống hiển thị kết quả đáp ứng điều kiện trong phạm vi được phép.
6. Người dùng chọn một bảng thanh toán.
7. Hệ thống kiểm tra quyền xem bảng và truy xuất thông tin chi tiết.
8. Hệ thống hiển thị thông tin khách hàng tại thời điểm lập, hợp đồng, kỳ tính phí, các dòng dịch vụ, tiền thuế, tổng tiền; dữ liệu nguồn (phiên bản sản lượng, bảng giá); kết quả đối soát.
9. Hệ thống hiển thị tiến độ và lịch sử phê duyệt theo từng lượt: tuyến Duyệt kế toán → Phê duyệt, tình trạng từng bước (Chưa đến lượt, Chờ phân công, Chờ duyệt, Đã hoàn thành, Không thực hiện), người phân công, người được giao, quyết định, ý kiến và thời điểm.
10. Hệ thống hiển thị phiên ký, yêu cầu chỉnh sửa, yêu cầu hủy, bảng gốc hoặc bảng điều chỉnh liên quan, lịch sử trạng thái và các thao tác được phép theo vai trò và trạng thái bảng.

## Dòng thay thế

### A2 — Người dùng là Nhân viên Kinh doanh hoặc Nhân viên Khai thác (tại bước 2)

- Hệ thống chỉ hiển thị bảng thanh toán của khách hàng, hợp đồng thuộc phạm vi được xem và không hiển thị thao tác xử lý.
- Thông tin khách hàng trên bảng là thông tin lưu lúc lập, được phân biệt với hồ sơ khách hàng hiện tại.

### A5 — Không tìm thấy kết quả phù hợp (tại bước 5)

- Hệ thống thông báo không có bảng thanh toán đáp ứng điều kiện; người dùng có thể thay đổi hoặc xóa bộ lọc.

### A6 — Người dùng chỉ xem danh sách (tại bước 6)

- Người dùng không chọn bảng cụ thể. Use Case kết thúc trên màn hình danh sách.

### A8 — Bảng chưa từng được trình duyệt (tại bước 8)

- Hệ thống không hiển thị tiến độ phê duyệt như thể quy trình đã bắt đầu; bước 9 được bỏ qua.

### A9 — Bảng có nhiều lượt duyệt (tại bước 9)

- Hệ thống hiển thị danh sách lượt gồm thứ tự lượt, thời điểm trình và kết quả; người dùng chọn một lượt để xem bản đã trình và kết quả của lượt đó ở chế độ chỉ xem.

### A10 — Xem hoặc tải bản đã ký, bản phát hành (tại bước 10)

- Nếu bảng đã Ký hoàn tất hoặc Phát hành và người dùng có quyền, hệ thống cho xem hoặc tải bản đã ký, bản phát hành.

## Dòng ngoại lệ

### E2 – Người dùng không có quyền xem bảng thanh toán (tại bước 2)

- Hệ thống từ chối hiển thị danh sách và thông báo không đủ quyền. Use Case kết thúc.

### E5 – Không thể tải danh sách (tại bước 5)

- Hệ thống thông báo lỗi truy xuất dữ liệu, không hiển thị thông tin chưa được xác thực; người dùng có thể tải lại.

### E7.1 – Bảng ngoài phạm vi được xem (tại bước 7)

- Hệ thống từ chối truy cập và không cung cấp nội dung bảng; người dùng có thể quay lại danh sách.

### E7.2 – Bảng không tồn tại hoặc không tải được chi tiết (tại bước 7)

- Hệ thống thông báo không tìm thấy hoặc không thể tải thông tin; người dùng có thể thử lại hoặc chọn bảng khác.

### E10 – Yêu cầu sửa hoặc xóa lịch sử (tại bước 10)

- Hệ thống không cung cấp thao tác sửa, xóa lịch sử phê duyệt, phiên ký hoặc lịch sử trạng thái.
