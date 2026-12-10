# Đặc tả use case SYS-PAY-02 – Đối soát sản lượng

Nguồn: US-PAY-02 – Đối soát sản lượng; thay cho US-PAY-15

## Tên Use Case (SYS-PAY-02)

Đối soát sản lượng

## Tác nhân

- Nhân viên Kế toán: gửi yêu cầu đối soát.
- Nhân viên Khai thác: đối chiếu và xác nhận sản lượng.

## Mục tiêu

Đối chiếu sản lượng tính phí trên bảng thanh toán với dữ liệu vận hành thực tế, để khách hàng chỉ bị tính phí theo đúng sản lượng đã thực hiện.

## Kích hoạt

Nhân viên Kế toán chọn "Gửi đối soát sản lượng" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền tương ứng.
- Bảng thanh toán ở trạng thái Đã tính tiền.
- Kỳ sản lượng đang khóa và không có thay đổi dữ liệu nguồn chưa xử lý.

## Hậu điều kiện

- Thành công: hệ thống lưu kết quả xác nhận, người xác nhận, thời điểm và phiên bản sản lượng được xác nhận. Bảng giữ trạng thái Đã tính tiền, đủ điều kiện đối soát đơn giá và số liệu (SYS-PAY-03).
- Có sai lệch: hệ thống lưu ghi chú sai lệch; bảng chưa được xác nhận sản lượng và cần chỉnh sửa theo SYS-PAY-14.
- Use Case không làm thay đổi sản lượng trên bảng và dữ liệu sản lượng đã khóa.

## Dòng cơ bản

1. Nhân viên Kế toán mở bảng thanh toán và chọn "Gửi đối soát sản lượng".
2. Hệ thống kiểm tra quyền của Nhân viên Kế toán, trạng thái bảng, trạng thái khóa kỳ và cảnh báo thay đổi dữ liệu nguồn.
3. Hệ thống lưu yêu cầu, ghi kết quả đối soát sản lượng là "Chờ xác nhận" và thông báo cho Nhân viên Khai thác có quyền xử lý.
4. Nhân viên Khai thác mở yêu cầu từ thông báo hoặc danh sách chờ đối soát.
5. Hệ thống kiểm tra quyền và hiển thị từng dòng: dịch vụ, khu vực (nếu có), đơn vị tính, sản lượng tính phí, sản lượng đã khóa cùng số phiên bản, dữ liệu vận hành, chứng từ nguồn và chênh lệch. Dòng có chênh lệch được highlight.
6. Nhân viên Khai thác đối chiếu từng dòng với dữ liệu vận hành thực tế và chọn "Xác nhận sản lượng".
7. Hệ thống kiểm tra lại quyền, trạng thái bảng, trạng thái khóa kỳ, phiên bản sản lượng và chênh lệch của từng dòng; bảo đảm yêu cầu chưa được xử lý.
8. Hệ thống lưu kết quả "Đã xác nhận", người xác nhận, thời điểm và phiên bản sản lượng.
9. Hệ thống thông báo cho Nhân viên Kế toán và hiển thị "Xác nhận sản lượng thành công".

## Dòng thay thế

### A1 — Đối soát lại sau khi chỉnh sửa (tại bước 1)

- Sau khi bảng được chỉnh sửa và tính tiền lại (SYS-PAY-14), kết quả đối soát cũ không còn giá trị.
- Nhân viên Kế toán gửi lại yêu cầu; Nhân viên Khai thác thực hiện lại từ bước 4 trên số liệu mới. Không cần một chức năng xác nhận riêng khi chỉnh sửa.

### A4 — Dữ liệu nguồn thay đổi trước khi xác nhận (tại bước 4)

- Khi có bảng giá cập nhật có hiệu lực trong kỳ, hệ thống gắn cảnh báo trên bảng; yêu cầu đối soát sản lượng vẫn được giữ.
- Khi kỳ được khóa lại với phiên bản mới, hệ thống đóng yêu cầu đang chờ hoặc đánh dấu kết quả xác nhận cũ chưa được sử dụng; highlight các dòng thay đổi và thông báo cho Nhân viên Kế toán, Nhân viên Khai thác.
- Nhân viên Kế toán xử lý theo SYS-PAY-14 (A1). Nếu cập nhật bảng, phải gửi đối soát lại theo A1. Nếu kết luận không cần điều chỉnh, hệ thống khôi phục kết quả xác nhận cũ; trường hợp chưa xác nhận thì gửi lại yêu cầu từ bước 1.

### A6.1 — Sản lượng sai lệch (tại bước 6)

- Nhân viên Khai thác chọn dòng sai lệch, nhập ghi chú và chọn "Báo sai lệch".
- Hệ thống kiểm tra như bước 7 (không yêu cầu các dòng phải khớp), lưu kết quả "Có sai lệch", người báo, thời điểm và ghi chú; highlight các dòng liên quan, thông báo cho Nhân viên Kế toán và hiển thị chức năng chuyển sang SYS-PAY-14.
- Nếu bảng sai so với sản lượng đã khóa: Nhân viên Kế toán sửa bảng theo SYS-PAY-14.
- Nếu sản lượng đã khóa bị sai: Trưởng phòng Khai thác đề nghị mở khóa, điều chỉnh và khóa lại kỳ sản lượng. Sau khi khóa lại, bảng được xử lý theo SYS-PAY-14 (A1). Use Case kết thúc.

### A6.2 — Nhân viên Khai thác chưa xử lý xong (tại bước 6)

- Nhân viên Khai thác thoát màn hình; yêu cầu giữ kết quả "Chờ xác nhận" và có thể mở lại từ bước 4.

## Dòng ngoại lệ

### E2.1 – Nhân viên Kế toán không có quyền (tại bước 2)

- Hệ thống từ chối gửi và giữ nguyên dữ liệu.

### E2.2 – Bảng hoặc kỳ sản lượng không đủ điều kiện đối soát (tại bước 2)

- Bảng không ở Đã tính tiền, kỳ đang mở khóa hoặc còn thay đổi dữ liệu nguồn chưa xử lý: hệ thống không gửi yêu cầu và nêu rõ nguyên nhân.

### E2.3 – Đã có yêu cầu đang chờ hoặc kết quả còn hiệu lực (tại bước 2)

- Hệ thống hiển thị yêu cầu hoặc kết quả hiện có và không tạo thêm yêu cầu.

### E3.1 – Không thể lưu yêu cầu đối soát (tại bước 3)

- Hệ thống thông báo lỗi, không gửi yêu cầu và cho phép thử lại.

### E3.2 – Gửi thông báo cho Nhân viên Khai thác thất bại (tại bước 3)

- Yêu cầu vẫn được lưu và hiển thị trong danh sách chờ đối soát; hệ thống ghi nhận thông báo cần gửi lại (APR-07).

### E5.1 – Nhân viên Khai thác không có quyền (tại bước 5)

- Hệ thống từ chối truy cập và giữ nguyên yêu cầu.

### E5.2 – Không tải được dữ liệu vận hành hoặc chứng từ (tại bước 5)

- Hệ thống thông báo lỗi và không cho xác nhận cho đến khi tải được dữ liệu để đối chiếu.

### E6 – Thiếu ghi chú khi báo sai lệch (tại A6.1, bước 6)

- Hệ thống yêu cầu nhập ghi chú và không lưu kết quả "Có sai lệch".

### E7.1 – Yêu cầu đã được xử lý (tại bước 7)

- Hệ thống chỉ ghi nhận kết quả đầu tiên và hiển thị kết quả đó cho người thao tác sau.

### E7.2 – Bảng hoặc dữ liệu sản lượng đã thay đổi (tại bước 7)

- Hệ thống không lưu xác nhận. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu có phiên bản mới, xử lý theo A4; nếu bảng đã thay đổi, yêu cầu tải lại.

### E7.3 – Xác nhận khi còn dòng chênh lệch (tại bước 7)

- Hệ thống không cho xác nhận, highlight các dòng chênh lệch và yêu cầu báo sai lệch theo A6.1.

### E8 – Không thể lưu kết quả đối soát (tại bước 8)

- Hệ thống thông báo lỗi và giữ kết quả "Chờ xác nhận".

### E9 – Gửi thông báo cho Nhân viên Kế toán thất bại (tại bước 9)

- Kết quả đã lưu được giữ nguyên; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
