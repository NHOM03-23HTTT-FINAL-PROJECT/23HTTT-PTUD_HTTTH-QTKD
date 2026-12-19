@title SYS-PRC-02 – Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng
@note nguồn SYS-PRC-02 - Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng
@row Tên UC (SYS-PRC-02)
2.Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng
@row Actor
Nhân viên Kinh doanh.
@row Mô tả
Cho phép Nhân viên Kinh doanh gửi bảng giá dự thảo cho khách hàng (qua email nếu không gặp trực tiếp, còn gặp trực tiếp thì export ra file sau đó gửi cho khách hàng xem), ghi nhận phản hồi đồng ý hoặc không đồng ý kèm tài liệu xác nhận trên chính bảng giá, làm căn cứ trình duyệt. Áp dụng cả với phiên bản mới đang ở trạng thái dự thảo.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên chọn gửi bảng giá dự thảo sau khi lập hoặc điều chỉnh, hoặc chọn ghi nhận phản hồi sau khi nhận được ý kiến khách hàng.
@row Tiền điều kiện
1. Nhân viên đã đăng nhập và có quyền xử lý bảng giá.
2. Bảng giá đã tồn tại ở trạng thái **Dự thảo**, **Yêu cầu chỉnh sửa** hoặc **Bị từ chối**, có thông tin khách hàng nhận bảng giá.
@row Hậu điều kiện
Thành công: Bảng giá được gửi; người gửi và thời điểm gửi được lưu; phản hồi đồng ý của khách hàng và tài liệu xác nhận được ghi nhận trên bảng giá. Bảng giá giữ nguyên trạng thái hiện tại (**Dự thảo**, **Yêu cầu chỉnh sửa** hoặc **Bị từ chối**) và đáp ứng điều kiện xác nhận của khách hàng để tiếp tục **SYS-PRC-09 - Trình duyệt bảng giá**.
Trường hợp chưa có phản hồi hoặc khách hàng chưa đồng ý: Giữ lịch sử gửi, phản hồi đã ghi nhận; chưa cho phép trình duyệt khi chưa có xác nhận đồng ý cho nội dung cần trình. Trường hợp hủy: Xử lý theo **SYS-PRC-07**.
@row Dòng cơ bản
Nhân viên mở bảng giá và chọn chức năng gửi cho khách hàng. Hệ thống hiển thị nội dung bảng giá, thông tin khách hàng và lịch sử gửi, phản hồi đã có. Nhân viên kiểm tra nội dung và gửi bảng giá cho khách hàng qua email (gặp trực tiếp thì xem A5).
Hệ thống ghi nhận lần gửi vào lịch sử của bảng giá, gồm người gửi, thời điểm gửi, hình thức gửi và nội dung bảng giá đã gửi.
Khách hàng xem xét bảng giá và phản hồi đồng ý cho Nhân viên Kinh doanh.
Nhân viên mở chức năng ghi nhận phản hồi trên chính bảng giá, chọn **Đồng ý** và đính kèm tài liệu xác nhận, chẳng hạn email hoặc văn bản có chữ ký.
Hệ thống kiểm tra phản hồi đã có tài liệu xác nhận kèm theo.
Hệ thống lưu phản hồi, tài liệu xác nhận vào lịch sử của bảng giá và ghi nhận nội dung bảng giá (tại thời điểm xác nhận) đã được khách hàng đồng ý. Các lần gửi và phản hồi trước được giữ nguyên.
Hệ thống thông báo ghi nhận thành công. Nhân viên có thể tiếp tục **SYS-PRC-09**; việc trình duyệt được thực hiện trong use case đó. Use case kết thúc.
@row Dòng thay thế
**A1 - Chưa nhận được phản hồi**
Tại bước 5, nếu khách hàng chưa phản hồi, bảng giá giữ trạng thái **Dự thảo** và lịch sử gửi được giữ lại. Chưa cho phép trình duyệt khi chưa có xác nhận đồng ý. Khi nhận được phản hồi, nhân viên tiếp tục từ bước 6.
**A2 - Khách hàng không đồng ý**
Tại bước 5, nếu khách hàng không đồng ý, nhân viên ghi nhận **Không đồng ý** kèm tài liệu xác nhận. Hệ thống lưu phản hồi trong lịch sử. Nhân viên trao đổi lại với khách hàng và chỉnh sửa theo **SYS-PRC-08**, sau đó quay lại bước 1 để gửi lại. Mỗi lần gửi và phản hồi đều được lưu.
**A3 - Hai bên không thống nhất**
Trong luồng A2, nếu hai bên không thống nhất được giá, nhân viên thực hiện **SYS-PRC-07 - Hủy bảng giá dự thảo**, bắt buộc ghi lý do hủy. Use case này kết thúc; kết quả hủy được xử lý theo SYS-PRC-07.
**A4 - Ghi nhận phản hồi cho bảng giá đã gửi** Nếu bảng giá đã được gửi và nhân viên mở chức năng để ghi nhận phản hồi mới nhận được, hệ thống hiển thị lịch sử gửi, phản hồi; nhân viên tiếp tục từ bước 6.
Nếu phản hồi là không đồng ý, thực hiện luồng A2.
**A5 - Gửi bằng file khi gặp trực tiếp**
Tại bước 3, nếu gặp khách hàng trực tiếp, nhân viên export bảng giá ra file và trao cho khách hàng; hệ thống ghi nhận lần gửi với hình thức **Export file** như bước 4. Tiếp tục bước 5.
**A6 - Bảng giá bị sửa sau khi khách hàng đã đồng ý**
Nếu sau bước 8 bảng giá được sửa phạm vi áp dụng, dòng giá, dịch vụ hoặc thời gian hiệu lực (SYS-PRC-08), xác nhận đồng ý trước đó không còn giá trị để trình duyệt; nhân viên quay lại bước 1 để gửi lại.
Khách hàng cũng có thể phản hồi trực tiếp qua đường dẫn trong email gửi bảng giá.
@row Dòng ngoại lệ
**E1 - Thiếu tài liệu xác nhận**
Tại bước 7, nếu chưa đính kèm tài liệu xác nhận, hệ thống thông báo cần bổ sung và chưa lưu phản hồi. Nhân viên bổ sung tại bước 6 rồi thực hiện lại. Quy tắc này cũng áp dụng khi ghi nhận phản hồi **Không đồng ý** trong luồng A2.
**E2 - Chưa có xác nhận đồng ý khi yêu cầu trình duyệt**
Nếu nhân viên yêu cầu trình duyệt khi khách hàng chưa xác nhận đồng ý, hệ thống không cho phép trình và thông báo cần hoàn tất xác nhận. Nhân viên tiếp tục xử lý phản hồi theo use case này; việc kiểm tra trình duyệt thuộc **SYS-PRC-09**.
