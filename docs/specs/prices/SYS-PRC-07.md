# SYS-PRC-07 — Hủy bảng giá dự thảo

Nguồn: US-PRC-03 – Hủy bảng giá dự thảo (UC-PRC-07; UC-PRC-01 A6; UC-PRC-02 A4; UC-PRC-05 A7, A8.1; UC-PRC-06 A6)

| Mục | Nội dung |
|---|---|
| Tên UC | Hủy bảng giá dự thảo |
| Use case ID | SYS-PRC-07 |
| Tác nhân | Nhân viên Kinh doanh phụ trách bảng giá. |
| Mục tiêu | Hủy bảng giá chưa được duyệt khi hai bên không thống nhất được giá, để đóng hồ sơ, lưu lại lý do và báo cho khách hàng bảng giá dự thảo không còn giá trị. (US-PRC-03 – Hủy bảng giá dự thảo) |
| Kích hoạt | Người dùng chọn "Hủy bảng giá" trên màn hình chi tiết bảng giá. |

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và là người phụ trách bảng giá.
- Bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối (US-PRC-03, AC-01).

## Hậu điều kiện

- Thành công: bảng giá chuyển sang Đã hủy, không được sửa hay trình duyệt; nội dung và lịch sử được giữ nguyên (AC-04).
- Hệ thống lưu lý do, người hủy và thời điểm hủy; khách hàng được thông báo bảng giá dự thảo không còn giá trị (AC-05).
- Đối tượng áp dụng của bảng giá không còn bị chiếm bởi bảng giá chưa duyệt, nên lập được bảng giá mới hoặc phiên bản mới (AC-06).
- Thất bại: bảng giá giữ nguyên trạng thái.

## Dòng cơ bản

1. Người dùng mở màn hình chi tiết bảng giá do mình phụ trách.
2. Người dùng chọn "Hủy bảng giá".
3. Hệ thống kiểm tra người dùng là người phụ trách và bảng giá đang ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối.
4. Hệ thống hiển thị hộp thoại xác nhận gồm mã bảng giá, khách hàng, hợp đồng, phạm vi áp dụng, thời gian hiệu lực, cảnh báo "Bảng giá bị hủy sẽ không thể chỉnh sửa hoặc trình duyệt", ô nhập lý do và các lựa chọn "Xác nhận hủy" hoặc "Không".
5. Người dùng nhập lý do hủy và chọn "Xác nhận hủy".
6. Hệ thống kiểm tra lại quyền, trạng thái và lý do hủy (AC-03).
7. Hệ thống chuyển bảng giá sang Đã hủy, khóa chỉnh sửa và trình duyệt, giữ nguyên nội dung và lịch sử.
8. Hệ thống ghi nhận người hủy, thời điểm và lý do hủy.
9. Hệ thống gửi thông báo cho khách hàng rằng bảng giá dự thảo không còn giá trị.
10. Hệ thống hiển thị thông báo **"Hủy bảng giá thành công"**.

## Dòng thay thế

### A1 — Người dùng không xác nhận hủy (bước 5)

- Người dùng chọn "Không" hoặc đóng hộp thoại.
- Hệ thống không đổi trạng thái, không ghi nhận lần hủy. Use Case kết thúc.

### A2 — Bảng giá Bị từ chối không trình lại (bước 1)

- Màn hình chi tiết của bảng giá Bị từ chối hiển thị lý do từ chối và nhắc người dùng hủy để đóng hồ sơ nếu không trình lại (AC-06).
- Người dùng thực hiện hủy theo dòng cơ bản; sau khi hủy, đối tượng áp dụng được lập bảng giá mới (US-PRC-01, AC-07) hoặc phiên bản mới (US-PRC-13, AC-02).

### A3 — Hợp đồng bị hủy hoặc chấm dứt (hệ thống tự thực hiện)

- Khi hợp đồng của bảng giá chuyển sang Đã hủy hoặc chấm dứt, hệ thống tự hủy các bảng giá chưa được duyệt của hợp đồng đó với lý do "Hợp đồng bị hủy/chấm dứt" (US-PRC-16, AC-05).
- Bảng giá đang Chờ duyệt được kết thúc lượt duyệt và chuyển sang Đã hủy mà không cần rút.
- Hệ thống thực hiện từ bước 7 đến bước 9 và thông báo cho Nhân viên Kinh doanh phụ trách.

### A4 — Khách hàng chưa từng nhận bảng giá (bước 9)

- Nếu bảng giá chưa từng được gửi cho khách hàng, hệ thống bỏ qua bước 9.

## Dòng ngoại lệ

### E1 — Người dùng không phải người phụ trách bảng giá

- Hệ thống từ chối hủy và thông báo không đủ quyền; bảng giá giữ nguyên trạng thái.

### E2 — Bảng giá đang Chờ duyệt

- Hệ thống từ chối hủy và hướng dẫn rút hồ sơ trước (SYS-PRC-10), trừ trường hợp A3.

### E3 — Bảng giá Đã duyệt hoặc Đang áp dụng

- Hệ thống từ chối hủy (AC-02); nếu cần thay đổi giá, người dùng tạo phiên bản mới (SYS-PRC-05).
- Với bảng giá Bị thay thế, Hết hiệu lực hoặc Đã hủy, hệ thống hiển thị trạng thái hiện tại và không ghi nhận thêm lần hủy.

### E4 — Thiếu lý do hủy

- Hệ thống yêu cầu nhập lý do, giữ nguyên trạng thái và không hoàn tất thao tác hủy.

### E5 — Không thể cập nhật trạng thái bảng giá

- Hệ thống thông báo hủy thất bại, không ghi nhận lần hủy dở dang; bảng giá giữ trạng thái đã lưu.

### E6 — Gửi thông báo cho khách hàng thất bại

- Bảng giá vẫn ở trạng thái Đã hủy; hệ thống ghi nhận thông báo cần gửi lại và báo cho người dùng.
