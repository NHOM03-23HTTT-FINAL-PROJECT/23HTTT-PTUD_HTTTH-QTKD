# Đặc tả use case SYS-PAY-19 – Lập yêu cầu chỉnh sửa bảng thanh toán

Nguồn: US-PAY-14 – Chỉnh sửa bảng thanh toán (phần lập yêu cầu chỉnh sửa)

## Tên Use Case (SYS-PAY-19)

Lập yêu cầu chỉnh sửa bảng thanh toán

## Tác nhân

Nhân viên Kế toán.

## Mục tiêu

Lập yêu cầu chỉnh sửa cho bảng thanh toán đã trình duyệt khi phát hiện sai sót, để Giám đốc xem xét. Bảng đã trình duyệt không được sửa trực tiếp; chỉ khi yêu cầu được duyệt (SYS-PAY-18) bảng mới được trả về chỉnh sửa hoặc được lập bảng điều chỉnh.

## Kích hoạt

- Nhân viên Kế toán chọn "Lập yêu cầu chỉnh sửa" trên màn hình chi tiết bảng thanh toán.
- Nhân viên Kế toán chọn lập yêu cầu từ cảnh báo "Dữ liệu nguồn đã thay đổi", từ kết quả kiểm tra bản đã ký khi phát hành hoặc từ phản hồi của khách hàng; luồng bắt đầu từ A1.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền lập yêu cầu chỉnh sửa bảng thanh toán.
- Bảng thanh toán ở trạng thái Trình duyệt, Đã duyệt, Đang ký, Ký hoàn tất hoặc Phát hành.

## Hậu điều kiện

- Thành công: yêu cầu được lưu ở tình trạng Chờ duyệt cùng người lập, thời điểm, trạng thái bảng lúc gửi, nguồn yêu cầu, các dòng liên quan, nội dung, lý do và căn cứ đính kèm; các thao tác duyệt, ký và phát hành trên bảng tạm dừng; Giám đốc được thông báo để duyệt (SYS-PAY-18).
- Trạng thái và số liệu bảng chưa thay đổi; bảng đã ký giữ nguyên nội dung đã ký.
- Trường hợp rút yêu cầu (A7): yêu cầu chuyển sang Đã rút và các thao tác bị tạm dừng được mở lại.
- Thất bại: không ghi nhận yêu cầu; bảng giữ nguyên trạng thái.

## Dòng cơ bản

1. Nhân viên Kế toán mở bảng thanh toán và chọn "Lập yêu cầu chỉnh sửa".
2. Hệ thống kiểm tra quyền; trạng thái bảng là Trình duyệt, Đã duyệt, Đang ký, Ký hoàn tất hoặc Phát hành; bảng chưa có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt; với bảng đã ký, bảng gốc chưa có bảng điều chỉnh đang xử lý.
3. Hệ thống hiển thị biểu mẫu "Yêu cầu chỉnh sửa" gồm thông tin bảng, trạng thái, bước duyệt hoặc phiên ký đang chạy, danh sách dòng dịch vụ để chọn dòng liên quan, ô chọn nguồn phát hiện (Kế toán tự rà soát, Cảnh báo dữ liệu nguồn thay đổi, Kiểm tra bản đã ký, Phản hồi của khách hàng), ô nhập nội dung sai sót, lý do và phần đính kèm căn cứ.
4. Người dùng chọn nguồn phát hiện, các dòng liên quan (nếu có), nhập nội dung sai sót, lý do, đính kèm căn cứ (nếu có) và chọn "Gửi yêu cầu".
5. Hệ thống kiểm tra nguồn phát hiện, nội dung và lý do bắt buộc; kiểm tra lại trạng thái bảng và chưa có yêu cầu khác đang chờ duyệt.
6. Hệ thống lưu yêu cầu ở tình trạng Chờ duyệt và tạm dừng các thao tác duyệt, ký và phát hành trên bảng.
7. Hệ thống thông báo cho Giám đốc duyệt yêu cầu (SYS-PAY-18), thông báo cho người được giao ở bước duyệt hiện tại (nếu có) rằng bảng đang tạm dừng, và hiển thị "Gửi yêu cầu chỉnh sửa thành công".

## Dòng thay thế

### A1.1 — Lập từ cảnh báo dữ liệu nguồn (tại bước 1)

- Người dùng chọn "Lập yêu cầu chỉnh sửa" trên cảnh báo "Dữ liệu nguồn đã thay đổi" (SYS-PAY-14, A1).
- Tại bước 3, hệ thống điền sẵn nguồn thay đổi, các dòng bị ảnh hưởng, giá trị cũ, giá trị mới, chênh lệch và số tiền dự kiến; người dùng bổ sung lý do. Tiếp tục bước 4.

### A1.2 — Lập từ kết quả kiểm tra bản đã ký (tại bước 1)

- Khi phát hành, bản đã ký thiếu chữ ký hoặc không khớp bản đã duyệt (SYS-PAY-09), người dùng chọn "Lập yêu cầu chỉnh sửa".
- Tại bước 3, hệ thống điền sẵn kết quả kiểm tra và nội dung không khớp. Tiếp tục bước 4.

### A1.3 — Lập từ phản hồi của khách hàng (tại bước 1)

- Khách hàng phản hồi sai lệch trên bảng đã ký hoặc đã phát hành; người dùng ghi nhận phản hồi và chọn "Lập yêu cầu chỉnh sửa".
- Tại bước 3, hệ thống gắn phản hồi làm căn cứ; người dùng chọn dòng liên quan và nhập nội dung. Tiếp tục bước 4.

### A3 — Bảng đã Ký hoàn tất hoặc Phát hành (tại bước 3)

- Biểu mẫu ghi rõ: nội dung đã ký được giữ nguyên; nếu yêu cầu được duyệt, sai lệch được xử lý bằng bảng điều chỉnh (SYS-PAY-01, A1).
- Nếu có dữ liệu nguồn mới, hệ thống hiển thị chênh lệch dự kiến giữa bảng gốc và dữ liệu hiện hành.

### A4 — Không gửi yêu cầu (tại bước 4)

- Người dùng chọn "Hủy" hoặc đóng biểu mẫu; hệ thống không lưu yêu cầu, bảng và cảnh báo (nếu có) giữ nguyên. Use Case kết thúc.

### A7 — Rút yêu cầu khi còn chờ duyệt (tại sau bước 7)

- Người lập yêu cầu mở yêu cầu đang Chờ duyệt, chọn "Rút yêu cầu" và nhập lý do.
- Hệ thống kiểm tra người dùng là người lập và yêu cầu còn Chờ duyệt; chuyển yêu cầu sang Đã rút, bỏ tạm dừng các thao tác trên bảng và thông báo cho Giám đốc.
- Nếu yêu cầu được lập từ cảnh báo dữ liệu nguồn, cảnh báo được mở lại để xử lý (SYS-PAY-14, A1). Use Case kết thúc.

## Dòng ngoại lệ

### E2.1 – Người dùng không có quyền (tại bước 2)

- Hệ thống không hiển thị chức năng, từ chối thao tác và giữ nguyên dữ liệu.

### E2.2 – Bảng chưa trình duyệt hoặc đang Yêu cầu sửa (tại bước 2)

- Bảng Nháp, Đã tính tiền, Đã đối soát hoặc Yêu cầu sửa không cần lập yêu cầu: hệ thống hướng dẫn người lập bảng chỉnh sửa trực tiếp theo SYS-PAY-14; người dùng khác được thông báo chỉ người lập bảng thanh toán được chỉnh sửa bảng này.

### E2.3 – Bảng Bị từ chối hoặc Đã hủy (tại bước 2)

- Hệ thống không cho lập yêu cầu; nếu vẫn cần thu phí, hướng dẫn lập bảng mới theo SYS-PAY-01.

### E2.4 – Đã có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt (tại bước 2)

- Hệ thống hiển thị yêu cầu đang chờ và không tạo thêm yêu cầu; nội dung bổ sung được gửi sau khi yêu cầu hiện tại được xử lý hoặc được rút (A7).

### E2.5 – Bảng gốc đã có bảng điều chỉnh đang xử lý (tại bước 2)

- Hệ thống hiển thị liên kết đến bảng điều chỉnh và không tạo thêm yêu cầu; sai lệch bổ sung được xử lý trên bảng điều chỉnh.

### E5.1 – Thiếu nguồn phát hiện, nội dung hoặc lý do (tại bước 5)

- Hệ thống yêu cầu bổ sung và không gửi yêu cầu.

### E5.2 – Trạng thái bảng thay đổi trong khi lập yêu cầu (tại bước 5)

- Bảng vừa chuyển trạng thái, bị hủy hoặc vừa có yêu cầu khác được gửi: hệ thống không lưu, hiển thị trạng thái mới nhất và yêu cầu kiểm tra lại. Nếu bảng vừa chuyển sang Ký hoàn tất, người dùng có thể gửi lại theo A3.

### E6 – Không thể lưu yêu cầu (tại bước 6)

- Hệ thống thông báo lỗi, không ghi nhận yêu cầu dở dang hoặc yêu cầu trùng; trạng thái bảng giữ nguyên và các thao tác không bị tạm dừng.

### E7.1 – Gửi thông báo thất bại (tại bước 7)

- Yêu cầu vẫn được lưu và hiển thị trong danh sách chờ duyệt của Giám đốc; hệ thống ghi nhận thông báo cần gửi lại (APR-07).

### E7.2 – Rút yêu cầu đã được xử lý (tại A7, sau bước 7)

- Giám đốc đã duyệt hoặc không duyệt yêu cầu: hệ thống hiển thị kết quả và không cho rút.
