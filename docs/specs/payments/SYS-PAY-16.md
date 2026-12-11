# Đặc tả use case SYS-PAY-16 – Phân công phê duyệt bảng thanh toán

Nguồn: Quy trình phê duyệt bảng thanh toán (US-PAY-04, US-PAY-05); phân công tương tự SYS-CTR-10

## Tên Use Case (SYS-PAY-16)

Phân công phê duyệt bảng thanh toán

## Tác nhân

- Kế toán trưởng (bước Duyệt kế toán).
- Giám đốc (bước Phê duyệt).

## Mục tiêu

Chỉ định đúng một người duyệt cho bước thuộc bộ phận mình khi bảng thanh toán tới bước đó, để chỉ người được giao mới xử lý bước (APR-01). Khác với hợp đồng, cả hai bước duyệt của bảng thanh toán đều được phân công qua Use Case này.

## Kích hoạt

Trưởng bộ phận nhận thông báo có bảng chờ phân công hoặc mở danh sách "Bảng thanh toán chờ phân công".

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và là trưởng bộ phận của bước: Kế toán trưởng với bước Duyệt kế toán, Giám đốc với bước Phê duyệt.
- Bước của bảng đang ở tình trạng Chờ phân công trong lượt duyệt hiện tại.

## Hậu điều kiện

- Thành công: bước có người được giao và chuyển sang Chờ duyệt; hệ thống ghi người phân công, thời điểm phân công và thông báo cho người được giao.
- Sau khi phân công, người được giao của bước không được thay đổi; chỉ người này được xử lý bước (APR-01).
- Thất bại: bước giữ tình trạng Chờ phân công.

## Dòng cơ bản

1. Trưởng bộ phận mở danh sách "Bảng thanh toán chờ phân công".
2. Hệ thống hiển thị các bảng có bước thuộc bộ phận đang chờ phân công, gồm mã bảng, khách hàng, hợp đồng, kỳ tính phí, tổng tiền, bước và thời điểm bảng tới bước.
3. Trưởng bộ phận chọn một bảng.
4. Hệ thống hiển thị tóm tắt bảng, kết quả các bước trước và danh sách người có thể giao: bước Duyệt kế toán gồm Nhân viên Kế toán đang hoạt động và Kế toán trưởng, trừ người lập và người trình bảng; bước Phê duyệt gồm thành viên Ban Giám đốc đang hoạt động, kể cả Giám đốc.
5. Trưởng bộ phận chọn một người và chọn "Phân công".
6. Hệ thống kiểm tra quyền phân công, bước còn ở tình trạng Chờ phân công, lượt duyệt còn hiệu lực và người được chọn hợp lệ.
7. Hệ thống lưu người được giao và thời điểm phân công, chuyển bước sang Chờ duyệt và ghi nhật ký.
8. Hệ thống thông báo cho người được giao và hiển thị "Phân công thành công".

## Dòng thay thế

### A5.1 — Tự nhận (tại bước 5)

- Trưởng bộ phận chọn "Tự nhận"; hệ thống giao bước cho chính người này.
- Tiếp tục bước 6.

### A5.2 — Không phân công (tại bước 5)

- Trưởng bộ phận đóng màn hình mà không phân công.
- Bước giữ tình trạng Chờ phân công và không bị bỏ qua. Use Case kết thúc.

## Dòng ngoại lệ

### E6.1 – Người dùng không phải trưởng bộ phận của bước (tại bước 6)

- Hệ thống từ chối thao tác và thông báo không đủ quyền; bước giữ nguyên.

### E6.2 – Bước đã được phân công (tại bước 6)

- Nếu bước đã được phân công trước đó hoặc đồng thời, hệ thống không phân công lại, không chuyển người được giao và hiển thị người đã được giao.

### E6.3 – Lượt duyệt đã kết thúc (tại bước 6)

- Nếu lượt duyệt đã kết thúc do yêu cầu chỉnh sửa, từ chối hoặc bảng đã bị hủy, hệ thống từ chối phân công.

### E6.4 – Người được chọn không hợp lệ (tại bước 6)

- Nếu người được chọn không còn hoạt động, không đúng bộ phận, vai trò của bước hoặc là người lập, người trình bảng, hệ thống báo lỗi và quay lại bước 4.

### E7 – Không thể lưu kết quả phân công (tại bước 7)

- Hệ thống thông báo phân công thất bại; bước giữ tình trạng Chờ phân công.

### E8 – Gửi thông báo cho người được giao thất bại (tại bước 8)

- Kết quả phân công được giữ nguyên; bảng hiển thị trong danh sách chờ duyệt của người được giao và hệ thống ghi nhận thông báo cần gửi lại (APR-07).
