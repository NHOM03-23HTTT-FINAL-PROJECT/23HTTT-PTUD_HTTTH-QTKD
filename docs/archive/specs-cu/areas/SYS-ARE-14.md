# SYS-ARE-14 — Tra cứu bảng giá dịch vụ áp dụng theo khu vực

| Mục | Nội dung |
|---|---|
| Tác nhân | Nhân viên Kinh doanh; Nhân viên Kế toán. Trưởng phòng Kinh doanh và Ban Giám đốc đang có quyền xem bảng giá dùng cùng chức năng trong phạm vi hiện có. |
| Mục tiêu | Tra cứu bảng giá dịch vụ áp dụng tại một khu vực để biết đơn giá hiện hành, phục vụ lập bảng giá hoặc kiểm tra tính cước. (US-ARE-14 – Tra cứu bảng giá dịch vụ áp dụng theo khu vực) |
| Kích hoạt | Người dùng mở thẻ "Bảng giá dịch vụ" trên trang chi tiết khu vực. |

## Tiền điều kiện

- Người dùng đã đăng nhập và được xem khu vực.
- Người dùng có quyền xem bảng giá.

## Hậu điều kiện

- Hệ thống chỉ trả về bảng giá thuộc phạm vi được phép xem.
- Không làm thay đổi bảng giá, hợp đồng hoặc khu vực.

## Phạm vi dữ liệu

### Bảng giá theo người dùng

| Người dùng | Bảng giá được xem | Trạng thái |
|---|---|---|
| Nhân viên Kinh doanh | Bảng giá do mình phụ trách, thuộc hợp đồng mình phụ trách. | Đang áp dụng, Đã duyệt, Dự thảo, Bị thay thế, Hết hiệu lực. |
| Trưởng phòng Kinh doanh | Bảng giá thuộc hợp đồng của phòng mình quản lý. | Như trên. |
| Nhân viên Kế toán | Bảng giá của mọi khách hàng. | Đang áp dụng, Đã duyệt, Bị thay thế, Hết hiệu lực. |
| Ban Giám đốc | Bảng giá trong phạm vi phê duyệt hiện có. | Đang áp dụng, Đã duyệt, Bị thay thế, Hết hiệu lực. |

Bảng giá ở trạng thái Chờ duyệt, Đang duyệt, Yêu cầu chỉnh sửa, Bị từ chối hoặc Đã hủy không xuất hiện trong chức năng này.

### Gắn với khu vực

- Một bảng giá thuộc kết quả khi có ít nhất một dòng giá gắn đúng khu vực đang xem, hoặc có dòng giá theo dịch vụ mà hợp đồng thực hiện tại khu vực đó.
- Chỉ hiển thị các dòng giá áp dụng tại khu vực đang xem. Dòng giá của khu vực cha, khu vực con hoặc dịch vụ không gắn mặt bằng không được tính.

## Dòng cơ bản

1. Người dùng mở trang chi tiết khu vực và chọn thẻ "Bảng giá dịch vụ".
2. Hệ thống kiểm tra quyền xem khu vực, quyền xem bảng giá và xác định phạm vi theo bảng trên.
3. Hệ thống lấy các dòng giá của khu vực thuộc những bảng giá được phép xem.
4. Hệ thống hiển thị mỗi dòng giá trên một dòng, gồm:
   - mã bảng giá;
   - tên bảng giá, lấy theo tiêu đề hợp đồng của bảng giá;
   - khách hàng áp dụng (mã và tên);
   - loại dịch vụ;
   - đơn giá;
   - đơn vị tính;
   - thời hạn hiệu lực (từ ngày đến ngày);
   - trạng thái, dùng cùng tên gọi với phân hệ Bảng giá.
5. Hệ thống làm nổi bật các dòng thuộc phiên bản **Đang áp dụng** tại thời điểm tra cứu bằng nền dòng và nhãn trạng thái, đồng thời xếp lên đầu. Các dòng còn lại xếp theo ngày bắt đầu hiệu lực mới nhất trước.
6. Người dùng chọn mã bảng giá.
7. Hệ thống kiểm tra lại quyền và mở trang chi tiết bảng giá của phân hệ Quản lý Bảng giá. Use Case kết thúc.

## Dòng thay thế

### A1 — Lọc danh sách (bước 4)

- Người dùng lọc theo khách hàng, loại dịch vụ và khoảng thời gian hiệu lực (từ ngày, đến ngày). Các điều kiện có thể kết hợp.
- Danh sách chọn khách hàng và loại dịch vụ chỉ gồm giá trị có trong kết quả được phép xem.
- Khi lọc theo thời gian, hệ thống lấy bảng giá có thời hạn hiệu lực giao với khoảng đã chọn, tính cả hai ngày đầu mút. Người dùng có thể chỉ nhập một đầu mút.
- Nếu từ ngày sau đến ngày, hệ thống báo lỗi và chưa áp dụng điều kiện thời gian.
- Hệ thống cập nhật số dòng, giữ cách làm nổi bật ở bước 5 và cho phép xóa bộ lọc. Tiếp tục bước 6.

### A2 — Không có bảng giá (bước 3)

- Hệ thống thông báo "Không có bảng giá áp dụng tại khu vực trong phạm vi bạn được xem".
- Use Case kết thúc.

### A3 — Không có kết quả theo bộ lọc (A1)

- Hệ thống thông báo "Không có bảng giá đáp ứng điều kiện lọc" và cho phép xóa bộ lọc.

### A4 — Không có bảng giá đang áp dụng (bước 5)

- Hệ thống ghi "Hiện không có bảng giá đang áp dụng trong phạm vi bạn được xem" và vẫn hiển thị các dòng còn lại.

### A5 — Nhân viên Kế toán mở chi tiết bảng giá (bước 7)

- Hệ thống mở trang chi tiết ở chế độ chỉ xem; không hiển thị thao tác lập, sửa, gửi, trình duyệt hoặc hủy.

## Dòng ngoại lệ

### E1 — Không có quyền xem bảng giá (bước 2)

- Thẻ ghi "Bạn không có quyền xem bảng giá"; hệ thống không trả về dữ liệu bảng giá, kể cả số lượng. Các thẻ khác của khu vực vẫn sử dụng được.

### E2 — Khu vực không tồn tại hoặc không được xem (bước 2)

- Hệ thống thông báo không tìm thấy khu vực và không cung cấp dữ liệu bảng giá.

### E3 — Không thể tải danh sách (bước 3)

- Thẻ thông báo lỗi và cho phép tải lại, không hiển thị trạng thái danh sách trống. Các thẻ khác vẫn sử dụng được.

### E4 — Không thể mở chi tiết bảng giá (bước 7)

- Nếu bảng giá không còn thuộc phạm vi được xem, hệ thống thông báo không tìm thấy và không cung cấp dữ liệu.
- Nếu lỗi tải, hệ thống thông báo lỗi và cho phép tải lại.

## Quy tắc đồng bộ

- Thẻ tóm tắt "Bảng giá đang hiệu lực" trên trang khu vực và phần bảng giá khi xuất hồ sơ khu vực dùng cùng phạm vi dữ liệu và trạng thái như thẻ "Bảng giá dịch vụ". Người không có quyền xem bảng giá không nhận được số liệu hoặc nội dung bảng giá ở hai nơi này.

## Ngoài phạm vi

- Lập, sửa, duyệt, gửi hoặc hủy bảng giá.
- Tính cước và lập bảng thanh toán.
- Tổng hợp bảng giá của khu vực cha và khu vực con.
- Xuất riêng danh sách tra cứu.

## Đối chiếu tiêu chí chấp nhận

| Tiêu chí | Nội dung đáp ứng |
|---|---|
| AC-01 | Phạm vi dữ liệu; Dòng cơ bản bước 1–3. |
| AC-02 | Dòng cơ bản bước 4; bảng "Bảng giá theo người dùng". |
| AC-03 | Dòng cơ bản bước 5; A4. |
| AC-04 | A1, A3. |
| AC-05 | Dòng cơ bản bước 6–7; A5, E4. |

## Tái sử dụng và phần cần sửa

| Thành phần có sẵn | Cách dùng lại | Cần sửa |
|---|---|---|
| Thẻ "Bảng giá dịch vụ" trên trang chi tiết khu vực, gồm trạng thái đang tải, lỗi và tải lại | Giữ làm màn hình tra cứu. | Đổi cột sang theo dòng giá; thêm bộ lọc, làm nổi bật, liên kết, thông báo A2–A4; bỏ chú thích "Module Bảng giá chưa có trong prototype". |
| API bảng giá theo khu vực | Giữ đường dẫn và điều kiện gắn khu vực. | Trả mã bảng giá thật thay cho mã tự ghép; trả đúng trạng thái (hiện mọi bản không đang áp dụng đều thành "Đã duyệt"); thêm mã khách hàng, đơn giá, đơn vị tính; bỏ giá trị điền thay khi thiếu dữ liệu. |
| Quyền xem bảng giá đã cấp cho Kinh doanh, Kế toán, Ban Giám đốc | Dùng làm điều kiện xem. | API khu vực hiện chỉ kiểm tra quyền xem khu vực. |
| Phạm vi xem bảng giá của phân hệ Bảng giá | Dùng cho Kinh doanh và Ban Giám đốc, cả ở danh sách theo khu vực và trang chi tiết. | Bổ sung phạm vi cho Kế toán. |
| Tên gọi và màu trạng thái bảng giá | Dùng nguyên. | Bỏ bộ hai trạng thái riêng của thẻ khu vực. |
| Trang chi tiết bảng giá | Dùng làm đích liên kết. | Hiện yêu cầu quyền xem hợp đồng nên Kế toán không mở được; cho phép xem bằng quyền xem bảng giá trong phạm vi tương ứng. |
| Thẻ tóm tắt và xuất hồ sơ khu vực | Giữ nguyên bố cục. | Cập nhật theo "Quy tắc đồng bộ". |

## Điểm cần xác nhận

| # | Spec đang chọn | Lý do cần xác nhận |
|---|---|---|
| 1 | Nhân viên Kinh doanh chỉ xem bảng giá mình phụ trách. | Giữ đúng phạm vi hiện có. Nếu cần tra giá của mọi khách hàng tại khu vực thì phải mở rộng quyền. |
| 2 | Kế toán xem mọi khách hàng, không xem Dự thảo. | User story không quy định phạm vi; Dự thảo chưa dùng để tính cước. |
| 3 | Hiển thị thêm trạng thái Đã duyệt; ẩn các trạng thái chờ duyệt, từ chối, hủy. | AC-02 chỉ nêu Effective, Draft, Superseded, Expired. |
| 4 | Tên bảng giá lấy theo tiêu đề hợp đồng. | Bảng giá chưa có trường tên riêng. |
