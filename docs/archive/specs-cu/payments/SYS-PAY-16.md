# Đặc tả use case SYS-PAY-16 – Phân công phê duyệt bảng thanh toán

Nguồn: Quy trình phê duyệt bảng thanh toán (US-PAY-04, US-PAY-05); phân công tương tự SYS-CTR-10

## Tên Use Case (SYS-PAY-16)

Phân công phê duyệt bảng thanh toán

## Tác nhân

- Kế toán trưởng phân công hoặc tự nhận bước Duyệt kế toán.
- Phó Giám đốc và Tổng Giám đốc nhận trực tiếp bước duyệt hoặc ký duyệt theo tuyến đã lưu.

## Mục tiêu

Kế toán trưởng chỉ định đúng một người duyệt cho bước Duyệt kế toán của bảng do Nhân viên Kế toán lập. Hệ thống giao thẳng các bước Ban Giám đốc theo tuyến lưu khi trình duyệt. Chỉ người được giao mới được xử lý bước (APR-01).

## Kích hoạt

Kế toán trưởng nhận thông báo có bảng chờ phân công hoặc mở danh sách "Bảng thanh toán chờ phân công".

## Tiền điều kiện

- Kế toán trưởng đã đăng nhập (UC-CHUNG-01) và có quyền phân công.
- Bước Duyệt kế toán của bảng đang chờ phân công trong lượt duyệt hiện tại. Bảng không có đề nghị hủy đang chờ duyệt.

## Hậu điều kiện

- Thành công: bước có người được giao và chuyển sang Chờ duyệt; hệ thống ghi người phân công, thời điểm phân công và thông báo cho người được giao.
- Sau khi phân công, người được giao của bước không được thay đổi; chỉ người này được xử lý bước (APR-01).
- Thất bại: bước giữ tình trạng Chờ phân công.

## Dòng cơ bản

1. Kế toán trưởng mở danh sách "Bảng thanh toán chờ phân công".
2. Hệ thống hiển thị các bảng có bước Duyệt kế toán đang chờ phân công, gồm mã bảng, khách hàng, hợp đồng, kỳ tính phí, tổng tiền, bước và thời điểm bảng tới bước.
3. Kế toán trưởng chọn một bảng.
4. Hệ thống hiển thị tóm tắt bảng, kết quả các bước trước và danh sách Nhân viên Kế toán đang hoạt động và Kế toán trưởng đủ điều kiện, loại người lập và người trình bảng.
5. Kế toán trưởng chọn một người và chọn "Phân công".
6. Hệ thống kiểm tra quyền phân công, bước còn ở tình trạng Chờ phân công, lượt duyệt còn hiệu lực và người được chọn hợp lệ.
7. Hệ thống lưu người được giao và thời điểm phân công, chuyển bước sang Chờ duyệt và ghi nhật ký.
8. Hệ thống thông báo cho người được giao và hiển thị "Phân công thành công".

## Duyệt và ký duyệt ở Ban Giám đốc

Bảng do Kế toán trưởng lập đi thẳng đến Ban Giám đốc khi trình duyệt. Bảng do Nhân viên Kế toán lập chuyển tiếp sau khi hoàn tất bước Duyệt kế toán.

- Hợp đồng dưới 2 tỷ đồng. Phó Giám đốc ký duyệt.
- Hợp đồng từ 2 tỷ đồng trở lên. Phó Giám đốc duyệt trung gian, sau đó Tổng Giám đốc ký duyệt. Bảng giữ trạng thái Trình duyệt sau bước trung gian.
- Bước cuối hiển thị **Ký duyệt**, **Yêu cầu bổ sung** và **Từ chối**. Hai thao tác trả về cần lý do. **Ký duyệt** mở bảng trắng để ký đại diện công ty. Bảng chỉ chuyển sang Đã duyệt khi lưu chữ ký thành công.
- Người lập gửi bảng đã duyệt cho khách hàng ký. Phiên ký dùng lại chữ ký đại diện công ty đã lưu ở bước Ký duyệt.

## Dòng thay thế

### A5.1 — Tự nhận (tại bước 5)

- Kế toán trưởng chọn "Tự nhận"; hệ thống giao bước cho chính người này.
- Tiếp tục bước 6.

### A5.2 — Không phân công (tại bước 5)

- Kế toán trưởng đóng màn hình mà không phân công.
- Bước giữ tình trạng Chờ phân công và không bị bỏ qua. Use Case kết thúc.

## Dòng ngoại lệ

### E6.1 – Người dùng không có quyền phân công bước Duyệt kế toán (tại bước 6)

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
