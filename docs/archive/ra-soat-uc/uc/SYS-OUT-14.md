@title SYS-OUT-14 – Tra cứu lịch sử điều chỉnh và phiên bản sản lượng
@note Nguồn: US-OUT-14 (AC-01–06), UC-OUT-05 (bước 4–6, A3–A6). Mở từ SYS-OUT-13, dùng UC-CHUNG-06 theo mẫu SYS-CUS-16 và tham chiếu cách phân biệt phiên bản trong SYS-PRC-14.
@note Đặc tả use case SYS-OUT-14 – Tra cứu lịch sử điều chỉnh và phiên bản sản lượng:
@row Tên Use Case (SYS-OUT-14)
14. Tra cứu lịch sử điều chỉnh và phiên bản sản lượng
@row Tác nhân
Người dùng có quyền xem lịch sử sản lượng trong phạm vi được cấp, gồm nhân sự Khai thác, Kế toán hoặc bộ phận liên quan theo phân quyền.
@row Mục tiêu
Đối chiếu sản lượng trước/sau điều chỉnh, xác định ai đã thay đổi và căn cứ nào cho phép thay đổi, đồng thời tra được phiên bản mà từng bảng thanh toán đã sử dụng.
@row Kích hoạt
Người dùng chọn “Lịch sử điều chỉnh và phiên bản” từ chi tiết bản ghi hoặc kỳ trong SYS-OUT-13.
@row Tiền điều kiện
Người dùng đã đăng nhập, có quyền xem lịch sử và có phạm vi truy cập phù hợp với đối tượng đã chọn. Quyền mở chứng từ, hồ sơ phê duyệt và bảng thanh toán được kiểm tra trên từng đối tượng.
@row Hậu điều kiện
Hệ thống hiển thị lịch sử và các liên kết người dùng được phép xem. Thao tác tra cứu giữ nguyên dữ liệu sản lượng, trạng thái kỳ, các phiên bản và hồ sơ thanh toán.
@row Dòng cơ bản
1. Người dùng mở chi tiết bản ghi hoặc kỳ qua SYS-OUT-13 và chọn xem lịch sử. Hệ thống kiểm tra quyền xem lịch sử trên bản ghi và kỳ tương ứng.
2. Hệ thống hiển thị trạng thái hiện hành của bản ghi và trạng thái khóa của kỳ. Với kỳ đã khóa lại nhiều lần, hệ thống liệt kê các phiên bản đã chốt theo thời điểm khóa, đánh dấu phiên bản hiện hành và các phiên bản lịch sử.
3. Người dùng chọn một phiên bản và bản ghi cần đối chiếu. Hệ thống tra nhật ký theo đối tượng và phiên bản qua UC-CHUNG-06, hiển thị giá trị trước/sau theo từng lần sửa, lý do, người thực hiện, thời điểm và chứng từ nguồn theo quyền.
4. Với điều chỉnh sau mở khóa đặc biệt, người dùng mở liên kết đến đề nghị, quyết định phê duyệt, phạm vi được duyệt và các phiên bản trước/sau của lần mở khóa.
5. Người dùng xem những bảng thanh toán đã sử dụng phiên bản đang chọn. Hệ thống kiểm tra quyền với từng bảng và hiển thị tham chiếu đến đúng phiên bản dùng lúc lập bảng.
6. Người dùng chọn phiên bản khác để đối chiếu hoặc quay lại chi tiết kỳ. Kết quả tra cứu của một phiên bản luôn hiển thị dữ liệu đã lưu tại phiên bản đó.
@row Dòng thay thế
A2 – Kỳ đang mở hoặc đang điều chỉnh sau khi mở khóa (bước 2). Hệ thống ghi rõ số liệu đang xử lý, chưa chốt để thanh toán. Nếu có phiên bản đã khóa trước đó, người dùng vẫn có thể chọn xem riêng.
A3 – Chưa có điều chỉnh (bước 3). Hệ thống hiển thị trạng thái và phiên bản hiện có, kèm thông báo chưa có lịch sử điều chỉnh.
A5 – Bảng thanh toán dùng phiên bản cũ (bước 5). Hệ thống hiển thị phiên bản đã dùng và phiên bản hiện hành để người dùng đối chiếu. Nếu có chênh lệch, Kế toán xử lý theo SYS-PAY-14, nhánh A1.
@row Dòng ngoại lệ
E1 – Thiếu quyền xem lịch sử hoặc bản ghi ngoài phạm vi (bước 1–3). Hệ thống từ chối truy cập lịch sử, kể cả khi người dùng mở liên kết trực tiếp.
E4 – Chứng từ, đề nghị, quyết định hoặc bảng thanh toán vượt quyền (bước 3–5). Hệ thống chỉ trả các mục được phép xem và kiểm tra lại quyền khi mở liên kết.
E6 – Không tải được phiên bản hoặc nhật ký đã chọn (bước 2–6). Hệ thống chỉ rõ phần chưa tải được, cho phép thử lại và giữ đúng phiên bản đang tra cứu.
