# Đặc tả use case SYS-PAY-18 – Duyệt yêu cầu chỉnh sửa bảng thanh toán

Nguồn: US-PAY-14 – Chỉnh sửa bảng thanh toán (phần duyệt yêu cầu chỉnh sửa)

## Tên Use Case (SYS-PAY-18)

Duyệt yêu cầu chỉnh sửa bảng thanh toán

## Tác nhân

Giám đốc.

## Mục tiêu

Xem xét yêu cầu chỉnh sửa bảng thanh toán đã trình duyệt và quyết định duyệt hoặc không, để chỉ những chỉnh sửa được chấp thuận mới làm dừng quy trình duyệt, ký hoặc dẫn tới lập bảng điều chỉnh.

## Kích hoạt

Giám đốc nhận thông báo hoặc mở danh sách "Yêu cầu chỉnh sửa chờ duyệt".

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và là Giám đốc.
- Có yêu cầu chỉnh sửa ở tình trạng Chờ duyệt (SYS-PAY-19).

## Hậu điều kiện

- Duyệt, bảng chưa ký (Trình duyệt, Đã duyệt, Đang ký): lượt duyệt đang chạy dừng hoặc phiên ký bị hủy; bảng chuyển sang Yêu cầu sửa để Nhân viên Kế toán chỉnh sửa (SYS-PAY-14).
- Duyệt, bảng Ký hoàn tất hoặc Phát hành: nội dung đã ký giữ nguyên; Nhân viên Kế toán được thông báo lập bảng điều chỉnh (SYS-PAY-01, A1).
- Không duyệt: bảng giữ nguyên trạng thái và các thao tác bị tạm dừng được mở lại.
- Hệ thống lưu người duyệt, thời điểm, quyết định và ý kiến.

## Dòng cơ bản

1. Giám đốc mở danh sách "Yêu cầu chỉnh sửa chờ duyệt".
2. Hệ thống hiển thị các yêu cầu Chờ duyệt gồm mã bảng, khách hàng, kỳ tính phí, trạng thái bảng, người yêu cầu và thời điểm gửi.
3. Giám đốc chọn một yêu cầu.
4. Hệ thống kiểm tra người dùng là Giám đốc và yêu cầu còn Chờ duyệt.
5. Hệ thống hiển thị thông tin bảng, trạng thái, bước duyệt hoặc phiên ký đang chạy, nội dung và lý do yêu cầu, kết quả đối chiếu dữ liệu nguồn (nếu yêu cầu xuất phát từ cảnh báo).
6. Giám đốc nhập ý kiến và chọn "Duyệt yêu cầu".
7. Hệ thống kiểm tra ý kiến bắt buộc, yêu cầu còn Chờ duyệt và trạng thái bảng không thay đổi so với lúc gửi yêu cầu.
8. Hệ thống dừng lượt duyệt đang chạy (bảng Trình duyệt; các bước chưa thực hiện ghi "Không thực hiện") hoặc gửi yêu cầu hủy phiên ký sang dịch vụ ký điện tử và cập nhật phiên ký sang Đã hủy (bảng Đang ký).
9. Hệ thống chuyển bảng sang Yêu cầu sửa, chuyển yêu cầu sang Đã duyệt, lưu người duyệt, thời điểm và ý kiến.
10. Hệ thống thông báo cho người lập yêu cầu và người lập bảng (nếu khác người lập yêu cầu) chỉnh sửa bảng (SYS-PAY-14), thông báo cho người được giao duyệt (nếu có) rằng lượt duyệt đã dừng, hiển thị "Duyệt yêu cầu chỉnh sửa thành công".

## Dòng thay thế

### A6 — Không duyệt yêu cầu (tại bước 6)

- Giám đốc nhập lý do và chọn "Không duyệt".
- Hệ thống lưu quyết định, chuyển yêu cầu sang Không duyệt, bỏ tạm dừng, giữ nguyên trạng thái bảng và thông báo cho Nhân viên Kế toán.
- Nếu yêu cầu xuất phát từ cảnh báo dữ liệu nguồn, cảnh báo được mở lại để xử lý (SYS-PAY-14, A1). Use Case kết thúc.

### A8 — Bảng Ký hoàn tất hoặc Phát hành (tại bước 8)

- Hệ thống không thay đổi trạng thái và nội dung bảng đã ký; chuyển yêu cầu sang Đã duyệt, lưu người duyệt, thời điểm, ý kiến và bỏ tạm dừng.
- Hệ thống thông báo cho người lập yêu cầu và người lập bảng (nếu khác người lập yêu cầu) lập bảng điều chỉnh (SYS-PAY-01, A1). Use Case kết thúc.

## Dòng ngoại lệ

### E4.1 – Người dùng không phải Giám đốc (tại bước 4)

- Hệ thống từ chối thao tác; yêu cầu giữ tình trạng Chờ duyệt.

### E4.2 – Yêu cầu đã được xử lý (tại bước 4)

- Hệ thống hiển thị kết quả đã ghi nhận và không cho xử lý lại.

### E7.1 – Thiếu ý kiến hoặc lý do (tại bước 7)

- Hệ thống yêu cầu bổ sung và không ghi nhận quyết định (APR-03).

### E7.2 – Trạng thái bảng đã thay đổi (tại bước 7)

- Nếu bảng đã chuyển sang Ký hoàn tất, hệ thống thông báo cho Giám đốc; nếu Giám đốc xác nhận lại, xử lý theo A8.
- Nếu bảng đã Bị từ chối hoặc Đã hủy, hệ thống đóng yêu cầu ở tình trạng Không duyệt với ý kiến ghi rõ bảng đã bị từ chối hoặc bị hủy, thông báo cho người lập yêu cầu và không thay đổi bảng.

### E8 – Không hủy được phiên ký (tại bước 8)

- Hệ thống giữ bảng ở Đang ký, lưu yêu cầu đã duyệt là chờ xử lý lại và cho phép thử lại (APR-07).

### E9 – Không thể lưu quyết định (tại bước 9)

- Hệ thống thông báo lỗi, không ghi nhận quyết định dở dang; trạng thái bảng giữ nguyên.

### E10 – Gửi thông báo thất bại (tại bước 10)

- Kết quả đã lưu được giữ nguyên; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
