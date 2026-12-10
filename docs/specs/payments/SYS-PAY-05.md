# Đặc tả use case SYS-PAY-05 – Duyệt bảng thanh toán

Nguồn: US-PAY-05 – Duyệt bảng thanh toán; gộp US-PAY-06 – Hoàn tất phê duyệt

## Tên Use Case (SYS-PAY-05)

Duyệt bảng thanh toán

## Tác nhân

- Người được giao tại bước duyệt hiện tại:
- Bước Duyệt kế toán: Nhân viên Kế toán hoặc Kế toán trưởng.
- Bước Phê duyệt: thành viên Ban Giám đốc hoặc Giám đốc.

## Mục tiêu

Cho phép người được giao kiểm tra bảng thanh toán đã trình và quyết định duyệt, yêu cầu chỉnh sửa hoặc từ chối theo tuyến cố định Duyệt kế toán → Phê duyệt, bảo đảm chỉ bảng đúng số liệu mới được chuyển sang ký.

## Kích hoạt

Người được giao mở bảng từ thông báo hoặc danh sách "Bảng thanh toán chờ duyệt".

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01).
- Bảng thanh toán ở trạng thái Trình duyệt (Submitted) và lượt duyệt hiện tại đang chạy.
- Người dùng là người được giao tại bước hiện tại (do trưởng bộ phận phân công hoặc tự nhận theo SYS-PAY-16); bước chưa được xử lý; các bước trước đã được duyệt hợp lệ.

## Hậu điều kiện

- Nếu duyệt ở bước Duyệt kế toán: kết quả bước được ghi nhận, bước Phê duyệt chuyển sang Chờ phân công để Giám đốc phân công (SYS-PAY-16); bảng vẫn ở Trình duyệt.
- Nếu duyệt ở bước Phê duyệt: lượt duyệt hoàn tất, bảng chuyển sang Đã duyệt (Approved), không được chỉnh sửa trực tiếp và Nhân viên Kế toán được thông báo để gửi ký (SYS-PAY-07).
- Nếu yêu cầu chỉnh sửa: bảng chuyển sang Yêu cầu sửa (Revision), lượt duyệt hiện tại dừng; sau khi chỉnh sửa, bảng được trình lại từ bước Duyệt kế toán.
- Nếu từ chối: bảng chuyển sang Bị từ chối (Rejected), lượt duyệt kết thúc và bảng không được trình lại (APR-04).
- Hệ thống lưu người quyết định, bước, thời điểm, kết quả, ý kiến hoặc lý do và phiên bản bảng được xem xét.

## Dòng cơ bản

1. Người được giao truy cập danh sách "Bảng thanh toán chờ duyệt".
2. Hệ thống hiển thị các bảng có bước hiện tại được giao cho người dùng, gồm mã bảng, khách hàng, kỳ tính phí, tổng tiền, bước và thời điểm được giao.
3. Người dùng chọn một bảng cần duyệt.
4. Hệ thống kiểm tra người dùng là người được giao, bước hiện tại chưa xử lý, các bước trước đã được duyệt hợp lệ và lượt duyệt còn hiệu lực.
5. Hệ thống hiển thị thông tin khách hàng tại thời điểm lập, hợp đồng, kỳ tính phí; các dòng dịch vụ (sản lượng, đơn giá, thành tiền), tiền thuế, tổng tiền; phiên bản sản lượng và bảng giá được dùng; kết quả đối soát; ghi chú trình và ý kiến của bước trước (nếu có).
6. Người dùng kiểm tra số liệu và ý kiến bước trước.
7. Người dùng chọn "Duyệt" và nhập ý kiến.
8. Hệ thống kiểm tra ý kiến bắt buộc, người được giao, bước hiện tại, phiên bản bảng khớp bản đã trình; không có thay đổi dữ liệu nguồn chưa xử lý hoặc yêu cầu chỉnh sửa, yêu cầu hủy đang chờ duyệt.
9. Hệ thống ghi nhận kết quả duyệt của bước, gồm người thực hiện, thời điểm, ý kiến và phiên bản bảng; bước chuyển sang Đã hoàn thành.
10. Hệ thống kiểm tra bước vừa duyệt là bước cuối (Phê duyệt) và mọi bước bắt buộc đã hoàn thành hợp lệ.
11. Hệ thống hoàn tất lượt duyệt, chuyển bảng sang Đã duyệt và khóa chỉnh sửa trực tiếp nội dung đã duyệt.
12. Hệ thống thông báo cho Nhân viên Kế toán người trình để gửi ký (SYS-PAY-07) và hiển thị "Duyệt thành công".

## Dòng thay thế

### A5 — Bảng có cảnh báo hoặc yêu cầu đang chờ (tại bước 5)

- Nếu bảng có cảnh báo "Dữ liệu nguồn đã thay đổi" hoặc yêu cầu chỉnh sửa, yêu cầu hủy đang chờ Giám đốc duyệt, hệ thống hiển thị nổi bật cảnh báo và không cho chọn "Duyệt".
- Người dùng có thể chọn "Yêu cầu chỉnh sửa" theo A7.1 hoặc chờ cảnh báo, yêu cầu được xử lý.

### A7.1 — Yêu cầu chỉnh sửa bảng thanh toán (tại bước 7)

- Người dùng chọn "Yêu cầu chỉnh sửa"; hệ thống hiển thị phần nhập nội dung cần chỉnh sửa và lý do.
- Người dùng nhập thông tin và xác nhận.
- Hệ thống ghi nhận quyết định, chuyển bảng sang Yêu cầu sửa, dừng lượt duyệt hiện tại; các bước chưa thực hiện ghi "Không thực hiện".
- Hệ thống thông báo cho Nhân viên Kế toán người trình và người đã duyệt ở bước trước (nếu có). Sau khi chỉnh sửa (SYS-PAY-14) và đối soát lại (SYS-PAY-02-01, SYS-PAY-02-02, SYS-PAY-03), bảng được trình lại (SYS-PAY-04) từ bước Duyệt kế toán; kết quả lượt cũ không áp dụng cho lượt mới. Use Case kết thúc.

### A7.2 — Từ chối bảng thanh toán (tại bước 7)

- Người dùng chọn "Từ chối"; hệ thống yêu cầu nhập lý do từ chối.
- Người dùng nhập lý do và xác nhận.
- Hệ thống ghi nhận quyết định, chuyển bảng sang Bị từ chối và kết thúc lượt duyệt hiện tại (APR-04).
- Hệ thống thông báo kết quả và lý do cho Nhân viên Kế toán người trình và người đã duyệt ở bước trước (nếu có); bảng không được chuyển sang ký. Nếu vẫn cần thu phí, Nhân viên Kế toán lập bảng mới (SYS-PAY-01). Use Case kết thúc.

### A10 — Bước vừa duyệt là Duyệt kế toán (tại bước 10)

- Hệ thống chuyển bước Phê duyệt sang Chờ phân công; bảng tiếp tục ở Trình duyệt, chưa được ghi nhận là Đã duyệt.
- Hệ thống thông báo cho Giám đốc phân công người phê duyệt (SYS-PAY-16) và cho Nhân viên Kế toán người trình, hiển thị "Duyệt thành công".
- Nếu Giám đốc chưa phân công, bước Phê duyệt giữ tình trạng Chờ phân công và không bị bỏ qua. Use Case kết thúc.

## Dòng ngoại lệ

### E4.1 – Người dùng không phải người được giao tại bước hiện tại (tại bước 4)

- Hệ thống từ chối thao tác và giữ nguyên dữ liệu, kể cả khi người dùng có cùng vai trò (APR-01).

### E4.2 – Bước trước chưa được duyệt hợp lệ (tại bước 4)

- Hệ thống không cho duyệt vượt bước (APR-02).

### E4.3 – Bước đã được xử lý hoặc lượt duyệt đã kết thúc (tại bước 4)

- Nếu bước đã được xử lý, bảng bị trả sửa, bị từ chối, bị hủy hoặc lượt duyệt đã kết thúc, hệ thống thông báo trạng thái mới nhất và không cho ghi nhận thêm quyết định trên lượt cũ.

### E8.1 – Thiếu ý kiến hoặc lý do bắt buộc (tại bước 8)

- Nếu thiếu ý kiến duyệt, nội dung, lý do chỉnh sửa hoặc lý do từ chối, hệ thống yêu cầu bổ sung trước khi ghi nhận quyết định (APR-03).

### E8.2 – Phiên bản bảng không khớp phiên bản đã trình (tại bước 8)

- Hệ thống không ghi nhận quyết định và yêu cầu kiểm tra lại bảng.

### E8.3 – Còn cảnh báo dữ liệu nguồn hoặc yêu cầu đang chờ (tại bước 8)

- Hệ thống không ghi nhận quyết định duyệt và xử lý theo A5.

### E9.1 – Có nhiều yêu cầu quyết định đồng thời (tại bước 9)

- Hệ thống chỉ ghi nhận một quyết định hợp lệ cho bước, không hoàn tất lượt duyệt nhiều lần; người thao tác sau được thông báo bước đã được xử lý.

### E9.2 – Không thể lưu quyết định (tại bước 9)

- Hệ thống không xác nhận thành công, không chuyển bước và không chuyển bảng sang Đã duyệt.

### E12 – Gửi thông báo thất bại (tại bước 12)

- Kết quả duyệt đã lưu được giữ nguyên; bảng vẫn hiển thị trong danh sách chờ của người nhận và hệ thống ghi nhận thông báo cần gửi lại (APR-07).
