# Đặc tả use case SYS-PAY-03 – Đối soát đơn giá và số liệu

Nguồn: US-PAY-03 – Đối soát đơn giá và số liệu

## Tên Use Case (SYS-PAY-03)

Đối soát đơn giá và số liệu

## Tác nhân

Nhân viên Kế toán.

## Mục tiêu

Đối chiếu đơn giá và ghi nhận xác nhận số liệu của khách hàng, để chỉ trình duyệt bảng thanh toán đã được các bên thống nhất.

## Kích hoạt

Người dùng chọn "Đối soát đơn giá và số liệu" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01), có quyền đối soát bảng thanh toán và là người lập bảng.
- Bảng thanh toán ở trạng thái Đã tính tiền và sản lượng đã được Phòng Khai thác xác nhận (SYS-PAY-02-02).
- Kỳ sản lượng đang khóa và không có thay đổi dữ liệu nguồn chưa xử lý.

## Hậu điều kiện

- Thành công: bảng chuyển sang Đã đối soát (Reconciled); hệ thống lưu người đối soát, thời điểm và ghi chú. Bảng sẵn sàng để trình duyệt (SYS-PAY-04).
- Có sai lệch: hệ thống lưu nội dung sai lệch; bảng giữ trạng thái Đã tính tiền cho đến khi được chỉnh sửa theo SYS-PAY-14.
- Chưa hoàn tất: bảng giữ trạng thái Đã tính tiền, các kết quả đã ghi nhận được giữ lại.

## Dòng cơ bản

1. Người dùng mở bảng thanh toán và chọn "Đối soát đơn giá và số liệu". Chức năng chỉ hiển thị khi bảng đủ điều kiện đối soát.
2. Hệ thống kiểm tra quyền, trạng thái bảng, kết quả xác nhận sản lượng, trạng thái khóa kỳ và cảnh báo thay đổi dữ liệu nguồn.
3. Hệ thống hiển thị từng dòng gồm đơn giá trên bảng, đơn giá theo bảng giá có hiệu lực của kỳ và kết quả khớp hoặc không khớp. Dòng không khớp được highlight. Bảng giá chỉ áp dụng cho kỳ sau không được dùng để so sánh (PAY-03).
4. Người dùng kiểm tra và chọn "Xác nhận đơn giá khớp".
5. Hệ thống kiểm tra mọi dòng đều khớp, lưu người xác nhận, thời điểm và cho phép gửi số liệu cho khách hàng.
6. Người dùng chọn "Gửi số liệu cho khách hàng"; hệ thống điền sẵn người liên hệ chính của khách hàng (có thể chọn người liên hệ khác hoặc sửa tên, email). Người dùng kiểm tra và chọn "Gửi số liệu".
7. Hệ thống kiểm tra lại dữ liệu đối soát, gửi email gồm dịch vụ, sản lượng, đơn giá, thành tiền, tiền thuế, tổng tiền cho người nhận và lưu người nhận, email, thời điểm gửi.
8. Sau khi khách hàng phản hồi, người dùng chọn "Khách hàng đồng ý số liệu" và nhập nội dung phản hồi (nếu có).
9. Hệ thống lưu kết quả phản hồi, người ghi nhận và thời điểm.
10. Người dùng nhập ghi chú đối soát (không bắt buộc) và chọn "Hoàn tất đối soát".
11. Hệ thống kiểm tra trạng thái bảng, trạng thái khóa kỳ, cảnh báo thay đổi dữ liệu nguồn và đủ ba điều kiện: Phòng Khai thác đã xác nhận sản lượng; đơn giá khớp; khách hàng đồng ý số liệu.
12. Hệ thống chuyển bảng sang Đã đối soát; lưu người đối soát, thời điểm, ghi chú, lịch sử trạng thái và hiển thị "Hoàn tất đối soát thành công".

## Dòng thay thế

### A2 — Tiếp tục đối soát còn dở (tại bước 2)

- Nếu đã có kết quả được lưu, hệ thống hiển thị kết quả đó và cho tiếp tục từ phần chưa hoàn thành.

### A3 — Dữ liệu nguồn thay đổi khi đang đối soát (tại bước 3)

- Khi kỳ sản lượng được khóa lại với phiên bản mới hoặc có bảng giá cập nhật có hiệu lực trong kỳ (có thể xảy ra từ bước 3 đến bước 11), hệ thống tạm dừng đối soát, highlight các dòng bị ảnh hưởng và thông báo cho Nhân viên Kế toán xử lý theo SYS-PAY-14 (A1).
- Nếu bảng được cập nhật, kết quả đối soát cũ không còn giá trị và phải thực hiện lại từ SYS-PAY-02-01; khi gửi lại yêu cầu xác nhận sản lượng, kết quả đơn giá và phản hồi của khách hàng trước đó được xóa. Nếu kết luận không cần điều chỉnh, các kết quả đã lưu được giữ và người dùng tiếp tục theo A2.

### A4 — Đơn giá không khớp (tại bước 4)

- Áp dụng khi có dòng không khớp hoặc người dùng nhận thấy đơn giá chưa đúng thỏa thuận với khách hàng.
- Người dùng nhập nội dung sai lệch và chọn "Ghi nhận đơn giá không khớp".
- Hệ thống lưu kết quả, không cho gửi số liệu cho khách hàng và hiển thị chức năng chuyển sang SYS-PAY-14. Use Case kết thúc.

### A8.1 — Khách hàng chưa phản hồi (tại bước 8)

- Người dùng có thể gửi lại số liệu từ bước 6 (khi chưa ghi nhận phản hồi) hoặc thoát và tiếp tục sau theo A2. Hệ thống không tự xem việc chưa phản hồi là đồng ý.

### A8.2 — Khách hàng chưa đồng ý số liệu (tại bước 8)

- Người dùng nhập nội dung chênh lệch và chọn "Khách hàng chưa đồng ý".
- Hệ thống lưu phản hồi, người ghi nhận, thời điểm và hiển thị chức năng chuyển sang SYS-PAY-14.
- Nếu phản hồi liên quan đến sản lượng đã khóa, xử lý theo SYS-PAY-14 (A4). Use Case kết thúc.

## Dòng ngoại lệ

### E2.1 – Người dùng không có quyền (tại bước 2)

- Người dùng không có quyền hoặc không phải người lập bảng: hệ thống không hiển thị chức năng, từ chối thao tác và giữ nguyên dữ liệu.

### E2.2 – Bảng chưa đủ điều kiện đối soát (tại bước 2)

- Bảng không ở Đã tính tiền hoặc sản lượng chưa được xác nhận: hệ thống nêu rõ nguyên nhân; nếu thiếu xác nhận sản lượng, hướng dẫn thực hiện SYS-PAY-02-01.

### E2.3 – Kỳ đang mở khóa hoặc còn thay đổi dữ liệu nguồn chưa xử lý (tại bước 2)

- Nếu kỳ đang mở khóa, hệ thống yêu cầu chờ khóa lại. Nếu còn thay đổi dữ liệu nguồn chưa xử lý, hướng dẫn xử lý theo SYS-PAY-14 (A1).

### E3 – Không tải được bảng giá để đối chiếu (tại bước 3)

- Hệ thống thông báo lỗi và không cho xác nhận đơn giá.

### E4 – Thiếu nội dung sai lệch đơn giá (tại A4, bước 4)

- Hệ thống yêu cầu nhập nội dung sai lệch và không lưu kết quả.

### E5 – Còn đơn giá không khớp hoặc không thể lưu kết quả (tại bước 5)

- Nếu còn dòng không khớp, hệ thống không cho xác nhận và yêu cầu xử lý theo A4.
- Nếu lưu thất bại, hệ thống thông báo lỗi và chưa cho gửi số liệu cho khách hàng.

### E7.1 – Thiếu thông tin liên hệ hoặc gửi số liệu thất bại (tại bước 7)

- Hệ thống thông báo lỗi, không ghi nhận đã gửi và cho phép gửi lại sau khi có thông tin hợp lệ.

### E7.2 – Dữ liệu đối soát đã thay đổi trước khi gửi (tại bước 7)

- Hệ thống không gửi số liệu cũ. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu dữ liệu nguồn thay đổi, xử lý theo A3; nếu bảng đã thay đổi, yêu cầu tải lại.

### E8 – Thiếu nội dung khi khách hàng chưa đồng ý (tại A8.2, bước 8)

- Hệ thống yêu cầu nhập nội dung chênh lệch và không lưu phản hồi.

### E9 – Không thể lưu phản hồi của khách hàng (tại bước 9)

- Hệ thống thông báo lỗi và không ghi nhận khách hàng đã đồng ý.

### E11.1 – Chưa đủ ba điều kiện hoàn tất (tại bước 11)

- Hệ thống chỉ rõ điều kiện còn thiếu và giữ bảng ở Đã tính tiền.

### E11.2 – Bảng hoặc dữ liệu sản lượng đã thay đổi (tại bước 11)

- Hệ thống không hoàn tất đối soát. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu dữ liệu nguồn thay đổi, xử lý theo A3; nếu bảng đã thay đổi, yêu cầu tải lại.

### E12 – Không thể cập nhật trạng thái (tại bước 12)

- Hệ thống thông báo lỗi, giữ bảng ở Đã tính tiền và không ghi nhận hoàn tất đối soát.
