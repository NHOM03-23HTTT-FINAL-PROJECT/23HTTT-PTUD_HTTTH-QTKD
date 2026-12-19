@title SYS-PRC-11 – Xem xét và phê duyệt bảng giá ở cấp Trưởng phòng Kinh doanh
@note Xem xét và phê duyệt bảng giá ở cấp Trưởng phòng Kinh doanh (tương ứng US-PRC-07)
@row Tên UC
11 Xem xét và phê duyệt bảng giá ở cấp Trưởng phòng Kinh doanh
@row Use case ID
SYS-PRC-11
@row Mô tả
Cho phép Trưởng phòng Kinh doanh được giao bước hiện tại rà soát đúng bản bảng giá đã trình và chọn phê duyệt, yêu cầu chỉnh sửa hoặc từ chối. Phê duyệt ở cấp này chỉ chuyển hồ sơ đến Ban Giám đốc.
@row Actor
Trưởng phòng Kinh doanh được giao bước hiện tại.
@row Độ ưu tiên
Cao
@row Trigger
TP KD mở nhiệm vụ duyệt bảng giá được giao và chọn một quyết định.
@row Tiền điều kiện
Đã đăng nhập; bảng giá Chờ duyệt; lượt đang hoạt động; bước TP KD đang chờ và người thao tác là assignee của bước đó.
@row Hậu điều kiện
Phê duyệt: bước TP KD hoàn tất, chuyển nhiệm vụ đến BGĐ, bảng giá vẫn Chờ duyệt. Yêu cầu chỉnh sửa: bảng giá về Yêu cầu chỉnh sửa. Từ chối: bảng giá Bị từ chối. Hai quyết định trả hồ sơ kết thúc lượt; lịch sử được bảo toàn. Quy ước đề xuất: trình lại mở lượt mới từ TP KD, không dùng lại quyết định cũ cho nội dung mới.
@row Dòng cơ bản
1. TP KD mở nhiệm vụ bảng giá được giao.
2. Hệ thống kiểm tra đúng người được giao, bước hiện tại, lượt còn hoạt động; hiển thị đúng bản trình, xác nhận khách hàng, tài liệu và bản nguồn nếu có.
3. TP KD xem xét và chọn Phê duyệt kèm ý kiến.
4. Ngay trước khi ghi quyết định, hệ thống kiểm tra lại assignee, trạng thái và phiên bản, đồng thời kiểm tra chồng thời gian theo hợp đồng + loại dịch vụ + khu vực nếu có + khoảng ngày với bảng giá Đã duyệt hoặc Đang áp dụng; chỉ ngoại trừ phiên bản được thay thế hợp lệ. Đọc và kiểm tra dưới cùng cơ chế khóa phạm vi hoặc serialize để hai hồ sơ không cùng vượt qua kiểm tra.
5. Nếu hợp lệ, chuyển sang bước Rà soát pháp lý (SYS-PRC-15); chưa có người được giao thì chờ phân công.
6. Trong giao dịch, hoàn tất bước Rà soát kinh doanh, kích hoạt bước Rà soát pháp lý, giữ bảng giá đang duyệt; lưu nhật ký và thông báo.
7. Trả kết quả, hiển thị người đang xử lý hoặc Chờ phân công; gửi thông báo bất đồng bộ.
@row Dòng thay thế
A1 tại bước 3 — Yêu cầu chỉnh sửa: nhập nội dung và lý do; kiểm tra như bước 4 về quyền, trạng thái và phiên bản rồi kết thúc lượt, chuyển Yêu cầu chỉnh sửa, trả NV KD. Trình lại mở lượt mới từ TP KD. A2 tại bước 3 — Từ chối: bắt buộc lý do; kết thúc lượt, chuyển Bị từ chối và báo NV KD. Không tự hủy bảng giá. A3 tại bước 5 — Chưa phân công BGĐ: hiển thị Chờ phân công. Chỉ người có thẩm quyền phân công được giao cho ứng viên hợp lệ; sau khi giao, nhiệm vụ chuyển Chờ xử lý, bảng giá vẫn Chờ duyệt. A4 tại bước 4 — Có bảng giá khác được duyệt trùng trong thời gian chờ: không ghi Phê duyệt hoặc chuyển BGĐ. TP KD ghi Từ chối kèm lý do, chỉ rõ bảng giá, dịch vụ, khu vực và khoảng ngày xung đột theo US-PRC-07 AC-09 và UC-PRC-03 A4; giữ bản trình và lịch sử.
@row Luồng ngoại lệ
E1 — Sai assignee, sai bước, nhiệm vụ đã đóng hoặc lượt đã rút: từ chối, không ghi quyết định. E2 — Thiếu ý kiến, nội dung cần sửa hoặc lý do từ chối: yêu cầu bổ sung, giữ trạng thái. E3 — Phiên bản thay đổi, hợp đồng không còn hợp lệ hoặc xung đột đồng thời: đọc lại dữ liệu và báo nguyên nhân, không ghi đè hoặc hoàn tất bước hai lần. Xung đột giá xử lý A4. E4 — Lỗi lưu hoặc cấu hình bước tiếp theo: rollback, không chuyển bước dở dang. Lỗi thông báo sau commit được retry, không đảo quyết định.
