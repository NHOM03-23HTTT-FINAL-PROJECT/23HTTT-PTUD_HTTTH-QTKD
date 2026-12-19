# Đặc tả use case SYS-PAY-07 – Ký bảng thanh toán

Nguồn: US-PAY-07 – Gửi ký điện tử và theo dõi phiên ký; gộp US-PAY-08 – Ký bảng thanh toán

## Tên Use Case (SYS-PAY-07)

Ký bảng thanh toán

## Tác nhân

- Nhân viên Kế toán: gửi ký, theo dõi phiên ký và gửi lại lời mời ký cho bảng thanh toán do mình lập.
- Kế toán trưởng: gửi ký, theo dõi phiên ký và gửi lại lời mời ký cho bảng thanh toán do mình lập.
- Giám đốc: ký đại diện công ty.
- Dịch vụ ký điện tử (giả lập): gửi yêu cầu ký và trả kết quả ký của khách hàng.

## Mục tiêu

Bảng thanh toán đã duyệt được Giám đốc ký đại diện công ty và đại diện khách hàng ký; trạng thái phiên ký được theo dõi riêng, tách khỏi phê duyệt (PAY-07). Ký điện tử là giả lập: hệ thống lưu kết quả ký và bản đã ký, không lưu chữ ký.

## Kích hoạt

Nhân viên Kế toán hoặc Kế toán trưởng chọn "Gửi ký" trên màn hình chi tiết bảng thanh toán. Người gửi ký phải là người lập bảng.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền tương ứng. Người gửi ký phải là người lập bảng thanh toán.
- Bảng thanh toán ở trạng thái Đã duyệt (PAY-06).
- Có thông tin đại diện khách hàng ký (họ tên, email).

## Hậu điều kiện

- Thành công: phiên ký hoàn tất, bản đã ký được lưu, bảng chuyển sang Ký hoàn tất (Signed) và người gửi ký được thông báo để phát hành (SYS-PAY-09).
- Giám đốc yêu cầu chỉnh sửa, khách hàng từ chối ký hoặc phiên ký thất bại: phiên ký kết thúc, bảng chuyển sang Yêu cầu sửa và số liệu đã duyệt được giữ nguyên (PAY-07).
- Gửi ký không thành công: bảng giữ trạng thái Đã duyệt, số liệu đã duyệt không thay đổi (APR-07).

## Dòng cơ bản

1. Người gửi ký mở bảng Đã duyệt và chọn "Gửi ký".
2. Hệ thống kiểm tra quyền gửi ký và xác minh người dùng là người lập bảng. Bảng phải ở trạng thái Đã duyệt, chưa có phiên ký đang chạy, không có thay đổi dữ liệu nguồn chưa xử lý và không có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt.
3. Hệ thống hiển thị hộp thoại gửi ký gồm thông tin bảng, người ký đại diện công ty là Giám đốc, đại diện khách hàng (họ tên, email) lấy từ thông tin khách hàng tại thời điểm lập.
4. Người gửi ký kiểm tra, bổ sung thông tin đại diện khách hàng nếu cần và chọn "Xác nhận gửi ký".
5. Hệ thống kiểm tra lại quyền gửi ký và thông tin người ký, tạo phiên ký với thứ tự Giám đốc → khách hàng, chuyển bảng sang Đang ký (Signing) và thông báo cho Giám đốc. Người gửi ký có thể theo dõi tiến độ và trạng thái gửi lời mời trên màn hình chi tiết phiên ký.
6. Giám đốc mở bảng từ thông báo hoặc danh sách "Bảng thanh toán chờ ký", xem nội dung đã duyệt và chọn "Ký".
7. Hệ thống kiểm tra người dùng là Giám đốc của phiên ký, phiên đang chờ công ty ký và nội dung khớp bản đã duyệt; ghi nhận Giám đốc đã ký, thời điểm ký và gửi yêu cầu ký cho đại diện khách hàng qua dịch vụ ký điện tử.
8. Dịch vụ ký điện tử trả kết quả đại diện khách hàng đã ký.
9. Hệ thống kiểm tra kết quả thuộc đúng phiên ký và chưa được ghi nhận; lưu bản đã ký, thời điểm khách hàng ký, chuyển phiên ký sang Hoàn tất và bảng sang Ký hoàn tất.
10. Hệ thống thông báo cho người gửi ký để phát hành (SYS-PAY-09) và hiển thị kết quả ký trên màn hình chi tiết bảng.

## Dòng thay thế

### A4 — Không gửi ký (tại bước 4)

- Người gửi ký chọn "Hủy" hoặc đóng hộp thoại. Hệ thống không tạo phiên ký và bảng giữ trạng thái Đã duyệt. Use Case kết thúc.

### A5 — Phát hiện sai sót hoặc không cần bảng khi đang ký (tại bước 5)

- Trong khi bảng Đang ký, Nhân viên Kế toán có thể thực hiện use case Lập yêu cầu chỉnh sửa (SYS-PAY-19) hoặc yêu cầu hủy (SYS-PAY-12).
- Trong khi yêu cầu chờ Giám đốc duyệt, hệ thống tạm dừng thao tác ký trên bảng; phiên ký được hủy khi Giám đốc duyệt yêu cầu (SYS-PAY-18 hoặc SYS-PAY-13).

### A6 — Giám đốc yêu cầu chỉnh sửa thay vì ký (tại bước 6)

- Giám đốc chọn "Yêu cầu chỉnh sửa" và nhập nội dung, lý do. Vì Giám đốc là người duyệt yêu cầu chỉnh sửa nên hệ thống ghi nhận ngay, không cần duyệt thêm.
- Hệ thống hủy phiên ký, chuyển bảng sang Yêu cầu sửa, giữ nguyên số liệu đã duyệt và thông báo cho người gửi ký để chỉnh sửa (SYS-PAY-14). Use Case kết thúc.

### A8 — Khách hàng từ chối ký hoặc phiên ký thất bại (tại bước 8)

- Dịch vụ ký điện tử trả kết quả từ chối, thất bại hoặc hết hạn kèm lý do.
- Hệ thống lưu kết quả và lý do, chuyển phiên ký sang Thất bại, chuyển bảng sang Yêu cầu sửa và giữ nguyên số liệu đã duyệt (PAY-07). Hệ thống thông báo cho người gửi ký và Giám đốc. Use Case kết thúc.

## Dòng ngoại lệ

### E2.1 – Người dùng không có quyền gửi ký (tại bước 2)

- Hệ thống từ chối nếu người dùng không có quyền gửi ký hoặc thao tác trên bảng do người khác lập. Bảng giữ nguyên trạng thái.

### E2.2 – Bảng không ở trạng thái Đã duyệt hoặc đã có phiên ký (tại bước 2)

- Hệ thống hiển thị trạng thái và phiên ký hiện có, không tạo thêm phiên ký.

### E2.3 – Còn cảnh báo dữ liệu nguồn hoặc yêu cầu đang chờ (tại bước 2)

- Hệ thống không cho gửi ký và nêu rõ cảnh báo, yêu cầu cần xử lý trước.

### E5.1 – Thiếu thông tin người ký (tại bước 5)

- Thiếu họ tên, email đại diện khách hàng hoặc không có Giám đốc đang hoạt động: hệ thống không tạo phiên ký và chỉ rõ thông tin còn thiếu.

### E5.2 – Không thể tạo phiên ký (tại bước 5)

- Hệ thống thông báo lỗi, giữ bảng ở Đã duyệt, không ảnh hưởng số liệu đã duyệt và cho phép gửi lại sau (APR-07).

### E7.1 – Người ký không phải Giám đốc của phiên ký (tại bước 7)

- Hệ thống từ chối thao tác ký; phiên ký giữ nguyên.

### E7.2 – Phiên ký không còn chờ ký hoặc bảng đã thay đổi (tại bước 7)

- Nếu phiên ký đã bị hủy, đang tạm dừng do yêu cầu chờ duyệt hoặc bảng không còn ở Đang ký, hệ thống không ghi nhận chữ ký và hiển thị tình trạng mới nhất.

### E7.3 – Gửi yêu cầu ký cho khách hàng thất bại (tại bước 7)

- Hệ thống giữ kết quả Giám đốc đã ký và phiên ký vẫn ở trạng thái Đang ký. Khi lời mời khách hàng gửi thất bại, người có quyền chọn "Gửi lại lời mời" trên phiên ký đang hoạt động (APR-07).
- Hệ thống kiểm tra lại quyền gửi ký. Chỉ Nhân viên Kế toán hoặc Kế toán trưởng đã lập bảng mới được gửi lại. Nếu hợp lệ, hệ thống đưa lời mời vào hàng đợi gửi lại trong cùng phiên ký.

### E9.1 – Kết quả ký được nhận nhiều lần (tại bước 9)

- Hệ thống chỉ ghi nhận lần đầu và không đổi trạng thái thêm.

### E9.2 – Kết quả không thuộc phiên ký đang chạy (tại bước 9)

- Nếu kết quả thuộc phiên đã hủy hoặc không xác định được phiên, hệ thống không cập nhật bảng và ghi nhận để kiểm tra.

### E9.3 – Không thể lưu kết quả ký (tại bước 9)

- Hệ thống giữ phiên ký ở Đang ký, không chuyển bảng sang Ký hoàn tất và cho phép xử lý lại kết quả.

### E10 – Gửi thông báo thất bại (tại bước 10)

- Kết quả ký đã lưu được giữ nguyên; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
