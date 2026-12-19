@title SYS-PAY-04 – Trình duyệt bảng thanh toán
@note Nguồn: US-PAY-04 – Trình duyệt bảng thanh toán
@note Đặc tả use case SYS-PAY-04 – Trình duyệt bảng thanh toán:
@row Tên Use Case (SYS-PAY-04)
Trình duyệt bảng thanh toán
@row Tác nhân
Nhân viên Kế toán lập bảng.
@row Mục tiêu
Gửi bảng thanh toán đã đối soát vào quy trình phê duyệt để bộ phận Kế toán và Ban Giám đốc lần lượt duyệt. Bảng đang trình duyệt không được chỉnh sửa trực tiếp.
@row Kích hoạt
Người dùng chọn "Trình duyệt" trên màn hình chi tiết bảng thanh toán.
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01) và là người lập bảng.
- Bảng thanh toán ở trạng thái Đã đối soát (Reconciled).
- Hệ thống có Kế toán trưởng đang hoạt động để phân công bước đầu.
@row Hậu điều kiện
- Thành công: bảng chuyển sang Trình duyệt (Submitted); hệ thống tạo lượt duyệt 2 bước, bước Duyệt kế toán ở tình trạng Chờ phân công để Kế toán trưởng phân công (SYS-PAY-16); ghi nhận người trình, thời điểm trình và nội dung bảng tại lúc trình; bảng không được chỉnh sửa trực tiếp.
- Thất bại: bảng giữ nguyên trạng thái; không tạo lượt duyệt.
@row Dòng cơ bản
1. Người dùng mở màn hình chi tiết bảng thanh toán cần trình duyệt.
2. Người dùng chọn "Trình duyệt".
3. Hệ thống kiểm tra người dùng là người lập bảng và bảng đang ở trạng thái Đã đối soát.
4. Hệ thống kiểm tra: đủ dòng dịch vụ, mọi dòng có đơn giá, tổng tiền không âm (PAY-04); kết quả xác nhận sản lượng, đơn giá và xác nhận của khách hàng còn hiệu lực; kỳ sản lượng đang khóa; không có thay đổi dữ liệu nguồn chưa xử lý hoặc yêu cầu hủy đang chờ duyệt.
5. Hệ thống hiển thị hộp thoại xác nhận gồm mã bảng, khách hàng, hợp đồng, kỳ tính phí, tổng tiền, tuyến duyệt theo người lập và giá trị hợp đồng, ô ghi chú trình và các lựa chọn "Xác nhận trình" hoặc "Hủy".
6. Người dùng nhập ghi chú (nếu có) và chọn "Xác nhận trình".
7. Hệ thống tạo lượt duyệt và lưu nội dung bảng tại lúc trình. Tuyến gồm bước Duyệt kế toán (bỏ qua khi người lập là Kế toán trưởng), sau đó: giá trị hợp đồng dưới 2 tỷ – Phó Giám đốc ký duyệt; từ 2 tỷ – Phó Giám đốc duyệt rồi Tổng Giám đốc ký duyệt. Bước Duyệt kế toán chờ Kế toán trưởng phân công; các bước Ban Giám đốc được giao tự động.
8. Hệ thống chuyển bảng sang Trình duyệt, khóa chỉnh sửa trực tiếp và ghi nhận người trình, thời điểm trình, ghi chú.
9. Hệ thống thông báo cho Kế toán trưởng có bảng chờ phân công (SYS-PAY-16), hoặc cho Phó Giám đốc nếu không có bước Duyệt kế toán, và hiển thị "Trình duyệt thành công".
@row Dòng thay thế
A6 — Người dùng không xác nhận trình (tại bước 6)
- Người dùng chọn "Hủy" hoặc đóng hộp thoại xác nhận.
- Hệ thống không tạo lượt duyệt; bảng giữ nguyên trạng thái. Use Case kết thúc. A7 — Trình lại sau khi bị yêu cầu chỉnh sửa (tại bước 7)
- Bảng đã có lượt duyệt trước kết thúc do yêu cầu chỉnh sửa, đã được chỉnh sửa (SYS-PAY-14) và đối soát lại (SYS-PAY-02, SYS-PAY-03).
- Hệ thống tạo lượt duyệt mới, bắt đầu lại từ bước đầu của tuyến; kết quả các lượt trước được giữ trong lịch sử và không áp dụng cho lượt mới.
- Tiếp tục từ bước 8.
@row Dòng ngoại lệ
E3.1 – Người dùng không phải người lập bảng (tại bước 3)
- Hệ thống từ chối trình duyệt và thông báo không đủ quyền; bảng giữ nguyên trạng thái.
E3.2 – Bảng không ở trạng thái Đã đối soát (tại bước 3)
- Hệ thống hiển thị trạng thái mới nhất và từ chối trình duyệt.
- Nếu bảng đã ở Trình duyệt, hệ thống không tạo thêm lượt duyệt. Nếu bảng Bị từ chối, bảng không được trình lại (APR-04).
E4.1 – Số liệu hoặc kết quả đối soát không hợp lệ (tại bước 4)
- Hệ thống chỉ rõ nội dung không đạt (thiếu dòng dịch vụ, thiếu đơn giá, tổng tiền âm hoặc kết quả đối soát không còn hiệu lực) và không tạo lượt duyệt.
- Người dùng xử lý theo SYS-PAY-14 hoặc đối soát lại theo SYS-PAY-02, SYS-PAY-03 rồi trình lại.
E4.2 – Kỳ đang mở khóa, còn thay đổi dữ liệu nguồn hoặc có yêu cầu hủy đang chờ (tại bước 4)
- Hệ thống chặn trình duyệt và nêu rõ nguyên nhân; bảng giữ nguyên trạng thái.
E7.1 – Chưa xác định được người phân công bước đầu (tại bước 7)
- Hệ thống thông báo thiếu người duyệt đang hoạt động của bước đầu (Kế toán trưởng hoặc Ban Giám đốc); bảng giữ nguyên trạng thái, không tạo lượt duyệt.
E7.2 – Không thể lưu kết quả trình duyệt (tại bước 7)
- Hệ thống thông báo trình duyệt thất bại, không ghi nhận lượt duyệt dở dang hoặc lượt trùng do gửi yêu cầu lặp.
- Người dùng có thể thử lại khi sự cố được khắc phục.
E9 – Gửi thông báo cho Kế toán trưởng thất bại (tại bước 9)
- Lượt duyệt đã tạo được giữ nguyên; bảng vẫn hiển thị trong danh sách chờ phân công và hệ thống ghi nhận thông báo cần gửi lại (APR-07).
