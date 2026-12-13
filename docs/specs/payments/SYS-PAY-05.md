# Đặc tả use case SYS-PAY-05 – Duyệt bảng thanh toán

Nguồn: US-PAY-05 – Duyệt bảng thanh toán; gộp US-PAY-06 – Hoàn tất phê duyệt

Áp dụng [quy tắc PAY](../../../sys-spec-sprint03.md#quy-tắc-phân-quyền-và-tuyến-duyệt-pay) · BR-PAY-ROLE-05 đến 10 · #798, #785, #787.

## Tên Use Case (SYS-PAY-05)

Duyệt bảng thanh toán

## Tác nhân

- Người có quyền quyết định là người được giao bước hiện tại theo loại bước, kể cả khi bước đầu tiên cũng là bước cuối.
- Bước Duyệt kế toán: Nhân viên Kế toán hoặc Kế toán trưởng.
- Bước Phê duyệt: hệ thống tự động giao cho Giám đốc.

## Mục tiêu

Kiểm tra đúng bản đã trình và quyết định duyệt, yêu cầu chỉnh sửa hoặc từ chối theo tuyến đã lưu ở SYS-PAY-04. Bảng chỉ đủ điều kiện gửi ký sau khi Giám đốc duyệt cuối.

## Kích hoạt

Người được giao mở bảng từ thông báo hoặc danh sách "Bảng thanh toán chờ duyệt".

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01).
- Bảng thanh toán ở trạng thái Trình duyệt (Submitted) và lượt duyệt hiện tại đang chạy.
- Bước hiện tại chưa xử lý, các bước trước (nếu có) đã được duyệt. Bước kế toán do KTT phân công hoặc tự nhận (SYS-PAY-16). Bước Phê duyệt được giao trực tiếp cho Giám đốc. Người duyệt không phải người lập hoặc người trình.

## Hậu điều kiện

- Sau khi duyệt kế toán, hệ thống tự giao Giám đốc. Bước Phê duyệt chuyển ngay sang Chờ duyệt, bảng vẫn ở Trình duyệt.
- Sau khi Giám đốc duyệt, bảng chuyển sang Đã duyệt (Approved), khóa chỉnh sửa trực tiếp. Người lập nhận thông báo để gửi ký (SYS-PAY-07).
- Nếu yêu cầu chỉnh sửa, bảng chuyển sang Yêu cầu sửa (Revision), lượt hiện tại kết thúc. Người lập sửa, đối soát và trình lại theo cùng loại tuyến.
- Nếu từ chối: bảng chuyển sang Bị từ chối (Rejected), lượt duyệt kết thúc và bảng không được trình lại (APR-04).
- Hệ thống lưu người quyết định, bước, thời điểm, kết quả, ý kiến hoặc lý do và phiên bản bảng được xem xét.

## Dòng cơ bản

1. Người được giao truy cập danh sách "Bảng thanh toán chờ duyệt".
2. Hệ thống hiển thị các bảng có bước hiện tại được giao cho người dùng, gồm mã bảng, khách hàng, kỳ tính phí, tổng tiền, bước và thời điểm được giao.
3. Người dùng chọn một bảng cần duyệt.
4. Hệ thống kiểm tra lượt còn hiệu lực, các bước trước (nếu có) đã duyệt và bước hiện tại chưa xử lý. Người dùng phải đúng người được giao, đủ quyền, đúng vai trò theo loại bước và không phải người lập hay người trình. Bước Phê duyệt thuộc Giám đốc dù là bước thứ nhất hay thứ hai.
5. Hệ thống hiển thị thông tin khách hàng tại thời điểm lập, hợp đồng, kỳ tính phí; các dòng dịch vụ (sản lượng, đơn giá, thành tiền), tiền thuế, tổng tiền; phiên bản sản lượng và bảng giá được dùng; kết quả đối soát; ghi chú trình và ý kiến của bước trước (nếu có).
6. Người dùng kiểm tra số liệu và ý kiến bước trước nếu có.
7. Người dùng chọn "Duyệt" và nhập ý kiến.
8. Trước khi ghi, hệ thống kiểm tra lại điều kiện bước 4, ý kiến bắt buộc và phiên bản bảng khớp bản đã trình. Không cho duyệt khi còn thay đổi dữ liệu nguồn chưa xử lý, yêu cầu chỉnh sửa hoặc yêu cầu hủy đang chờ quyết định.
9. Hệ thống ghi nhận kết quả duyệt của bước, gồm người thực hiện, thời điểm, ý kiến và phiên bản bảng; bước chuyển sang Đã hoàn thành.
10. Hệ thống đối chiếu tuyến đã lưu. Nếu vừa duyệt kế toán, thực hiện A10. Nếu vừa duyệt bước Phê duyệt, kiểm tra mọi bước bắt buộc trong lượt đều đã duyệt hợp lệ.
11. Hệ thống hoàn tất lượt duyệt, chuyển bảng sang Đã duyệt và khóa chỉnh sửa trực tiếp nội dung đã duyệt.
12. Hệ thống thông báo cho người lập để gửi ký (SYS-PAY-07) và hiển thị "Duyệt thành công". Chính Giám đốc đã phê duyệt là người ký đại diện công ty, không chọn lại. Giám đốc ký trước khách hàng. Chỉ khi có thao tác ký mới ghi sự kiện ký, tách biệt với sự kiện duyệt và có thời điểm riêng.

## Dòng thay thế

### A5 — Bảng có cảnh báo hoặc yêu cầu đang chờ (tại bước 5)

- Nếu bảng có cảnh báo "Dữ liệu nguồn đã thay đổi" hoặc yêu cầu chỉnh sửa, yêu cầu hủy đang chờ Giám đốc duyệt, hệ thống hiển thị nổi bật cảnh báo và không cho chọn "Duyệt".
- Nếu chỉ có cảnh báo nguồn, người duyệt có thể yêu cầu chỉnh sửa theo A7.1. Nếu đang chờ quyết định về đề nghị hủy hoặc sửa, tạm dừng mọi quyết định của lượt duyệt cho đến khi yêu cầu được xử lý.

### A7.1 — Yêu cầu chỉnh sửa bảng thanh toán (tại bước 7)

- Người dùng chọn "Yêu cầu chỉnh sửa"; hệ thống hiển thị phần nhập nội dung cần chỉnh sửa và lý do.
- Người dùng nhập thông tin và xác nhận.
- Hệ thống ghi nhận quyết định, chuyển bảng sang Yêu cầu sửa, dừng lượt duyệt hiện tại; các bước chưa thực hiện ghi "Không thực hiện".
- Hệ thống báo người lập và người đã duyệt trước đó (nếu có). Người lập sửa (SYS-PAY-14), đối soát lại (SYS-PAY-02-01, SYS-PAY-02-02, SYS-PAY-03) và trình lượt mới theo SYS-PAY-04, A7.2. Tuyến một bước trở lại Giám đốc, tuyến hai bước trở lại KTT để phân công. Kết quả cũ chỉ dùng cho lịch sử.

### A7.2 — Từ chối bảng thanh toán (tại bước 7)

- Người dùng chọn "Từ chối"; hệ thống yêu cầu nhập lý do từ chối.
- Người dùng nhập lý do và xác nhận.
- Hệ thống ghi nhận quyết định, chuyển bảng sang Bị từ chối và kết thúc lượt duyệt hiện tại (APR-04).
- Hệ thống báo kết quả và lý do cho người lập và người đã duyệt trước đó (nếu có). Bảng không được chuyển sang ký. Nếu vẫn cần thu phí, NVKT hoặc KTT lập bảng mới (SYS-PAY-01).

### A10 — Bước vừa duyệt là Duyệt kế toán (tại bước 10)

- Chỉ áp dụng cho tuyến hai bước. Cùng giao dịch ghi nhận quyết định, hệ thống tự giao bước Phê duyệt cho Giám đốc đủ điều kiện và chuyển bước này sang Chờ duyệt. Bảng vẫn ở Trình duyệt.
- Hệ thống gửi thông báo chờ duyệt cho Giám đốc và báo tiến độ cho người lập. Giám đốc mở bảng và thực hiện từ bước 1, không cần phân công hoặc tự nhận.
- Nếu không thể giao hợp lệ, xử lý theo E9.2 để tránh lưu quyết định dở dang.

## Dòng ngoại lệ

### E4.1 – Sai người, sai vai trò hoặc tự duyệt (tại bước 4 hoặc 8)

- Từ chối cả khi cùng vai trò, là trưởng phòng hoặc có tên trong phân công nhưng là người lập hay người trình. Giữ nguyên dữ liệu (APR-01).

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

### E9.2 – Không thể lưu quyết định hoặc giao bước cuối (tại bước 9 hoặc A10)

- Nếu không lưu được quyết định hoặc không thể giao bước tiếp theo cho Giám đốc hợp lệ, hệ thống báo nguyên nhân, không ghi quyết định dở dang và giữ nguyên bước hiện tại để thử lại.

### E12 – Gửi thông báo thất bại (tại bước 12 hoặc A10)

- Kết quả đã lưu và người được giao không đổi. Hệ thống ghi nhận thông báo cần gửi lại cho đúng người, không lặp quyết định (APR-07).
