# Đặc tả use case SYS-PAY-01 – Lập bảng thanh toán

Nguồn: US-PAY-01 – Lập bảng thanh toán; gộp US-OUT-08 và US-PRC-12

## Tên Use Case (SYS-PAY-01)

Lập bảng thanh toán

## Tác nhân

Nhân viên Kế toán.

## Mục tiêu

Lập bảng thanh toán cho một hợp đồng trong một kỳ tính phí từ hợp đồng, sản lượng đã khóa và bảng giá có hiệu lực, để tính đúng phí dịch vụ phải thu. Bảng không được thiếu dòng dịch vụ hoặc dòng giá.

## Kích hoạt

- Người dùng chọn "Lập bảng thanh toán".
- Yêu cầu chỉnh sửa bảng thanh toán đã ký được Giám đốc duyệt (SYS-PAY-18) và cần lập bảng điều chỉnh.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền lập bảng thanh toán.

## Hậu điều kiện

- Thành công: bảng thanh toán ở trạng thái Đã tính tiền (Calculated), sẵn sàng để gửi xác nhận sản lượng (SYS-PAY-02-01).
- Bảng có đủ dòng dịch vụ theo sản lượng đã khóa, mỗi dòng có đơn giá; bảng lưu phiên bản sản lượng và bảng giá được dùng, đơn giá tại thời điểm tính phí (PAY-03) và thông tin khách hàng tại thời điểm lập.
- Dữ liệu sản lượng nguồn không thay đổi.
- Nếu đã tạo bảng nháp nhưng chưa xác nhận được kết quả tính tiền: bảng giữ trạng thái Nháp (Draft). Nếu không đủ điều kiện lập: không tạo bảng.

## Dòng cơ bản

1. Người dùng chọn "Lập bảng thanh toán".
2. Hệ thống hiển thị màn hình chọn khách hàng, hợp đồng và kỳ tính phí thuộc phạm vi được phân quyền; chỉ liệt kê khách hàng, hợp đồng và kỳ tính phí đạt các điều kiện ở bước 4.
3. Người dùng chọn khách hàng, hợp đồng và kỳ tính phí.
4. Hệ thống kiểm tra lại cho lựa chọn của người dùng: hợp đồng Có hiệu lực (Active) trong kỳ và có bảng giá Có hiệu lực (Effective) áp dụng cho hợp đồng trong kỳ (PAY-01); sản lượng của kỳ đã khóa (PAY-02); mọi dịch vụ, khu vực trong sản lượng đã khóa đều có đơn giá trong bảng giá; hợp đồng và kỳ này chưa có bảng thanh toán đang xử lý hoặc đã phát hành.
5. Hệ thống hiển thị ở chế độ chỉ đọc: số phiên bản sản lượng đã khóa, người khóa, thời điểm khóa; số lượng theo dịch vụ, khu vực (nếu có), đơn vị tính; đơn giá tương ứng của bảng giá có hiệu lực trong kỳ.
6. Người dùng kiểm tra dữ liệu và chọn "Lập bảng nháp".
7. Hệ thống kiểm tra lại điều kiện ở bước 4, tạo bảng ở trạng thái Nháp và lưu: tham chiếu phiên bản sản lượng đã khóa và bảng giá; mỗi dòng sản lượng đã khóa thành một dòng dịch vụ gồm dịch vụ, sản lượng tính phí, đơn giá, thành tiền = sản lượng tính phí × đơn giá; tiền thuế và tổng tiền; thông tin khách hàng tại thời điểm lập.
8. Hệ thống hiển thị bảng nháp gồm dòng dịch vụ, đơn giá và tổng tiền; nếu chưa đạt điều kiện ở bước 10, hệ thống chỉ rõ lỗi và chưa cho xác nhận.
9. Người dùng kiểm tra và chọn "Xác nhận kết quả tính tiền".
10. Hệ thống kiểm tra đủ dòng dịch vụ theo sản lượng đã khóa, mọi dòng có đơn giá và tổng tiền không âm (PAY-04); kỳ sản lượng vẫn đang khóa và không có thay đổi dữ liệu nguồn chưa xử lý.
11. Hệ thống chuyển bảng sang Đã tính tiền, ghi lịch sử trạng thái và hiển thị "Xác nhận kết quả tính tiền thành công".

## Dòng thay thế

### A1 — Lập bảng điều chỉnh từ yêu cầu chỉnh sửa đã duyệt (tại bước 1)

- Hệ thống điền sẵn và khóa khách hàng, hợp đồng, kỳ tính phí theo bảng gốc; tại bước 4 bỏ qua kiểm tra bảng đang xử lý hoặc đã phát hành đối với bảng gốc.
- Hệ thống dùng dữ liệu nguồn hiện hành: phiên bản sản lượng đã khóa mới nhất và bảng giá có hiệu lực của kỳ.
- Tại bước 7, hệ thống lưu tham chiếu đến bảng gốc; số liệu bảng gốc giữ nguyên.

### A4.1 — Đã có bảng thanh toán đang xử lý (tại bước 4)

- Kỳ tính phí không được liệt kê ở bước 2. Nếu bảng được tạo sau khi người dùng chọn, hệ thống thông báo và hiển thị liên kết mở bảng đã có để tiếp tục xử lý. Use Case kết thúc.

### A4.2 — Khách hàng đang Tạm ngưng (tại bước 4)

- Hệ thống hiển thị cảnh báo nhưng vẫn cho lập bảng đối với dịch vụ đã thực hiện theo hợp đồng và sản lượng đã khóa. Use Case tiếp tục bước 5.

### A6 — Người dùng không lập bảng nháp (tại bước 6)

- Người dùng thoát màn hình; hệ thống không tạo bảng. Use Case kết thúc.

### A8 — Dữ liệu nguồn thay đổi sau khi lập bảng nháp (tại bước 8)

- Khi kỳ sản lượng được khóa lại với phiên bản mới hoặc có bảng giá cập nhật có hiệu lực trong kỳ, hệ thống gắn cảnh báo "Dữ liệu nguồn đã thay đổi" và highlight các dòng bị ảnh hưởng.
- Người dùng xử lý theo SYS-PAY-14 (A1). Nếu cập nhật theo dữ liệu mới, người dùng xác nhận tính tiền trong SYS-PAY-14 và Use Case này kết thúc. Nếu kết luận không cần điều chỉnh, quay lại bước 8.

### A9 — Người dùng chưa xác nhận kết quả tính tiền (tại bước 9)

- Người dùng thoát màn hình; hệ thống giữ bảng ở Nháp. Người dùng có thể mở lại và tiếp tục từ bước 8.
- Nếu số liệu chưa đúng do dữ liệu nguồn, người dùng xử lý theo SYS-PAY-14 (A4). Use Case kết thúc.

## Dòng ngoại lệ

### E4.1 – Hợp đồng hoặc bảng giá không đủ điều kiện (tại bước 4)

- Hợp đồng không có hiệu lực hoặc không có bảng giá Effective áp dụng trong kỳ: hệ thống không liệt kê hợp đồng, kỳ tính phí đó ở bước 2 và thông báo cho Phòng Kinh doanh bổ sung. Nếu điều kiện thay đổi sau khi người dùng chọn, hệ thống không cho lập bảng và nêu rõ nguyên nhân.

### E4.2 – Kỳ sản lượng chưa khóa hoặc đang mở khóa để điều chỉnh (tại bước 4)

- Hệ thống không liệt kê kỳ tính phí đó ở bước 2. Nếu kỳ được mở khóa sau khi người dùng chọn, hệ thống không cho lập bảng và hướng dẫn đề nghị Phòng Khai thác hoàn tất xác nhận và khóa kỳ.

### E4.3 – Hợp đồng và kỳ đã có bảng thanh toán phát hành (tại bước 4)

- Trừ trường hợp A1, hệ thống không liệt kê kỳ tính phí đó ở bước 2 và không cho lập bảng mới; nếu có sai lệch, hướng dẫn lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) (PAY-05).

### E4.4 – Có dịch vụ chưa có đơn giá (tại bước 4)

- Hệ thống không liệt kê kỳ tính phí đó ở bước 2 và thông báo Nhân viên Kinh doanh lập bảng giá cập nhật, chỉ rõ dịch vụ, khu vực chưa có đơn giá. Nếu bảng giá thay đổi sau khi người dùng chọn, hệ thống không cho lập bảng và chỉ rõ dịch vụ, khu vực chưa có đơn giá. Không nhập đơn giá thủ công.

### E5 – Không tải được dữ liệu sản lượng hoặc bảng giá (tại bước 5)

- Hệ thống thông báo lỗi, không cho lập bảng nháp và cho phép thử lại.

### E7.1 – Dữ liệu thay đổi trước khi tạo bảng (tại bước 7)

- Hợp đồng, bảng giá, trạng thái khóa hoặc phiên bản sản lượng đã thay đổi, hoặc người khác vừa tạo bảng cho cùng hợp đồng và kỳ: hệ thống không tạo bảng và yêu cầu kiểm tra lại dữ liệu. Hệ thống không tạo hai bảng trùng nhau.

### E7.2 – Không thể tạo bảng nháp (tại bước 7)

- Hệ thống thông báo lỗi và không lưu dữ liệu dở dang.

### E10.1 – Thiếu dòng dịch vụ, đơn giá hoặc tổng tiền âm (tại bước 10)

- Hệ thống chỉ rõ lỗi, giữ bảng ở Nháp và quay lại bước 8 (PAY-04).

### E10.2 – Kỳ sản lượng đang mở khóa hoặc còn thay đổi dữ liệu nguồn chưa xử lý (tại bước 10)

- Nếu kỳ đang mở khóa, hệ thống giữ bảng ở Nháp và yêu cầu chờ kỳ được khóa lại.
- Nếu còn thay đổi dữ liệu nguồn chưa xử lý, xử lý theo A8.

### E11 – Không thể cập nhật trạng thái (tại bước 11)

- Hệ thống thông báo lỗi và giữ bảng ở Nháp.
