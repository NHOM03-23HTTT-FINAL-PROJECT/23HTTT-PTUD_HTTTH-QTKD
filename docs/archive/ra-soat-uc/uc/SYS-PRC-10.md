@title SYS-PRC-10 – Rút bảng giá đang chờ duyệt
@note Rút bảng giá đang chờ duyệt (tương ứng US-PRC-06)
@row Tên UC
10.Rút bảng giá đang chờ duyệt
@row Use case ID
SYS-PRC-10
@row Mô tả
Cho phép người đã trình rút bảng giá đang Chờ duyệt khi Trưởng phòng Kinh doanh chưa ghi quyết định ở bước đầu, để chỉnh sửa hoặc hủy bảng giá theo quy trình tương ứng.
@row Actor
Nhân viên Kinh doanh đã trình bảng giá.
@row Độ ưu tiên
Cao
@row Trigger
Người đã trình chọn Rút trình duyệt trên bảng giá Chờ duyệt.
@row Tiền điều kiện
Người thao tác đã đăng nhập và là người trình của lượt hiện tại; bảng giá Chờ duyệt; Trưởng phòng Kinh doanh chưa ghi nhận quyết định ở bước đầu. Trong bản này, chỉ mở hoặc tiếp nhận để xem chưa được tính là quyết định; approve, yêu cầu chỉnh sửa hoặc từ chối mới được tính là đã xử lý bước đầu. Đây là cách làm rõ mốc rút từ Sprint plan.
@row Hậu điều kiện
Thành công: bảng giá về Dự thảo; lượt hiện tại kết thúc với kết quả Đã rút, các nhiệm vụ còn chờ mất hiệu lực. Nội dung, căn cứ và lịch sử được giữ nguyên. Thất bại: giữ kết quả đã lưu, không rút một phần. Quy ước đề xuất: sau khi rút, hồ sơ về Dự thảo; trình lại tạo lượt mới từ bước đầu.
@row Dòng cơ bản
1. Người đã trình mở bảng giá, chọn Rút trình duyệt.
2. Hệ thống kiểm tra người trình, Chờ duyệt và bước đầu chưa có quyết định; hiển thị lý do rút và cảnh báo kết thúc lượt hiện tại.
3. Người dùng nhập lý do, xác nhận rút.
4. Hệ thống khóa hoặc kiểm tra phiên bản hồ sơ, lượt và bước đầu; xác minh lại điều kiện rút.
5. Trong cùng giao dịch, hệ thống ghi lượt Đã rút, đóng nhiệm vụ chờ, chuyển bảng giá về Dự thảo và lưu audit, Outbox. Xác nhận khách hàng không tự mất hiệu lực do thao tác rút; nếu sửa nội dung chính sau đó thì phải xác nhận lại theo SYS-PRC-02.
6. Hệ thống trả kết quả thành công, mở các thao tác được phép theo trạng thái Dự thảo. Người duyệt nhận thông báo thu hồi bất đồng bộ.
@row Dòng thay thế
A1 tại bước 3 — Không xác nhận: không rút và kết thúc. A2 sau bước 6 — Cần thay đổi nội dung chính: tiếp tục SYS-PRC-08, SYS-PRC-02 rồi SYS-PRC-09; không khôi phục lượt đã rút. A3 sau bước 6 — Không tiếp tục xử lý: thực hiện SYS-PRC-07 để hủy bảng giá kèm lý do.
@row Luồng ngoại lệ
E1 tại bước 2 hoặc 4 — Không phải người trình hoặc không còn Chờ duyệt: từ chối, hiển thị trạng thái hiện tại. E2 tại bước 4 — TP KD đã quyết định trước khi yêu cầu rút ghi thành công: không rút. Nếu còn chờ cấp sau, người dùng phối hợp người duyệt hiện tại yêu cầu chỉnh sửa. E3 tại bước 3 — Thiếu lý do: giữ hộp thoại, yêu cầu bổ sung. E4 tại bước 5 — Không lưu được: rollback toàn bộ. Thông báo thất bại sau commit được gửi lại, không khôi phục lượt đã rút.
