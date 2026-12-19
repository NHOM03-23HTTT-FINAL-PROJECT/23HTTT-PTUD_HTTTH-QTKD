@title SYS-PRC-05 – Tạo phiên bản mới bảng giá
@note nguồn từ SYS-PRC-13 - Tạo phiên bản mới bảng giá
@row Tên UC (SYS-PRC-05)
5. Tạo phiên bản mới bảng giá
@row Actor
Nhân viên Kinh doanh có quyền lập và xử lý bảng giá trong phạm vi được giao.
@row Mô tả
Tạo phiên bản dự thảo từ bảng giá đã duyệt hoặc đang áp dụng để điều chỉnh giá trong cùng phạm vi, đồng thời giữ nội dung bảng giá gốc và căn cứ đối chiếu các bảng thanh toán đã lập.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên chọn “Tạo phiên bản mới” khi cần đổi giá. Phụ lục hợp đồng thay đổi đơn giá hoặc bổ sung dịch vụ có hiệu lực cũng kích hoạt nhắc việc cho Phòng Kinh doanh.
@row Tiền điều kiện
Nhân viên đã đăng nhập và có quyền xử lý bảng giá được chọn. Bảng giá gốc đã tồn tại. Bảng giá đủ điều kiện làm nguồn tạo phiên bản khi đang ở trạng thái Đã duyệt hoặc Đang áp dụng.
@row Hậu điều kiện
Phiên bản được lưu ở trạng thái Dự thảo (Draft), giữ phạm vi áp dụng và có số phiên bản, liên kết đến bảng giá gốc, lý do điều chỉnh và phụ lục nếu có. Bảng giá gốc giữ nguyên nội dung và tiếp tục áp dụng theo thời hạn của nó cho đến khi phiên bản mới có hiệu lực. Đơn giá đã lưu trên bảng thanh toán được giữ nguyên.
@row Dòng cơ bản
Nhân viên mở bảng giá cùng phạm vi và chọn “Tạo phiên bản mới”, hoặc mở bảng giá từ thông báo phụ lục theo A1.3. Hệ thống kiểm tra quyền và chọn phiên bản mới nhất trong chuỗi đang Đã duyệt hoặc Đang áp dụng. Nếu đã có bản điều chỉnh chưa duyệt đang xử lý, mở bản đó theo A1.1. Hệ thống tạo biểu mẫu dựa trên nội dung bảng giá gốc, hiển thị tham chiếu và số phiên bản dự kiến. Phạm vi khách hàng, hợp đồng, dịch vụ và khu vực nếu có được giữ nguyên. Nhân viên ghi lý do điều chỉnh, cập nhật các đơn giá trong phạm vi hiện có và liên kết phụ lục hợp đồng nếu có. Nhân viên xác định ngày bắt đầu theo SYS-PRC-06. Hệ thống điền mặc định ngày kết thúc bằng ngày kết thúc của bảng giá gốc. Nếu nhân viên thay đổi, ngày kết thúc phải nằm trong thời hạn hợp đồng và từ ngày bắt đầu trở đi. Khi nhân viên lưu, hệ thống kiểm tra lại quyền, phiên bản nguồn mới nhất đủ điều kiện, phạm vi, lý do, dòng giá và ngày hiệu lực. Nếu đã có bản điều chỉnh chưa được duyệt, xử lý theo A1.1. Nếu dữ liệu hợp lệ, hệ thống lưu bản Dự thảo, số phiên bản và tham chiếu đến phiên bản nguồn. Nhân viên gửi phiên bản mới cho khách hàng theo SYS-PRC-02. Khi gửi qua email, hệ thống dùng lại luồng gửi email của SYS-PRC-02. Nhân viên ghi nhận xác nhận đồng ý của khách hàng cho đúng nội dung rồi trình duyệt theo SYS-PRC-09. Việc phê duyệt thực hiện theo SYS-PRC-11 và SYS-PRC-12. Sau khi duyệt, hệ thống xử lý hiệu lực theo SYS-PRC-04. Nếu hai phiên bản cùng ngày bắt đầu, áp dụng SYS-PRC-04 A5.1 khi đủ điều kiện. Nếu bản liền trước bắt đầu sớm hơn, hệ thống xác định khoảng áp dụng của bản đó trước. Trong lúc bản liền trước chưa hoàn tất gửi và khoảng áp dụng còn chờ xác định, bản mới giữ trạng thái Đã duyệt và hệ thống báo Phòng Kinh doanh hoàn tất gửi.
@row Dòng thay thế
**A1.1 - Đã có phiên bản điều chỉnh đang xử lý** Tại bước 1 hoặc 5, nếu cùng chuỗi đã có phiên bản điều chỉnh chưa được duyệt đang xử lý, hệ thống mở phiên bản đó để tiếp tục theo trạng thái hiện tại. Hai yêu cầu tạo đồng thời chỉ ghi nhận một bản điều chỉnh đang xử lý.
**A1.2 - Bảng giá gốc đã bị thay thế hoặc hết hiệu lực** Tại bước 1 hoặc 5, nếu bảng giá được chọn đã Bị thay thế hoặc Hết hiệu lực, hệ thống dừng tạo từ bảng giá này. Nhân viên chọn phiên bản mới nhất cùng phạm vi đang Đã duyệt hoặc Đang áp dụng, hoặc lập bảng giá mới theo SYS-PRC-01.
**A1.3 - Mở bảng giá từ thông báo phụ lục có hiệu lực** Tại bước 1, Nhân viên Kinh doanh mở bảng giá liên quan từ thông báo phụ lục có hiệu lực. Nếu phụ lục vừa đổi giá dịch vụ đã có vừa thêm dịch vụ ngoài phạm vi, nhân viên tạo phiên bản để đổi giá các dịch vụ đã có và lập bảng giá riêng cho dịch vụ mới theo A2.
**A2 - Điều chỉnh làm thay đổi phạm vi áp dụng** Tại bước 2, 3 hoặc 5, nếu cần thêm hoặc bỏ dịch vụ hay thay đổi phạm vi, nhân viên lập bảng giá mới theo SYS-PRC-01. Thời gian hiệu lực không được trùng với bảng giá gốc trên các dịch vụ giao nhau theo US-PRC-01 AC-08.
**A6.1 - Khách hàng không đồng ý hoặc phiên bản bị từ chối** Tại bước 6, nếu khách hàng chưa đồng ý, nhân viên tiếp tục trao đổi và xử lý theo SYS-PRC-02. Khi hai bên không thống nhất hoặc bản bị từ chối và không trình lại, nhân viên hủy bản điều chỉnh theo SYS-PRC-07. Bảng giá gốc tiếp tục áp dụng theo thời hạn của nó.
**A6.2 - Bảng giá gốc hết hạn khi bản mới còn chờ duyệt** Tại bước 6, bảng giá gốc chuyển sang Hết hiệu lực theo US-PRC-16 và phiên bản mới tiếp tục quy trình duyệt. Khi bản mới đủ điều kiện, bảng giá gốc giữ trạng thái Hết hiệu lực và khoảng áp dụng lịch sử được xác định theo SYS-PRC-04 A5.2.
@row Dòng ngoại lệ
**E1 - Thiếu quyền hoặc bảng giá gốc không đủ điều kiện** Tại bước 1 hoặc 5, hệ thống từ chối tạo và thông báo lý do khi thiếu quyền hoặc trạng thái nguồn không cho phép. Bảng giá Bị thay thế hoặc Hết hiệu lực được xử lý theo A1.2.
**E2 - Dữ liệu điều chỉnh chưa hợp lệ** Tại bước 5, hệ thống chỉ rõ lý do còn thiếu, dòng giá chưa hợp lệ hoặc điều kiện ngày chưa đạt. Nhân viên điều chỉnh ở bước 3 hoặc 4 rồi lưu lại.
