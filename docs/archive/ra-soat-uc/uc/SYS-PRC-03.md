@title SYS-PRC-03 – Gửi bảng giá đã duyệt cho khách hàng và Phòng Kế toán
@row Tên UC (SYS-PRC-03)
3. Gửi bảng giá đã duyệt cho khách hàng và Phòng Kế toán
@row Actor
Nhân viên Kinh doanh.
@row Mô tả
Cho phép Nhân viên Kinh doanh gửi chính thức bảng giá đã duyệt cho khách hàng qua email và Phòng Kế toán qua nội bộ. Hệ thống lưu nhật ký gửi cho từng bên để xác định đã hoàn tất điều kiện gửi trước khi đưa bảng giá vào áp dụng theo SYS-PRC-04.
@row Độ ưu tiên
Cao
@row Trigger
Sau khi bảng giá được Ban Giám đốc phê duyệt, Nhân viên Kinh doanh chọn chức năng gửi chính thức cho khách hàng và Phòng Kế toán.
@row Tiền điều kiện
1. Nhân viên đã đăng nhập và có quyền gửi bảng giá.
2. Bảng giá đã được Ban Giám đốc phê duyệt và đang ở trạng thái **Đã duyệt (Approved)**.
@row Hậu điều kiện
**Thành công:** Bảng giá đã được gửi thành công cho khách hàng và Phòng Kế toán. Hệ thống lưu đủ nhật ký gửi thành công đúng bảng giá/phiên bản cho cả hai bên, hoàn tất điều kiện gửi để tiếp tục SYS-PRC-04. Không yêu cầu hai bên xác nhận đã nhận.
**Chưa hoàn tất:** Nếu thiếu nhật ký gửi thành công của một bên, bảng giá giữ trạng thái **Đã duyệt** và chưa được chuyển sang **Đang áp dụng**. Nhật ký gửi thành công đã có được giữ nguyên.
@row Dòng cơ bản
Nhân viên Kinh doanh mở bảng giá đã duyệt và chọn chức năng gửi chính thức (gửi qua email cho khách hàng, gửi nội bộ cho Phòng Kế toán).
Hệ thống kiểm tra bảng giá ở trạng thái **Đã duyệt**, hiển thị nội dung đã được phê duyệt, ngày bắt đầu áp dụng và lịch sử gửi cho từng bên.
Hệ thống hiển thị thông báo gửi khách hàng, nêu rõ ngày bắt đầu áp dụng.
Nhân viên kiểm tra thông tin và yêu cầu gửi bảng giá cho khách hàng.
Hệ thống thực hiện gửi đúng nội dung bảng giá đã được phê duyệt. Khi gửi thành công, hệ thống lưu nhật ký gửi cho khách hàng, gồm bảng giá/phiên bản, người gửi, bên nhận, thời điểm, hình thức và kết quả gửi.
Nhân viên yêu cầu gửi bảng giá cho Phòng Kế toán.
Hệ thống gửi bảng giá đã duyệt kèm thông báo ngày bắt đầu áp dụng. Khi gửi thành công, hệ thống lưu nhật ký gửi cho Phòng Kế toán với các thông tin tương ứng bước 5.
Hệ thống kiểm tra đã có đủ nhật ký gửi thành công đúng bảng giá/phiên bản cho cả hai bên, ghi nhận hoàn tất điều kiện gửi và thông báo thành công.
Việc đưa bảng giá vào áp dụng được thực hiện theo SYS-PRC-04; nếu ngày bắt đầu đã đến thì thực hiện ngay. Use case kết thúc.
@row Dòng thay thế
**A1 - Bảng giá thay thế bảng giá cũ:**
Tại bước 3, nếu đây là bảng giá thay thế, thông báo gửi khách hàng nêu rõ bảng giá cũ thôi áp dụng từ ngày bắt đầu của bảng giá mới. Sau đó tiếp tục bước 4.
**A2 - Đã gửi thành công cho một bên:**
Tại bước 2, nếu đã có nhật ký gửi thành công đúng bảng giá/phiên bản cho một bên, hệ thống giữ nguyên nhật ký đó. Nhân viên tiếp tục gửi cho bên còn thiếu tại bước 4 hoặc bước 6. Sau khi lưu đủ nhật ký của cả hai bên, tiếp tục bước 8.
**A3 - Tự ghi nhận khi khách hàng ký văn bản:** Bảng giá gửi kèm hợp đồng hoặc phụ lục được ghi nhận đã gửi cho khách hàng và Kế toán trưởng khi khách hàng ký, không cần thao tác gửi.
**A4 - Sửa nội dung thông báo hoặc chọn người nhận:** Người lập bảng giá sửa nội dung thông báo (tối đa 5000 ký tự) và chọn lại người liên hệ nhận email trước khi gửi.
@row Dòng ngoại lệ
**E1 - Bảng giá không ở trạng thái Đã duyệt:**
Tại bước 2, nếu bảng giá không ở trạng thái **Đã duyệt**, hệ thống không cho gửi và thông báo trạng thái hiện tại. Use case kết thúc.
**E2 - Gửi thất bại hoặc chưa lưu được nhật ký**
Tại bước 4-7, nếu gửi thất bại hoặc chưa lưu được nhật ký gửi thành công cho một bên, hệ thống thông báo bên chưa hoàn tất và chưa ghi nhận hoàn tất điều kiện gửi.
Bảng giá giữ trạng thái **Đã duyệt** và chưa được chuyển sang **Đang áp dụng**.
Nhân viên hoàn tất việc gửi và ghi nhận nhật ký cho bên đó, sau đó tiếp tục kiểm tra tại bước 8.
Nhật ký thành công của bên còn lại được giữ nguyên.
