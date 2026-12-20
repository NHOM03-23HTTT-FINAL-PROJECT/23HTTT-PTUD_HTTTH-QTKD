# SYS-PAY-13 – Duyệt yêu cầu hủy bảng thanh toán

## Tác nhân

Thành viên Ban Giám đốc (Phó Giám đốc hoặc Tổng Giám đốc).

## Mục tiêu

Xem xét yêu cầu hủy bảng thanh toán và quyết định đồng ý hoặc không; bảng bị hủy không bị xóa mà được lưu lại cùng số liệu, lịch sử và lý do hủy để truy vết.

## Kích hoạt

Ban Giám đốc nhận thông báo hoặc mở danh sách "Đề nghị hủy chờ duyệt".

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và là Ban Giám đốc.

- Có yêu cầu hủy ở tình trạng Chờ duyệt (lập theo SYS-PAY-12).

## Hậu điều kiện

- Đồng ý: bảng chuyển sang Đã hủy (Cancelled); lượt duyệt đang chạy kết thúc, phiên ký đang chạy bị hủy; hệ thống lưu lý do, người yêu cầu, người duyệt, ý kiến và thời điểm; số liệu và lịch sử được giữ; hợp đồng và kỳ tính phí được lập bảng mới.

- Không đồng ý: bảng giữ nguyên trạng thái và tiếp tục quy trình đang dở.

- Thất bại: bảng và yêu cầu giữ nguyên trạng thái.

## Dòng cơ bản

1. Ban Giám đốc mở danh sách "Đề nghị hủy chờ duyệt" (khi trống hiển thị "Không có đề nghị hủy nào đang chờ duyệt.").

2. Hệ thống hiển thị các yêu cầu Chờ duyệt gồm mã bảng, khách hàng, kỳ tính phí, trạng thái bảng, người yêu cầu và thời điểm gửi.

3. Ban Giám đốc chọn một yêu cầu.

4. Hệ thống kiểm tra người dùng là Ban Giám đốc, yêu cầu còn Chờ duyệt và bảng vẫn ở trạng thái được phép hủy.

5. Hệ thống hiển thị thông tin bảng, trạng thái, bước duyệt hoặc phiên ký đang chạy, lý do hủy và tình trạng đã gửi số liệu cho khách hàng.

6. Ban Giám đốc chọn "Đồng ý hủy"; hệ thống mở hộp thoại để nhập "Ý kiến" (bắt buộc, tối đa 2000 ký tự) và xác nhận.

7. Hệ thống kiểm tra ý kiến bắt buộc, yêu cầu còn Chờ duyệt và bảng vẫn ở trạng thái được phép hủy.

8. Hệ thống kết thúc lượt duyệt đang chạy (nếu có); nếu bảng Đang ký, đóng phiên ký và email mời ký chưa gửi.

9. Hệ thống chuyển bảng sang Đã hủy, chuyển yêu cầu sang Đã duyệt, lưu lý do, người yêu cầu, người duyệt, ý kiến và thời điểm.

10. Hệ thống thông báo cho Nhân viên Kế toán và người được giao duyệt (nếu có), hiển thị "Đã đồng ý hủy" rồi trở về danh sách.

## Dòng thay thế

A6 — Ban Giám đốc không đồng ý hủy (tại bước 6)

- Ban Giám đốc chọn "Không đồng ý" và nhập ý kiến trong hộp thoại.

- Hệ thống lưu ý kiến, chuyển yêu cầu sang Không duyệt, bỏ tạm dừng, giữ nguyên trạng thái bảng, thông báo cho người đề nghị và người lập bảng, hiển thị "Đã không đồng ý hủy". Use Case kết thúc. A10 — Khách hàng đã nhận số liệu (tại bước 10)

- Nếu số liệu bảng đã được gửi cho khách hàng, hệ thống gửi thêm thông báo hủy bảng cho khách hàng.

## Dòng ngoại lệ

E4.1 – Người dùng không phải Ban Giám đốc (tại bước 4)

- Hệ thống từ chối thao tác; yêu cầu giữ tình trạng Chờ duyệt.

E4.2 – Yêu cầu đã được xử lý hoặc bảng không còn được phép hủy (tại bước 4)

- Nếu yêu cầu đã được xử lý hoặc bảng đã Phát hành, Bị từ chối, Đã hủy, hệ thống không hủy bảng, hiển thị tình trạng mới nhất và đóng yêu cầu khi cần.

E7 – Thiếu ý kiến (tại bước 7)

- Hệ thống yêu cầu bổ sung và không ghi nhận quyết định (APR-03).

E8 – Phiên ký đang chạy (tại bước 8)

- Phiên ký được đóng ngay trong hệ thống cùng giao dịch hủy bảng, không gọi dịch vụ ký bên ngoài, nên không có trạng thái chờ xử lý lại.

E9 – Không thể cập nhật trạng thái bảng (tại bước 9)

- Hệ thống thông báo hủy thất bại, không ghi nhận lần hủy dở dang; bảng giữ trạng thái đã lưu.

E10 – Gửi thông báo thất bại (tại bước 10)

- Email báo hủy cho khách hàng được gửi nền sau khi lưu; gửi lỗi thì bảng vẫn Đã hủy và email được tự gửi lại (APR-07).
