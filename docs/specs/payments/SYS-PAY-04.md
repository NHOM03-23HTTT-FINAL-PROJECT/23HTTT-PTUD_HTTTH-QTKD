# Đặc tả use case SYS-PAY-04 – Trình duyệt bảng thanh toán

Nguồn: US-PAY-04 – Trình duyệt bảng thanh toán

Áp dụng [quy tắc PAY](../../../sys-spec-sprint03.md#quy-tắc-phân-quyền-và-tuyến-duyệt-pay) · BR-PAY-ROLE-04 đến 10, 12 · #798.

## Tên Use Case (SYS-PAY-04)

Trình duyệt bảng thanh toán

## Tác nhân

Nhân viên Kế toán (NVKT) hoặc Kế toán trưởng (KTT) đã lập bảng.

## Mục tiêu

Trình đúng nội dung đã đối soát theo tuyến của người lập. Trong lúc chờ duyệt, bảng bị khóa chỉnh sửa trực tiếp.

## Kích hoạt

Người dùng chọn "Trình duyệt" trên màn hình chi tiết bảng thanh toán.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01), còn quyền trình và là người lập bảng.
- Bảng thanh toán ở trạng thái Đã đối soát (Reconciled).
- Tuyến hai bước cần KTT đang hoạt động, quản lý phòng và có quyền phân công. Tuyến một bước cần Giám đốc hợp lệ để nhận duyệt ngay.

## Hậu điều kiện

- Thành công: bảng chuyển sang Trình duyệt (Submitted), khóa chỉnh sửa trực tiếp. Hệ thống lưu một lượt gồm đúng các bước áp dụng, bản đã trình, người trình và thời điểm. Bước đầu chờ KTT phân công hoặc đã giao thẳng cho Giám đốc.
- Thất bại: bảng giữ nguyên trạng thái; không tạo lượt duyệt.

## Dòng cơ bản

1. Người dùng mở màn hình chi tiết bảng thanh toán cần trình duyệt.
2. Người dùng chọn "Trình duyệt".
3. Hệ thống kiểm tra quyền trình, người lập và trạng thái Đã đối soát. Dùng vai trò đã lưu khi lập bảng để chọn tuyến. Bảng cũ thiếu thông tin vai trò áp dụng tuyến NVKT.
4. Hệ thống kiểm tra: đủ dòng dịch vụ, mọi dòng có đơn giá, tổng tiền không âm (PAY-04); kết quả xác nhận sản lượng, đơn giá và xác nhận của khách hàng còn hiệu lực; kỳ sản lượng đang khóa; không có thay đổi dữ liệu nguồn chưa xử lý hoặc yêu cầu hủy đang chờ duyệt.
5. Hộp thoại hiển thị mã bảng, khách hàng, hợp đồng, kỳ tính phí, tổng tiền, ô ghi chú và các lựa chọn "Xác nhận trình" hoặc "Hủy". Tuyến hiển thị trước khi xác nhận là “Duyệt kế toán → Giám đốc phê duyệt” với NVKT, “Giám đốc phê duyệt” với KTT.
6. Người dùng nhập ghi chú (nếu có) và chọn "Xác nhận trình".
7. Khi xác nhận, backend kiểm tra lại các điều kiện và người nhận đầu tiên, lưu nội dung và cố định tuyến cho lượt này. Với bảng NVKT lập, tạo bước Duyệt kế toán ở trạng thái Chờ phân công (SYS-PAY-16) và bước Phê duyệt ở trạng thái Chưa đến lượt. Với bảng KTT lập, áp dụng A7.1.
8. Trong cùng giao dịch, hệ thống chuyển bảng sang Trình duyệt, khóa chỉnh sửa trực tiếp và ghi nhận người trình, thời điểm, ghi chú. Hai yêu cầu đồng thời chỉ tạo một lượt.
9. Hệ thống báo KTT có bảng chờ phân công nếu tuyến hai bước, hoặc báo Giám đốc có bảng chờ duyệt nếu tuyến một bước. Người trình nhận thông báo "Trình duyệt thành công".

## Dòng thay thế

### A6 — Người dùng không xác nhận trình (tại bước 6)

- Người dùng chọn "Hủy" hoặc đóng hộp thoại xác nhận.
- Hệ thống không tạo lượt duyệt; bảng giữ nguyên trạng thái. Use Case kết thúc.

### A7.1 — KTT lập bảng (tại bước 7)

- Chỉ tạo bước Phê duyệt, tự động giao Giám đốc và chuyển ngay sang Chờ duyệt. Không tạo bước Duyệt kế toán. Giám đốc không cần phân công hay tự nhận.
- Tiếp tục bước 8.

### A7.2 — Trình lại sau khi bị yêu cầu chỉnh sửa (tại bước 7)

- Bảng đã có lượt duyệt trước kết thúc do yêu cầu chỉnh sửa, đã được chỉnh sửa (SYS-PAY-14) và đối soát lại (SYS-PAY-02-01, SYS-PAY-02-02, SYS-PAY-03).
- Tạo lượt mới theo vai trò đã lưu lúc lập bảng. Tuyến NVKT bắt đầu lại từ Duyệt kế toán chờ KTT phân công. Tuyến KTT áp dụng A7.1. Không dùng lại quyết định cũ. Thay đổi vai trò hoặc cấu hình không sửa nội dung hay tuyến của lượt đang chạy hoặc đã kết thúc.
- Tiếp tục từ bước 8.

## Dòng ngoại lệ

### E3.1 – Người dùng thiếu quyền trình hoặc không phải người lập bảng (tại bước 3)

- Hệ thống từ chối trình duyệt và thông báo không đủ quyền; bảng giữ nguyên trạng thái.

### E3.2 – Bảng không ở trạng thái Đã đối soát (tại bước 3)

- Hệ thống hiển thị trạng thái mới nhất và từ chối trình duyệt.
- Nếu bảng đã ở Trình duyệt, hệ thống không tạo thêm lượt duyệt. Nếu bảng Bị từ chối, bảng không được trình lại (APR-04).

### E4.1 – Số liệu hoặc kết quả đối soát không hợp lệ (tại bước 4)

- Hệ thống chỉ rõ nội dung không đạt (thiếu dòng dịch vụ, thiếu đơn giá, tổng tiền âm hoặc kết quả đối soát không còn hiệu lực) và không tạo lượt duyệt.
- Người dùng xử lý theo SYS-PAY-14 hoặc đối soát lại theo SYS-PAY-02-01, SYS-PAY-02-02, SYS-PAY-03 rồi trình lại.

### E4.2 – Kỳ đang mở khóa, còn thay đổi dữ liệu nguồn hoặc có yêu cầu hủy đang chờ (tại bước 4)

- Hệ thống chặn trình duyệt và nêu rõ nguyên nhân; bảng giữ nguyên trạng thái.

### E7.1 – Thiếu người nhận hợp lệ ở bước đầu (tại bước 7)

- Nếu thiếu KTT có quyền phân công ở tuyến hai bước hoặc thiếu Giám đốc đủ điều kiện duyệt ở tuyến một bước, hệ thống nêu rõ vai trò còn thiếu, giữ Đã đối soát và không tạo lượt. Người lập và người trình không được nhận duyệt.

### E7.2 – Không thể lưu kết quả trình duyệt (tại bước 7)

- Hệ thống thông báo trình duyệt thất bại, không ghi nhận lượt duyệt dở dang hoặc lượt trùng do gửi yêu cầu lặp.
- Người dùng có thể thử lại khi sự cố được khắc phục.

### E9 – Gửi thông báo cho người nhận đầu tiên thất bại (tại bước 9)

- Giữ lượt đã lưu và công việc chờ phân công của KTT hoặc chờ duyệt của Giám đốc. Ghi nhận thông báo cần gửi lại, không tạo lượt mới (APR-07).
