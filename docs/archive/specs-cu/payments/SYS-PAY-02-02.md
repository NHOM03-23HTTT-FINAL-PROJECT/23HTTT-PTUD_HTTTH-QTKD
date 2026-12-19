# Đặc tả use case SYS-PAY-02-02 – Xác nhận sản lượng

Nguồn: US-PAY-02 – Đối soát sản lượng; thay cho US-PAY-15. Tách từ SYS-PAY-02-01 cùng SYS-PAY-02-01 – Gửi xác nhận sản lượng

## Tên Use Case (SYS-PAY-02-02)

Xác nhận sản lượng

## Tác nhân

Nhân viên Khai thác, Trưởng phòng Khai thác.

## Mục tiêu

Đối chiếu sản lượng tính phí trên bảng thanh toán với dữ liệu vận hành thực tế và xác nhận hoặc báo sai lệch, để khách hàng chỉ bị tính phí theo đúng sản lượng đã thực hiện.

## Kích hoạt

Nhân viên Khai thác mở yêu cầu xác nhận sản lượng từ thông báo hoặc danh sách chờ xác nhận sản lượng.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01), có quyền xác nhận sản lượng và là Nhân viên Khai thác đang được phân công khu vực có dòng trong bảng, hoặc Trưởng phòng Khai thác.
- Bảng thanh toán có yêu cầu xác nhận sản lượng ở kết quả "Chờ xác nhận" (SYS-PAY-02-01).

## Hậu điều kiện

- Thành công: hệ thống lưu kết quả "Đã xác nhận", người xác nhận, thời điểm và phiên bản sản lượng được xác nhận. Bảng giữ trạng thái Đã tính tiền, đủ điều kiện đối soát đơn giá và số liệu (SYS-PAY-03).
- Có sai lệch: hệ thống lưu kết quả "Có sai lệch", ghi chú và các dòng sai lệch; bảng chưa được xác nhận sản lượng và cần chỉnh sửa theo SYS-PAY-14.
- Use Case không làm thay đổi sản lượng trên bảng và dữ liệu sản lượng đã khóa.

## Dòng cơ bản

1. Nhân viên Khai thác mở yêu cầu từ thông báo hoặc danh sách chờ xác nhận sản lượng.
2. Hệ thống kiểm tra quyền và hiển thị từng dòng: dịch vụ, khu vực (nếu có), đơn vị tính, sản lượng tính phí, sản lượng đã khóa cùng số phiên bản, dữ liệu vận hành, chứng từ nguồn và chênh lệch. Dòng có chênh lệch được highlight.
3. Nhân viên Khai thác đối chiếu từng dòng với dữ liệu vận hành thực tế và chọn "Xác nhận sản lượng". Chức năng chỉ dùng được khi không còn dòng chênh lệch.
4. Hệ thống kiểm tra lại quyền, trạng thái bảng, trạng thái khóa kỳ, phiên bản sản lượng và chênh lệch của từng dòng; bảo đảm yêu cầu chưa được xử lý.
5. Hệ thống lưu kết quả "Đã xác nhận", người xác nhận, thời điểm và phiên bản sản lượng.
6. Hệ thống thông báo cho Nhân viên Kế toán đã gửi yêu cầu và hiển thị "Xác nhận sản lượng thành công".

## Dòng thay thế

### A1 — Dữ liệu nguồn thay đổi trước khi xác nhận (tại bước 1)

- Khi có bảng giá cập nhật có hiệu lực trong kỳ, hệ thống gắn cảnh báo trên bảng; yêu cầu xác nhận sản lượng vẫn được giữ.
- Khi kỳ được khóa lại với phiên bản mới, hệ thống đánh dấu yêu cầu đang chờ hoặc kết quả xác nhận cũ là không còn hiệu lực, không cho xác nhận và highlight các dòng thay đổi.
- Nhân viên Kế toán xử lý theo SYS-PAY-14 (A1). Nếu cập nhật bảng, phải gửi lại theo SYS-PAY-02-01 (A1). Nếu kết luận không cần điều chỉnh, hệ thống khôi phục kết quả xác nhận cũ; trường hợp chưa xác nhận thì gửi lại yêu cầu theo SYS-PAY-02-01.

### A3.1 — Sản lượng sai lệch (tại bước 3)

- Nhân viên Khai thác chọn "Báo sai lệch", chọn các dòng sai lệch (các dòng có chênh lệch được chọn sẵn) và nhập ghi chú.
- Hệ thống kiểm tra như bước 4 (không yêu cầu các dòng phải khớp), lưu kết quả "Có sai lệch", người báo, thời điểm và ghi chú; highlight các dòng liên quan, thông báo cho Nhân viên Kế toán và hiển thị chức năng chuyển sang SYS-PAY-14 cho Nhân viên Kế toán.
- Nếu bảng sai so với sản lượng đã khóa: Nhân viên Kế toán sửa bảng theo SYS-PAY-14.
- Nếu sản lượng đã khóa bị sai: Trưởng phòng Khai thác đề nghị mở khóa, điều chỉnh và khóa lại kỳ sản lượng. Sau khi khóa lại, bảng được xử lý theo SYS-PAY-14 (A1). Use Case kết thúc.

### A3.2 — Nhân viên Khai thác chưa xử lý xong (tại bước 3)

- Nhân viên Khai thác thoát màn hình; yêu cầu giữ kết quả "Chờ xác nhận" và có thể mở lại từ bước 1.

## Dòng ngoại lệ

### E2.1 – Nhân viên Khai thác không có quyền (tại bước 2)

- Người dùng không có quyền hoặc không được phân công khu vực của bảng: hệ thống không hiển thị yêu cầu trong danh sách, từ chối truy cập và giữ nguyên yêu cầu.

### E2.2 – Không tải được dữ liệu vận hành hoặc chứng từ (tại bước 2)

- Hệ thống thông báo lỗi và không cho xác nhận cho đến khi tải được dữ liệu để đối chiếu.

### E3 – Thiếu ghi chú hoặc chưa chọn dòng khi báo sai lệch (tại A3.1)

- Hệ thống yêu cầu nhập ghi chú, chọn ít nhất một dòng và không lưu kết quả "Có sai lệch".

### E4.1 – Yêu cầu đã được xử lý (tại bước 4)

- Hệ thống chỉ ghi nhận kết quả đầu tiên và hiển thị kết quả đó cho người thao tác sau.

### E4.2 – Bảng hoặc dữ liệu sản lượng đã thay đổi (tại bước 4)

- Hệ thống không lưu xác nhận. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu có phiên bản mới, xử lý theo A1; nếu bảng đã thay đổi, yêu cầu tải lại.

### E4.3 – Xác nhận khi còn dòng chênh lệch (tại bước 4)

- Hệ thống không cho xác nhận, highlight các dòng chênh lệch và yêu cầu báo sai lệch theo A3.1.

### E5 – Không thể lưu kết quả (tại bước 5)

- Hệ thống thông báo lỗi và giữ kết quả "Chờ xác nhận".

### E6 – Gửi thông báo cho Nhân viên Kế toán thất bại (tại bước 6)

- Kết quả đã lưu được giữ nguyên; hệ thống ghi nhận thông báo cần gửi lại (APR-07).
