# SYS-CUS-07 – Thay đổi mã số thuế có kiểm soát

## Tác nhân

Trưởng phòng Kinh doanh.

## Mục tiêu

Cập nhật mã số thuế của khách hàng và lưu căn cứ đối chiếu để truy vết thông tin định danh trước và sau thay đổi.

## Kích hoạt

Trưởng phòng chọn Thay đổi mã số thuế cạnh ô mã số thuế trên giao diện Chỉnh sửa thông tin của SYS-CUS-02.

## Tiền điều kiện

Trưởng phòng đã đăng nhập và có quyền xem hồ sơ. Hồ sơ khách hàng đã tồn tại và đang được mở trong SYS-CUS-02.

## Hậu điều kiện

Khi lưu thành công, hồ sơ hiển thị mã số thuế mới và giữ nguyên mã khách hàng. Lịch sử ghi mã số thuế trước và sau, lý do, căn cứ đối chiếu, người thực hiện và thời điểm thay đổi. Hợp đồng và bảng thanh toán đã chốt tiếp tục sử dụng thông tin định danh đã lưu trên từng hồ sơ. Khi lưu thất bại, hệ thống hoàn tác các thay đổi của lần lưu đó.

## Dòng cơ bản

Hệ thống nhận mã khách hàng từ SYS-CUS-02 để xác định hồ sơ cần cập nhật. Hệ thống kiểm tra quyền riêng Thay đổi mã số thuế và phạm vi hồ sơ được giao. Quyền này được gán cho vai trò Trưởng phòng Kinh doanh. Nếu thiếu quyền hoặc hồ sơ ngoài phạm vi được giao, xử lý theo A2. Hệ thống tải thông tin định danh và ghi nhận mã số thuế đang lưu để đối chiếu khi Trưởng phòng gửi yêu cầu cập nhật. Hệ thống hiển thị mã khách hàng, tên khách hàng và mã số thuế hiện tại ở chế độ chỉ đọc. Biểu mẫu có bốn ô bắt buộc gồm mã số thuế mới, lý do thay đổi, căn cứ đối chiếu và bên đứng tên (Cùng bên đứng tên hoặc Khác bên đứng tên). Trưởng phòng đối chiếu giấy tờ đăng ký hoặc kết quả tra cứu để xác nhận mã mới thuộc cùng bên đứng tên hồ sơ, rồi nhập mã mới, lý do, căn cứ và chọn bên đứng tên. Khi rời ô mã số thuế mới, hệ thống kiểm tra sớm và báo ngay nếu mã đã có trong danh mục. Nếu mã mới thuộc bên đứng tên khác, xử lý theo A5. Trưởng phòng chọn Lưu. Nếu chọn Hủy, xử lý theo A6. Hệ thống kiểm tra lại quyền, phạm vi hồ sơ và mã số thuế đang lưu so với lúc mở biểu mẫu. Hệ thống kiểm tra thông tin bắt buộc và định dạng của mã mới, chuẩn hóa mã thành chuỗi chữ số, giữ số 0 ở đầu và kiểm tra trùng với khách hàng khác trong toàn bộ danh mục, kể cả khách hàng Tạm ngưng. Hệ thống cập nhật mã số thuế và ghi lịch sử thay đổi trong cùng một lần lưu. Hệ thống thông báo thành công và hiển thị chi tiết khách hàng với mã số thuế mới.

## Dòng thay thế

**A2 – Thiếu quyền thay đổi mã số thuế hoặc hồ sơ ngoài phạm vi được giao.** Hệ thống từ chối mở biểu mẫu đổi mã số thuế. Nếu Trưởng phòng vẫn có quyền xem hồ sơ, mã số thuế hiện tại tiếp tục hiển thị ở chế độ chỉ đọc. Kết thúc use case.

**A5 – Mã mới thuộc bên đứng tên khác.** Khi chọn Khác bên đứng tên, hệ thống hiển thị cảnh báo và không cho lưu. Trưởng phòng dừng thao tác và chuyển thông tin cho Pháp chế và Kế toán rà soát hợp đồng, chứng từ. Kết thúc use case.

**A6 – Hủy trước khi lưu.** Hệ thống đóng biểu mẫu đổi mã số thuế và hiển thị lại thông tin đã lưu trên màn Chỉnh sửa thông tin. Kết thúc use case.

**A7.1 – Trưởng phòng mất quyền thay đổi mã số thuế hoặc hồ sơ ra ngoài phạm vi được giao.** Hệ thống từ chối lưu, thông báo về quyền truy cập và kết thúc use case.

**A7.2 – Mã số thuế đã thuộc khách hàng khác.** Hệ thống báo trùng và từ chối lưu. Trưởng phòng quay lại bước 5 để đối chiếu mã đã nhập.

**A7.3 – Mã số thuế trên hồ sơ đã thay đổi.** Hệ thống dừng lần lưu và yêu cầu tải lại hồ sơ từ bước 1. Trưởng phòng đối chiếu thông tin mới nhất trước khi gửi lại.

**A8 – Dữ liệu thay đổi trong lúc lưu.** Nếu mã mới vừa được ghi nhận cho khách hàng khác, xử lý theo A7.2. Nếu mã số thuế của hồ sơ đang mở vừa thay đổi, xử lý theo A7.3.

## Dòng ngoại lệ

E2 **– Hết phiên khi mở biểu mẫu.** Hệ thống yêu cầu đăng nhập lại. Sau khi đăng nhập, Trưởng phòng mở lại hồ sơ theo SYS-CUS-02 và chọn lại Thay đổi mã số thuế.

E3 **– Lỗi tải thông tin định danh.** Hệ thống thông báo lỗi và cho thử lại từ bước 2.

E7.1 **– Hết phiên khi lưu.** Hệ thống dừng lần lưu và xử lý đăng nhập lại theo E2.

E7.2 **– Bỏ trống thông tin bắt buộc hoặc nhập mã sai định dạng.** Hệ thống chỉ rõ ô mã số thuế mới, lý do, căn cứ hoặc bên đứng tên còn thiếu, hoặc báo mã sai định dạng. Mã hợp lệ gồm 10 hoặc 13 chữ số. Mã 13 chữ số có thể nhập liền hoặc có một dấu gạch nối ngay sau 10 chữ số đầu. Hệ thống giữ dữ liệu trên biểu mẫu để Trưởng phòng sửa tại bước 5.

E8 **– Lỗi lưu mã số thuế hoặc lịch sử.** Hệ thống hoàn tác lần ghi, thông báo lỗi và giữ dữ liệu trên biểu mẫu. Trưởng phòng có thể thử lại từ bước 6.

E9 **– Mất kết nối trước khi nhận kết quả.** Khi kết nối được khôi phục, hệ thống tra kết quả của lần gửi trước. Nếu đã lưu, hệ thống hiển thị kết quả ở bước 9. Trưởng phòng chỉ gửi lại từ bước 6 khi hệ thống xác nhận lần trước chưa được ghi nhận.
