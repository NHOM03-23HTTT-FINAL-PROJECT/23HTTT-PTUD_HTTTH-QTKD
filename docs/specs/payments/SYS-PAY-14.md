# Đặc tả use case SYS-PAY-14 – Chỉnh sửa bảng thanh toán

Nguồn: US-PAY-14 – Chỉnh sửa bảng thanh toán; gộp US-OUT-12 tại A1

## Tên Use Case (SYS-PAY-14)

Chỉnh sửa bảng thanh toán

## Tác nhân

Nhân viên Kế toán.

## Mục tiêu

Chỉnh sửa bảng thanh toán khi có sai sót, bị trả về hoặc dữ liệu nguồn thay đổi, để số liệu đúng trước khi trình duyệt lại. Bảng chưa trình duyệt hoặc đang Yêu cầu sửa được sửa trực tiếp; bảng đã trình duyệt chỉ được lập yêu cầu chỉnh sửa và chờ Giám đốc duyệt.

## Kích hoạt

- Người dùng chọn "Chỉnh sửa" trên màn hình chi tiết bảng thanh toán.
- Dữ liệu nguồn của bảng thay đổi trong kỳ tính phí: kỳ sản lượng được khóa lại với phiên bản mới hoặc có bảng giá cập nhật có hiệu lực trong kỳ; luồng bắt đầu từ A1.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền chỉnh sửa bảng thanh toán.
- Bảng ở trạng thái Nháp, Đã tính tiền, Đã đối soát hoặc Yêu cầu sửa (sửa trực tiếp); hoặc Trình duyệt, Đã duyệt, Đang ký, Ký hoàn tất, Phát hành (lập yêu cầu chỉnh sửa, A2).
- Riêng A1: hệ thống tự phát hiện bảng bị ảnh hưởng ở mọi trạng thái, trừ Bị từ chối, Đã hủy và bảng gốc đã có bảng điều chỉnh được phát hành.

## Hậu điều kiện

- Thành công: số liệu mới được lưu, phí được tính lại và bảng chuyển sang Đã tính tiền. Kết quả tính tiền và đối soát trước đó không còn giá trị; bảng phải đối soát lại từ SYS-PAY-02-01 và trình duyệt lại bằng lượt duyệt mới.
- Đã lưu nhưng chưa xác nhận lại tính tiền: bảng ở trạng thái Nháp.
- Trường hợp A2: yêu cầu chỉnh sửa được lưu ở tình trạng Chờ duyệt và chờ Giám đốc duyệt (SYS-PAY-18); trạng thái và số liệu bảng chưa thay đổi.
- Trường hợp A1: kết quả đối chiếu dữ liệu nguồn cũ và mới cùng cách xử lý được lưu để truy vết.
- Thất bại: số liệu và trạng thái trước đó được giữ nguyên.

## Dòng cơ bản

1. Người dùng mở bảng thanh toán và chọn "Chỉnh sửa".
2. Hệ thống kiểm tra quyền và trạng thái bảng: Nháp, Đã tính tiền, Đã đối soát hoặc Yêu cầu sửa.
3. Hệ thống hiển thị lý do cần sửa (ghi chú đối soát, phản hồi khách hàng, ý kiến người duyệt, nội dung yêu cầu chỉnh sửa đã duyệt, kết quả ký hoặc cảnh báo dữ liệu nguồn, nếu có), các dòng dịch vụ và dữ liệu nguồn đang dùng: phiên bản sản lượng đã khóa, bảng giá.
4. Người dùng chọn "Cập nhật theo dữ liệu nguồn"; hệ thống lấy lại dòng dịch vụ theo phiên bản sản lượng đã khóa hiện hành và đơn giá theo bảng giá có hiệu lực của kỳ, tính lại tạm thời thành tiền, tiền thuế, tổng tiền và highlight các dòng thay đổi. Người dùng không thêm, bỏ dòng hay nhập sản lượng, đơn giá thủ công.
5. Người dùng kiểm tra số liệu tạm tính và chọn "Lưu thay đổi".
6. Hệ thống kiểm tra lại quyền, trạng thái và phiên bản bảng; kỳ sản lượng đang khóa; mỗi dòng sản lượng đã khóa có đúng một dòng dịch vụ và có đơn giá; không có thay đổi dữ liệu nguồn chưa xử lý, trừ thay đổi đang được cập nhật trong lần lưu này.
7. Hệ thống lưu số liệu và dữ liệu nguồn được dùng, chuyển bảng về Nháp (nếu chưa ở Nháp), hủy hiệu lực kết quả tính tiền và đối soát trước đó, ghi lịch sử trạng thái nếu trạng thái thay đổi.
8. Người dùng kiểm tra bảng đã tính lại và chọn "Xác nhận kết quả tính tiền".
9. Hệ thống kiểm tra đủ dòng dịch vụ, mọi dòng có đơn giá và tổng tiền không âm (PAY-04); kỳ sản lượng đang khóa và không có thay đổi dữ liệu nguồn chưa xử lý.
10. Hệ thống chuyển bảng sang Đã tính tiền, ghi lịch sử trạng thái, hiển thị "Chỉnh sửa bảng thanh toán thành công" và nhắc đối soát lại từ SYS-PAY-02-01.

## Dòng thay thế

### A1 — Dữ liệu nguồn thay đổi sau khi lập bảng (tại bước 1)

- Hệ thống phát hiện thay đổi có hiệu lực trong kỳ tính phí của các bảng bị ảnh hưởng và so với dữ liệu nguồn bảng đang dùng:
- Sản lượng: kỳ được khóa lại với phiên bản mới; so sánh dịch vụ, số lượng, đơn vị tính, khu vực.
- Bảng giá: bảng giá cập nhật của hợp đồng được duyệt và có hiệu lực trong kỳ; so sánh đơn giá từng dòng. Bảng giá chỉ có hiệu lực từ kỳ sau không được tính (PAY-03).
- Thay đổi hợp đồng không xét riêng vì được phản ánh qua sản lượng và bảng giá.
- Hệ thống gắn cảnh báo "Dữ liệu nguồn đã thay đổi", ghi rõ nguồn thay đổi, và thông báo cho Nhân viên Kế toán. Số liệu đã lưu chưa thay đổi.
- Người dùng mở cảnh báo. Hệ thống kiểm tra quyền, highlight dòng bị ảnh hưởng và hiển thị giá trị cũ, giá trị mới, chênh lệch và số tiền dự kiến.
- Tùy trạng thái bảng và kết quả đối chiếu, người dùng xử lý theo A1.1–A1.4. Nếu dữ liệu nguồn tiếp tục thay đổi, hệ thống so sánh với dữ liệu mới nhất và yêu cầu xem lại.

### A1.1 — Bảng chưa trình duyệt hoặc đang Yêu cầu sửa (tại bước 1)

- Áp dụng cho bảng Nháp, Đã tính tiền, Đã đối soát hoặc Yêu cầu sửa.
- Người dùng chọn "Cập nhật theo dữ liệu mới"; Use Case thực hiện từ bước 2. Khi lưu thành công ở bước 7, hệ thống lưu kết quả đối chiếu và đóng cảnh báo.

### A1.2 — Bảng đang Trình duyệt, Đã duyệt hoặc Đang ký (tại bước 1)

- Hệ thống hiển thị cảnh báo cho Nhân viên Kế toán và người được giao ở bước duyệt hiện tại hoặc Giám đốc (khi bảng đang ký); không cho duyệt, gửi ký hoặc ký cho đến khi cảnh báo được xử lý.
- Nếu cần cập nhật, người dùng lập yêu cầu chỉnh sửa theo A2; hệ thống điền sẵn nguồn thay đổi và nội dung chênh lệch. Khi Giám đốc duyệt yêu cầu (SYS-PAY-18), bảng chuyển sang Yêu cầu sửa và người dùng thực hiện A1.1.
- Nếu không làm thay đổi số tiền, người dùng thực hiện A1.4.

### A1.3 — Bảng Ký hoàn tất hoặc Phát hành (tại bước 1)

- Hệ thống chỉ highlight trong màn hình đối chiếu, giữ nguyên nội dung đã ký.
- Nếu cần điều chỉnh, người dùng lập yêu cầu chỉnh sửa theo A2; hệ thống điền sẵn nguồn thay đổi, dữ liệu cũ và mới. Khi Giám đốc duyệt yêu cầu (SYS-PAY-18), bảng điều chỉnh được lập theo SYS-PAY-01 (A1); hệ thống lưu liên kết và đóng cảnh báo.
- Nếu yêu cầu không được duyệt, cảnh báo được mở lại.

### A1.4 — Không làm thay đổi nghĩa vụ thanh toán (tại bước 1)

- Chỉ áp dụng khi không có chênh lệch về số tiền từng dòng, tiền thuế, tổng tiền. Người dùng chọn "Không cần điều chỉnh" và nhập căn cứ.
- Hệ thống kiểm tra lại quyền, trạng thái bảng, kỳ sản lượng đang khóa và dữ liệu nguồn hiện hành; lưu kết luận, căn cứ, người thực hiện, thời điểm, nguồn thay đổi, dữ liệu cũ và mới, rồi đóng cảnh báo. Trạng thái và số liệu của bảng giữ nguyên.
- Kết luận chỉ áp dụng cho thay đổi đã đối chiếu. Use Case kết thúc.

### A2 — Bảng đã trình duyệt: lập yêu cầu chỉnh sửa (tại bước 2)

- Áp dụng cho bảng Trình duyệt, Đã duyệt, Đang ký, Ký hoàn tất hoặc Phát hành. Hệ thống không cho sửa trực tiếp mà hiển thị biểu mẫu "Yêu cầu chỉnh sửa" gồm thông tin bảng, trạng thái, ô nhập nội dung sai sót và lý do.
- Người dùng nhập nội dung, lý do và chọn "Gửi yêu cầu".
- Hệ thống kiểm tra nội dung bắt buộc, lưu yêu cầu ở tình trạng Chờ duyệt, tạm dừng các thao tác duyệt, ký và phát hành trên bảng, thông báo cho Giám đốc duyệt yêu cầu (SYS-PAY-18) và hiển thị "Gửi yêu cầu chỉnh sửa thành công". Trạng thái và số liệu bảng chưa thay đổi. Use Case kết thúc.

### A4 — Dữ liệu nguồn hiện hành chưa đúng thực tế (tại bước 4)

- Nếu sản lượng đã khóa sai, người dùng đề nghị Phòng Khai thác mở khóa, điều chỉnh và khóa lại kỳ sản lượng. Nếu đơn giá sai, người dùng đề nghị Nhân viên Kinh doanh lập bảng giá cập nhật.
- Người dùng thoát chỉnh sửa; khi dữ liệu nguồn mới có hiệu lực, xử lý theo A1. Use Case kết thúc.

### A5 — Hủy thao tác trước khi lưu (tại bước 5)

- Người dùng chọn "Hủy" thay vì "Lưu thay đổi"; hệ thống bỏ thay đổi tạm tính và giữ số liệu, trạng thái, cảnh báo hiện có. Use Case kết thúc.

### A6 — Không có thay đổi số liệu (tại bước 6)

- Bảng Nháp, Đã tính tiền hoặc Đã đối soát: hệ thống thông báo không có nội dung cần lưu, giữ trạng thái và kết quả hiện có. Use Case kết thúc.
- Bảng Yêu cầu sửa (ví dụ do ký thất bại): hệ thống cho người dùng xác nhận giữ nguyên số liệu; Use Case tiếp tục bước 7. Bảng vẫn phải tính tiền, đối soát và trình duyệt lại.

### A8 — Chưa xác nhận kết quả tính tiền sau khi lưu (tại bước 8)

- Người dùng thoát; bảng giữ ở Nháp. Người dùng có thể mở lại và tiếp tục từ bước 8.

## Dòng ngoại lệ

### E1.1 – Không thể đối chiếu dữ liệu nguồn cũ và mới (tại A1, bước 1)

- Hệ thống giữ cảnh báo, thông báo lỗi và cho phép thử lại; không cho cập nhật, lập yêu cầu từ kết quả đối chiếu hoặc kết luận không cần điều chỉnh.

### E1.2 – Không đủ điều kiện kết luận không cần điều chỉnh (tại A1.4, bước 1)

- Còn chênh lệch về số tiền hoặc thiếu căn cứ: hệ thống không lưu kết luận, nêu rõ nguyên nhân và giữ cảnh báo.

### E1.3 – Dữ liệu thay đổi khi đang xử lý cảnh báo (tại A1, bước 1)

- Trạng thái bảng, trạng thái khóa kỳ hoặc dữ liệu nguồn đã thay đổi: hệ thống không ghi nhận cách xử lý đang chọn. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; các trường hợp khác yêu cầu tải lại và đối chiếu với dữ liệu nguồn hiện hành.

### E1.4 – Không thể lưu kết luận không cần điều chỉnh (tại A1.4, bước 1)

- Hệ thống thông báo lỗi, giữ cảnh báo và cho phép thử lại.

### E1.5 – Gửi thông báo thay đổi dữ liệu nguồn thất bại (tại A1, bước 1)

- Cảnh báo và highlight trên bảng vẫn được giữ; hệ thống ghi nhận thông báo cần gửi lại (APR-07).

### E1.6 – Người mở cảnh báo không có quyền xử lý (tại A1, bước 1)

- Hệ thống không hiển thị chức năng xử lý và giữ nguyên cảnh báo; chi tiết đối chiếu chỉ hiển thị nếu người dùng có quyền xem.

### E2.1 – Người dùng không có quyền chỉnh sửa (tại bước 2)

- Hệ thống từ chối chuyển sang chế độ chỉnh sửa.

### E2.2 – Bảng Bị từ chối hoặc Đã hủy (tại bước 2)

- Hệ thống không cho sửa; nếu vẫn cần thu phí, hướng dẫn lập bảng mới theo SYS-PAY-01.

### E2.3 – Thiếu nội dung hoặc lý do yêu cầu chỉnh sửa (tại A2, bước 2)

- Hệ thống yêu cầu bổ sung và không gửi yêu cầu.

### E2.4 – Bảng đã có yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ duyệt (tại A2, bước 2)

- Hệ thống hiển thị yêu cầu đang chờ và không tạo thêm yêu cầu.

### E2.5 – Không thể lưu yêu cầu chỉnh sửa (tại A2, bước 2)

- Hệ thống thông báo lỗi, không ghi nhận yêu cầu dở dang hoặc yêu cầu trùng; trạng thái bảng giữ nguyên.

### E2.6 – Gửi thông báo cho Giám đốc thất bại (tại A2, bước 2)

- Yêu cầu vẫn được lưu và hiển thị trong danh sách chờ duyệt của Giám đốc; hệ thống ghi nhận thông báo cần gửi lại (APR-07).

### E6.1 – Dòng dịch vụ hoặc đơn giá không khớp dữ liệu nguồn hiện hành (tại bước 6)

- Hệ thống highlight dòng lỗi và không lưu. Nếu có dịch vụ chưa có đơn giá, hệ thống thông báo Nhân viên Kinh doanh lập bảng giá cập nhật.

### E6.2 – Kỳ sản lượng đang mở khóa hoặc có thay đổi dữ liệu nguồn chưa xử lý (tại bước 6)

- Hệ thống không lưu. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu có thay đổi chưa xử lý, yêu cầu đối chiếu theo A1.

### E6.3 – Quyền, trạng thái hoặc nội dung bảng đã thay đổi (tại bước 6)

- Hệ thống không ghi đè dữ liệu mới hơn, thông báo nguyên nhân và yêu cầu tải lại bảng.

### E7 – Không thể lưu nội dung chỉnh sửa (tại bước 7)

- Hệ thống thông báo lỗi và giữ nguyên số liệu, trạng thái, kết quả đối soát, dữ liệu nguồn tham chiếu và cảnh báo trước đó.

### E9.1 – Thiếu dòng dịch vụ, đơn giá hoặc tổng tiền âm (tại bước 9)

- Hệ thống chỉ rõ lỗi và giữ bảng ở Nháp (PAY-04).

### E9.2 – Kỳ sản lượng đang mở khóa hoặc có thay đổi dữ liệu nguồn chưa xử lý (tại bước 9)

- Hệ thống giữ bảng ở Nháp. Nếu kỳ đang mở khóa, yêu cầu chờ khóa lại; nếu có thay đổi chưa xử lý, xử lý theo A1.

### E10 – Không thể cập nhật trạng thái (tại bước 10)

- Hệ thống thông báo lỗi, giữ số liệu đã lưu và trạng thái Nháp; người dùng thử lại từ bước 8.
