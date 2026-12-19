@title SYS-CTR-28 – Phối hợp phòng ban khi rà soát pháp lý hợp đồng/phụ lục
@row Tên Use Case (SYS-CTR-28)
28. Phối hợp phòng ban khi rà soát pháp lý hợp đồng/phụ lục
@row Tác nhân
Nhân sự Pháp chế đang rà soát; người dùng thuộc phòng ban được yêu cầu phối hợp (Khai thác, Kế toán, Kinh doanh, Ban Giám đốc).
@row Mục tiêu
Lấy ý kiến xác minh của phòng ban chuyên môn trong lúc rà soát pháp lý.
@row Kích hoạt
Người rà soát chọn "Yêu cầu phối hợp".
@row Tiền điều kiện
Người dùng đã đăng nhập; là người đang rà soát bước Rà soát pháp lý của lượt duyệt đang chạy.
@row Hậu điều kiện
Yêu cầu và phản hồi được lưu theo hồ sơ và lượt duyệt, hai bên xem được.
@row Dòng cơ bản
1. Người rà soát chọn "Yêu cầu phối hợp" trên hồ sơ.
2. Người rà soát chọn phòng ban, hạn phản hồi, nhập nội dung (tối đa 4000 ký tự), có thể chọn tài liệu đính kèm và mục liên quan của hồ sơ.
3. Hệ thống kiểm tra quyền, bước hiện tại và lưu yêu cầu.
4. Người dùng phòng ban mở danh sách yêu cầu phối hợp và nhập phản hồi.
5. Hệ thống lưu phản hồi, người phản hồi, thời điểm và báo cho người rà soát.
@row Dòng thay thế
A1 – Xem lại: Người rà soát tải lại để xem trạng thái Chờ phản hồi, Đã phản hồi hoặc Đã đóng.
@row Dòng ngoại lệ
E1 – Không phải người đang rà soát pháp lý, hoặc không thuộc phòng ban được yêu cầu: Hệ thống từ chối.
E2 – Thiếu phòng ban, hạn hoặc nội dung: Yêu cầu bổ sung.
E3 – Bước rà soát đã kết thúc hoặc hồ sơ đã đổi lượt: Yêu cầu chuyển Đã đóng, không phản hồi được.
