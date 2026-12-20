# SYS-CUS-01 – Tạo hồ sơ khách hàng

## Tác nhân

Nhân viên Kinh doanh được giao quyền tạo khách hàng trong phạm vi công việc.

## Mục tiêu

Tạo một hồ sơ khách hàng đầy đủ, không trùng mã số thuế và có mã định danh duy nhất để sử dụng trong các nghiệp vụ liên quan.

## Kích hoạt

Nhân viên chọn “Tạo khách hàng” từ danh mục Quản lý khách hàng.

## Tiền điều kiện

Nhân viên đã đăng nhập và có quyền tạo khách hàng.

## Hậu điều kiện

**Thành công:** Một hồ sơ khách hàng mới được lưu với mã định danh duy nhất do hệ thống cấp, mã số thuế không trùng trên toàn bộ danh mục và trạng thái Hoạt động. Lịch sử tạo gồm người thực hiện và thời điểm được ghi nhận cùng hồ sơ. Khách hàng sẵn sàng được sử dụng trong các nghiệp vụ liên quan.

**Thất bại:** Không có hồ sơ khách hàng hoặc lịch sử tạo nào được ghi nhận. Danh mục khách hàng giữ nguyên; dữ liệu đã nhập được giữ trên biểu mẫu để xử lý lại, trừ khi nhân viên hủy thao tác.

## Dòng cơ bản

Nhân viên mở danh mục Quản lý khách hàng và chọn “Tạo khách hàng”. Hệ thống kiểm tra quyền và hiển thị biểu mẫu tạo hồ sơ, gồm các nhóm thông tin: **Thông tin doanh nghiệp:** Tên khách hàng, mã số thuế, địa chỉ, người đại diện. **Thông tin liên hệ:** Người liên hệ chính, chức vụ, điện thoại và email. **Thông tin hợp tác:** Nhóm khách hàng và nhóm dịch vụ quan tâm. **Thông tin quản lý:** Mã khách hàng, trạng thái và nhân viên phụ trách. Mã khách hàng do hệ thống cấp khi lưu; trạng thái mặc định là Hoạt động và nhân viên phụ trách ban đầu là người tạo hồ sơ. Các trường này không cho phép nhập hoặc thay đổi trực tiếp tại biểu mẫu. Nhân viên nhập tên khách hàng, mã số thuế, địa chỉ và người đại diện là các thông tin bắt buộc. Khi rời ô mã số thuế, hệ thống kiểm tra sớm và báo ngay nếu mã đã có trong danh mục. Nhân viên cung cấp ít nhất một phương thức liên hệ là số điện thoại hoặc email; có thể bổ sung người liên hệ chính, chức vụ, nhóm khách hàng và nhóm dịch vụ quan tâm nếu có thông tin. Nhân viên kiểm tra các thông tin đã nhập và chọn “Lưu”. Hệ thống kiểm tra lại quyền tạo khách hàng, các trường bắt buộc, định dạng mã số thuế, định dạng thông tin liên hệ và điều kiện có ít nhất một phương thức liên hệ. Đồng thời, hệ thống kiểm tra mã số thuế có bị trùng trong toàn bộ danh mục khách hàng, bao gồm cả khách hàng đang Tạm ngưng. Khi dữ liệu hợp lệ, hệ thống sinh mã khách hàng duy nhất, gán nhân viên phụ trách ban đầu là người tạo, đặt trạng thái Hoạt động và lưu hồ sơ cùng lịch sử tạo trong một giao dịch dữ liệu. Hệ thống thông báo tạo thành công, hiển thị mã khách hàng được cấp và chuyển đến trang chi tiết khách hàng vừa tạo theo quyền truy cập.

## Dòng thay thế

**A4 - Nhân viên hủy trước khi lưu** Nhân viên chọn “Hủy”. Nếu biểu mẫu đã có thay đổi, hệ thống yêu cầu xác nhận việc rời biểu mẫu. Hệ thống đóng biểu mẫu, không tạo hồ sơ khách hàng và không ghi lịch sử tạo thành công.

**A5.1 - Thiếu thông tin bắt buộc** Tên khách hàng, mã số thuế, địa chỉ hoặc người đại diện bị bỏ trống hoặc chỉ chứa khoảng trắng. Hệ thống hiển thị lỗi tại các trường tương ứng, giữ dữ liệu đã nhập và yêu cầu bổ sung trước khi lưu.

**A5.2 - Mã số thuế không hợp lệ** Mã số thuế không gồm 10 hoặc 13 chữ số theo phạm vi dữ liệu đã xác định (mã 13 chữ số được nhập liền hoặc có một dấu gạch nối sau 10 chữ số đầu). Hệ thống thông báo định dạng không hợp lệ, không lưu hồ sơ và yêu cầu chỉnh sửa. Mã số thuế được xử lý dưới dạng văn bản để giữ nguyên số 0 ở đầu.

**A5.3 - Mã số thuế đã tồn tại** Hệ thống phát hiện mã số thuế trùng với khách hàng đã có, kể cả khách hàng Tạm ngưng. Hệ thống không tạo hồ sơ mới và thông báo khách hàng đã tồn tại. Nếu nhân viên có quyền truy cập, hệ thống cung cấp liên kết mở hồ sơ hiện có.

**A5.4 - Thông tin liên hệ không hợp lệ** Số điện thoại chứa ký tự không hợp lệ, dấu + sai vị trí hoặc email không đúng cú pháp. Hệ thống thông báo lỗi tại trường tương ứng và giữ các dữ liệu hợp lệ khác để nhân viên chỉnh sửa.

**A5.5 - Không có phương thức liên hệ** Cả số điện thoại và email đều bỏ trống. Hệ thống yêu cầu cung cấp ít nhất một trong hai phương thức trước khi cho phép lưu.

**A5.6 - Khách hàng trùng đang Tạm ngưng** Khách hàng đã tồn tại và đang ở trạng thái Tạm ngưng. Hệ thống không cho phép tạo hồ sơ trùng hoặc tự kích hoạt khách hàng. Nhân viên sử dụng hồ sơ hiện có và chuyển người có thẩm quyền xử lý theo SYS-CUS-04 nếu cần tiếp tục giao dịch.

**A6.1 - Hai nhân viên cùng tạo khách hàng có cùng mã số thuế** Hai yêu cầu tạo khách hàng được gửi gần như đồng thời. Hệ thống chỉ cho phép một hồ sơ với mã số thuế đó được lưu thành công. Yêu cầu còn lại nhận thông báo trùng và xử lý theo A5.3.

**A6.2 - Nhân viên bấm Lưu nhiều lần** Hệ thống nhận nhiều yêu cầu thuộc cùng một thao tác tạo hồ sơ. Hệ thống chỉ xử lý một lần và trả lại kết quả đã ghi nhận, không tạo thêm hồ sơ hoặc lịch sử tạo trùng. **A2/A5 - Phiên đăng nhập hết hạn hoặc quyền tạo bị thu hồi** Hệ thống không cho phép lưu nếu phiên đăng nhập hoặc quyền thực hiện không còn hợp lệ. Hệ thống thông báo yêu cầu xác thực lại hoặc liên hệ người có thẩm quyền.

**A6.3 - Lỗi lưu hồ sơ hoặc lịch sử** Không thể lưu hồ sơ hoặc lịch sử tạo bắt buộc. Hệ thống hoàn tác giao dịch dữ liệu, không ghi nhận hồ sơ mới và thông báo tạo không thành công. Dữ liệu trên biểu mẫu được giữ lại để nhân viên xử lý.

**A6.4 - Mất kết nối sau khi gửi yêu cầu Lưu** Hệ thống chưa trả được kết quả cho nhân viên. Khi kết nối được khôi phục, hệ thống kiểm tra kết quả của thao tác đã gửi trước khi cho phép thử lại. Không mặc định thao tác thất bại và không tạo hồ sơ trùng.
