@title SYS-PRC-12 – Phê duyệt bảng giá ở cấp Ban Giám đốc
@note Phê duyệt bảng giá ở cấp Ban Giám đốc (tương ứng US-PRC-08)
@row Tên UC
12 Phê duyệt bảng giá ở cấp Ban Giám đốc
@row Use case ID
SYS-PRC-12
@row Mô tả
Cho phép thành viên Ban Giám đốc được giao quyết định bước cuối của bảng giá sau khi Trưởng phòng Kinh doanh đã phê duyệt, làm căn cứ gửi chính thức và đưa vào áp dụng.
@row Actor
Thành viên Ban Giám đốc được giao bước cuối.
@row Độ ưu tiên
Cao
@row Trigger
Người được giao tại BGĐ mở nhiệm vụ đã qua TP KD và chọn quyết định cuối.
@row Tiền điều kiện
Đã đăng nhập; bảng giá Chờ duyệt; bước TP KD của lượt hiện tại đã phê duyệt; bước BGĐ đang chờ và người thao tác là người được giao.
@row Hậu điều kiện
Phê duyệt: bảng giá Đã duyệt, lượt hoàn tất, nội dung bị khóa. Yêu cầu sửa hoặc từ chối: hồ sơ về trạng thái tương ứng; theo quy ước đề xuất, trình lại mở lượt mới từ TP KD. Gửi bảng giá chính thức theo SYS-PRC-03. Hiệu lực và thay thế giá cũ xử lý theo SYS-PRC-04.
@row Dòng cơ bản
1. BGĐ mở nhiệm vụ; hệ thống xác minh đúng người được giao và Trưởng phòng Kinh doanh và Pháp chế đã duyệt trong đúng lượt.
2. Hiển thị bản trình, xác nhận khách hàng, căn cứ, ý kiến TP KD và bản nguồn nếu có.
3. BGĐ chọn Phê duyệt, ghi ý kiến và xác nhận.
4. Kiểm tra lại assignee, thứ tự, trạng thái, phiên bản, khách hàng, hợp đồng, phạm vi, dòng giá và thời hạn. Kiểm tra trùng theo hợp đồng + loại dịch vụ + khu vực nếu có + khoảng ngày, chỉ ngoại trừ phiên bản được thay thế hợp lệ. Với phiên bản mới, tra lại ngày và kỳ tính phí theo SYS-PRC-06. Không cho approve nếu hợp đồng đã Cancelled.
5. Trong giao dịch, ghi quyết định cuối, hoàn tất lượt, chuyển Đã duyệt, khóa nội dung, ghi audit và Outbox. Dùng cùng khóa phạm vi khi kiểm tra xung đột và ghi phê duyệt.
6. Người lập gửi chính thức theo SYS-PRC-03. Áp dụng và thay thế giá cũ chỉ qua SYS-PRC-04, kiểm tra lại trạng thái hợp đồng, ngày hiệu lực và đủ hai nhật ký gửi thành công; không chuyển Effective chỉ do đã approve.
@row Dòng thay thế
A1 tại bước 3 — Yêu cầu chỉnh sửa: nhập nội dung và lý do, đóng lượt, chuyển Yêu cầu chỉnh sửa và báo NV KD. A2 tại bước 3 hoặc 4 — Từ chối: nhập lý do, đóng lượt và chuyển Bị từ chối. Nếu có chồng thời gian ngoài các phiên bản được thay thế hợp lệ thì không approve, ghi Từ chối kèm lý do; dẫn trực tiếp US-PRC-08 AC-04. Không dùng tab US-APR đã ngừng sử dụng làm căn cứ hiện hành. A3 tại bước 4 — Mốc ngày phiên bản không còn hợp lệ: chặn approve, dùng A1; sửa ngày và lấy lại xác nhận khách hàng trước khi trình lại. A4 sau bước 6 — Ngày bắt đầu đã đến: chỉ SYS-PRC-04 được kiểm tra áp dụng. Thiếu nhật ký của khách hàng hoặc Kế toán thì giữ Đã duyệt; hợp đồng đã hủy thì chặn áp dụng và xử lý đóng bảng giá theo ghi chú tích hợp.
Với hợp đồng từ 2 tỷ, Phó Giám đốc duyệt trước, sau đó Tổng Giám đốc duyệt bước cuối; chỉ bước cuối chuyển bảng giá sang Đã duyệt.
@row Luồng ngoại lệ
E1 tại bước 1 hoặc 4 — Sai người được giao, chưa qua bước đầu hoặc bước đã hoàn tất: từ chối. E2 tại bước 4 — Thiếu ý kiến hoặc căn cứ, xác nhận không còn giá trị, dữ liệu không hợp lệ hay chưa xác minh được: không ghi approve, nêu điều kiện cần xử lý. E3 tại bước 4 hoặc 5 — Bản nội dung thay đổi hoặc có quyết định đồng thời: đọc lại kết quả; không duyệt hai lần. E4 tại bước 5 — Lỗi giao dịch: rollback. Lỗi Notification sau commit chỉ tạo trạng thái chờ gửi lại; bảng giá giữ Đã duyệt.
