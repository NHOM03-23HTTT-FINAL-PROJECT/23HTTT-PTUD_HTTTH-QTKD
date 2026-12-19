@title SYS-PRC-09 – Trình duyệt bảng giá
@note nguồn từ us-prc-05 Trình duyệt bảng giá
@row Tên UC
9 Trình duyệt bảng giá
@row Use case ID
SYS-PRC-09
@row Mô tả
Cho phép Nhân viên Kinh doanh trình bảng giá đã được khách hàng xác nhận đồng ý, kèm tài liệu căn cứ, theo tuyến Trưởng phòng Kinh doanh rồi Ban Giám đốc. Áp dụng cả với phiên bản mới của bảng giá.
@row Actor
Nhân viên Kinh doanh phụ trách bảng giá.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên chọn Trình duyệt trên bảng giá hoặc phiên bản mới đã hoàn thiện.
@row Tiền điều kiện
1. Nhân viên đã đăng nhập, có quyền trình và phụ trách bảng giá.
2. Bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối.
3. Có xác nhận đồng ý của khách hàng cho đúng nội dung chính hiện tại, kèm tài liệu xác nhận theo SYS-PRC-02.
@row Hậu điều kiện
Thành công: bảng giá chuyển Chờ duyệt; có một lượt duyệt mới, bản nội dung trình được giữ cố định và bước đầu được giao đúng Trưởng phòng Kinh doanh. Thất bại: không đổi trạng thái, không tạo lượt duyệt dở dang.
@row Dòng cơ bản
1. NV KD mở bảng giá hoặc phiên bản mới, xem nội dung và xác nhận khách hàng rồi chọn Trình duyệt.
2. Hệ thống kiểm tra quyền, trạng thái cho phép, khách hàng không tạm ngưng, hợp đồng Đã duyệt, Đã ký hoặc Có hiệu lực; phạm vi, dịch vụ, khu vực, dòng giá và thời hạn hợp lệ.
3. Kiểm tra khách hàng đã đồng ý đúng nội dung chính, kèm tài liệu xác nhận. Kiểm tra chồng thời gian theo hợp đồng + loại dịch vụ + khu vực nếu có + khoảng ngày; chỉ ngoại trừ các phiên bản được thay thế hợp lệ. Với phiên bản mới, tra lại mốc ngày theo SYS-PRC-06.
4. Hệ thống hiển thị bản nội dung, căn cứ và tuyến duyệt: Trưởng phòng Kinh doanh → Pháp chế → Ban Giám đốc (hợp đồng dưới 2 tỷ: Phó Giám đốc; từ 2 tỷ: Phó Giám đốc rồi Tổng Giám đốc) để nhân viên xác nhận.
5. Khi nhân viên xác nhận, hệ thống kiểm tra lại dữ liệu có thể thay đổi trong giao dịch; không cho trình nếu hợp đồng đã Cancelled hoặc không còn đủ điều kiện.
6. Cố định nội dung, tài liệu và cấu hình cho lượt mới; giao bước đầu cho TP KD hợp lệ. Phân công BGĐ ở bước sau tuân cơ chế mở rộng SYS-CTR-10 được mô tả trong ghi chú tích hợp.
7. Lưu Chờ duyệt, lượt, nhiệm vụ, audit và Outbox nhất quán; khóa sửa bản đang trình.
8. Trả mã lượt, bước và người xử lý; thông báo gửi bất đồng bộ. Yêu cầu lặp chỉ dùng kết quả đã ghi, không tạo thêm lượt đang chạy.
@row Dòng thay thế
A1 tại bước 1 hoặc 5 — Trình lại sau yêu cầu chỉnh sửa hoặc từ chối: hiển thị ý kiến lượt trước; sau khi nội dung và xác nhận hợp lệ, mở lượt mới từ TP KD, giữ lịch sử cũ. Đây là quy ước đề xuất về cách quản lý lượt. A2 tại bước 4 — Không xác nhận: đóng hộp thoại, không thay đổi dữ liệu. A3 tại bước 3 — Ngày phiên bản mới không còn hợp lệ do phát sinh kỳ thanh toán: chỉ rõ mốc mới theo SYS-PRC-06. Nhân viên sửa, lấy lại xác nhận khách hàng nếu đổi nội dung chính rồi trình lại.
Bảng giá lập cho hợp đồng còn đang soạn hoặc đang duyệt được trình và duyệt cùng hợp đồng, không trình riêng.
@row Luồng ngoại lệ
E1 tại bước 2, 3 hoặc 5 — Thiếu quyền, sai trạng thái hoặc mất xác nhận hợp lệ: từ chối và nêu điều kiện chưa đạt. E2 tại bước 2, 3 hoặc 5 — Dòng giá, ngày hoặc phạm vi trùng không hợp lệ: chỉ rõ dòng, dịch vụ và khoảng thời gian, không tạo lượt. E3 tại bước 5 hoặc 6 — Thiếu cấu hình, người nhận hợp lệ hoặc không xác minh được căn cứ: dừng thao tác, giữ nguyên hồ sơ. E4 tại bước 6 hoặc 7 — Yêu cầu lặp trả kết quả đã ghi; xung đột phiên bản yêu cầu tải lại. Lỗi lưu phải rollback cả hồ sơ, lượt, audit và Outbox; không tạo nhiều lượt đang chạy. E5 sau bước 7 — Gửi thông báo thất bại: giữ kết quả trình thành công, ghi nhận để gửi lại; không tạo lại lượt duyệt.
