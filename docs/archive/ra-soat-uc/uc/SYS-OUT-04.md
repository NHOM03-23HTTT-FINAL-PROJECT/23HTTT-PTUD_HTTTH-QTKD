@title SYS-OUT-04 – Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ
@row Tên UC
Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ
@row Use case ID
SYS-OUT-04
@row Mô tả
Điều chỉnh bản ghi sai lệch theo chứng từ đã xác minh trước khi trình khóa kỳ. Người thực hiện có thể điều chỉnh bản ghi thuộc phạm vi mở khóa hợp lệ theo SYS-OUT-09.
@row Actor
Nhân viên Khai thác có quyền điều chỉnh bản ghi.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên phát hiện sai lệch và chọn Điều chỉnh từ chi tiết bản ghi.
@row Tiền điều kiện
Người dùng đã đăng nhập và được phép điều chỉnh bản ghi trong phạm vi phụ trách. Bản ghi tồn tại. Kỳ của hợp đồng đang mở hoặc bản ghi thuộc phạm vi đã được mở khóa hợp lệ theo SYS-OUT-09. Có lý do và chứng từ hoặc thông tin xác nhận làm căn cứ thay đổi.
@row Hậu điều kiện
Hệ thống lưu phiên bản mới, giữ giá trị trước/sau và ghi lý do, căn cứ, người thực hiện, thời điểm điều chỉnh. Số liệu tổng hợp của kỳ chưa khóa phản ánh phiên bản hiện hành. Yêu cầu đối soát được theo dõi riêng theo SYS-OUT-02 A2. Nếu điều chỉnh bị từ chối, hệ thống giữ nguyên phiên bản hiện hành.
@row Luồng cơ bản
Nhân viên mở chi tiết bản ghi và chọn Điều chỉnh. Hệ thống kiểm tra quyền, trạng thái kỳ và hiển thị phiên bản hiện hành cùng các chứng từ liên quan. Nhân viên đối chiếu với chứng từ gốc rồi sửa dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện hoặc khu vực theo căn cứ hợp lệ. Nhân viên nhập lý do điều chỉnh, cung cấp căn cứ và chọn Lưu. Hệ thống áp dụng các điều kiện ghi nhận của SYS-OUT-01 và kiểm tra lại quyền, trạng thái kỳ và phiên bản hiện hành. Hệ thống lưu thông tin thay đổi cùng phiên bản mới và cập nhật số liệu tổng hợp của kỳ trong cùng giao dịch. Hệ thống hiển thị kết quả lưu, số liệu hiện hành và trạng thái xác nhận. Nhân viên có thể kiểm tra kết quả trước khi tổng hợp theo SYS-OUT-06.
Mỗi lần điều chỉnh bắt buộc có lý do (tối đa 1000 ký tự) và một chứng từ đính kèm. Dòng nhận từ khu vực muốn đổi số liệu phải được bàn giao lại (SYS-ARE-15).
@row Luồng thay thế
**A1 · Thiếu lý do, căn cứ hoặc có dữ liệu chưa hợp lệ (bước 2–3)**. Hệ thống chỉ rõ nội dung cần bổ sung, chặn lưu và cho phép nhân viên sửa lại.
**A2 · Hủy trước khi lưu (bước 2–3)**. Hệ thống kết thúc thao tác, giữ dữ liệu hiện hành và không tạo phiên bản mới.
**A3 · Thay đổi nội dung đã xác nhận từ SYS-ARE-15 (bước 3). Nhân viên đối soát và xác nhận lại dữ liệu tại nguồn trước khi lưu. Nếu thiếu xác nhận nguồn, hệ thống từ chối lưu và giữ nguyên phiên bản hiện hành. Nếu có yêu cầu đối soát, việc kết thúc yêu cầu tuân theo SYS-OUT-02 A2.**
**A4 · Điều chỉnh sau khi mở khóa hợp lệ (bước 3–4)**. Hệ thống kiểm tra bản ghi thuộc phạm vi đã được mở và liên kết phiên bản điều chỉnh với hồ sơ mở khóa được phê duyệt.
@row Luồng ngoại lệ
**E1 · Người dùng thiếu quyền hoặc bản ghi ngoài phạm vi (bước 1 hoặc 3)**. Hệ thống từ chối truy cập hoặc lưu.
**E2 · Kỳ đã khóa và bản ghi chưa được mở khóa hợp lệ (bước 1 hoặc 3)**. Hệ thống chặn sửa trực tiếp và dẫn chiếu SYS-OUT-09.
**E3 · Bản ghi đã đổi phiên bản (bước 3)**. Hệ thống chặn ghi đè và yêu cầu tải lại dữ liệu để đối chiếu.
**E4 · Lỗi lưu dữ liệu, lịch sử hoặc số liệu tổng hợp (bước 4)**. Hệ thống hoàn tác giao dịch và báo điều chỉnh chưa được lưu.
