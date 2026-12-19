@title SYS-PRC-01 – Lập bảng giá dự thảo
@note nguồn từ SYS-PRC-01 - Lập bảng giá dự thảo
@row Tên UC (SYS-PRC-01)
1 Lập bảng giá dự thảo
@row Actor
Nhân viên Kinh doanh.
@row Mô tả
Cho phép Nhân viên Kinh doanh lập bảng giá dự thảo cho khách hàng và hợp đồng, xác định phạm vi áp dụng, các dòng giá và thời gian hiệu lực để gửi khách hàng xác nhận ở bước tiếp theo.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên Kinh doanh chọn chức năng lập bảng giá khi hợp đồng vừa được duyệt hoặc khi khách hàng cần sử dụng dịch vụ thuộc hợp đồng chưa có giá.
@row Tiền điều kiện
1. Nhân viên đã đăng nhập và có quyền lập bảng giá.
2. Khách hàng và hợp đồng liên quan đã tồn tại và hợp đồng ở trạng thái đã ký hoặc có hiệu lực
@row Hậu điều kiện
Thành công: Bảng giá được lưu ở trạng thái **Dự thảo (Draft)**; lưu người lập, thời điểm lập, phạm vi áp dụng, các dòng giá và thời gian hiệu lực hợp lệ.
Không thành công hoặc chuyển sang xử lý bảng giá có sẵn: Không tạo bảng giá mới.
@row Dòng cơ bản
Nhân viên chọn chức năng lập bảng giá và chọn khách hàng, hợp đồng liên quan.
Hệ thống kiểm tra khách hàng không bị tạm ngưng và hợp đồng ở trạng thái **Đã duyệt** hoặc **Có hiệu lực**.
Hệ thống hiển thị thông tin hợp đồng, thời hạn hợp đồng và các dịch vụ thuộc hợp đồng để nhân viên xác định phạm vi áp dụng.
Nhân viên xác định phạm vi áp dụng gồm khách hàng, hợp đồng và nhóm dịch vụ hoặc loại dịch vụ. Với dịch vụ gắn mặt bằng, nhân viên chọn khu vực thực hiện; danh sách chỉ hiển thị khu vực đang **Hoạt động**, thuộc khu vực thực hiện của hợp đồng.
Hệ thống hiển thị các bảng giá cùng đối tượng ở trạng thái **Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa, Bị từ chối, Đã duyệt** hoặc **Đang áp dụng** để nhân viên rà soát trước khi tạo mới.
Nhân viên nhập thời gian hiệu lực từ ngày đến ngày và các dòng giá. Mỗi dòng gồm: loại dịch vụ thuộc hợp đồng, khu vực thực hiện với dịch vụ gắn mặt bằng, đơn vị tính (container, tấn, chuyến, ngày lưu kho), đơn giá và thuế suất. Nhân viên yêu cầu lưu bảng giá dự thảo.
Hệ thống kiểm tra: phạm vi áp dụng rõ ràng; đủ thông tin dòng giá; dịch vụ thuộc hợp đồng; khu vực hợp lệ nếu có; mỗi loại dịch vụ chỉ có một đơn giá; ngày bắt đầu không sau ngày kết thúc; thời gian hiệu lực nằm trong thời hạn hợp đồng; không trùng thời gian với bảng giá **Đã duyệt/Đang áp dụng** cùng đối tượng; đồng thời kiểm tra lại điều kiện khách hàng, hợp đồng và các bảng giá cùng đối tượng để xử lý trường hợp không được tạo mới.
Hệ thống lưu bảng giá ở trạng thái **Dự thảo**, ghi nhận người lập và thời điểm lập.
Hệ thống thông báo lập bảng giá thành công và hiển thị chi tiết bảng giá dự thảo. Use case kết thúc.
@row Dòng thay thế
**A1 - Tiếp tục bảng giá chưa được duyệt** Tại bước 5 hoặc bước 8, nếu cùng đối tượng đã có bảng giá ở trạng thái **Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa** hoặc **Bị từ chối**, hệ thống không tạo bảng giá mới và hiển thị bảng giá đó để nhân viên tiếp tục xử lý theo trạng thái hiện tại. Use case kết thúc.
**A2 - Trùng thời gian với bảng giá đã duyệt hoặc đang áp dụng**
Tại bước 8 (thời gian hiệu lực đã được nhập ở bước 6), nếu cùng đối tượng đã có bảng giá **Đã duyệt** hoặc **Đang áp dụng** trùng thời gian:
(a) nếu cùng phạm vi áp dụng, đây là thay đổi giá; hệ thống không tạo bảng giá mới và hướng dẫn nhân viên thực hiện **SYS-PRC-05 - Tạo phiên bản mới bảng giá**. Use case kết thúc.
(b) Nếu khác phạm vi áp dụng, hệ thống không lưu và chỉ rõ dịch vụ, khoảng thời gian bị trùng; nhân viên điều chỉnh thời gian hiệu lực tại bước 6 hoặc bỏ dịch vụ trùng tại bước 4 rồi yêu cầu lưu lại.
Bảng giá được lập khi hợp đồng là Nháp, Yêu cầu chỉnh sửa, Đã duyệt, Đã ký hoặc Có hiệu lực. Cũng có thể lập bảng giá cho phụ lục Nháp hoặc Yêu cầu chỉnh sửa, lấy bảng giá đã duyệt mới nhất làm căn cứ.
@row Luồng ngoại lệ
**E1 - Khách hàng hoặc hợp đồng không đủ điều kiện**
Tại bước 2 hoặc bước 8, nếu khách hàng bị tạm ngưng hoặc hợp đồng không ở trạng thái **Đã duyệt/Có hiệu lực** (chưa duyệt, đã hủy hoặc đã hết hiệu lực), hệ thống thông báo lý do và không tạo bảng giá. Nhân viên chọn lại khách hàng, hợp đồng ở bước 1 hoặc kết thúc use case.
**E2 - Phạm vi áp dụng chưa rõ**
Tại bước 8, nếu chưa xác định đầy đủ phạm vi áp dụng, hệ thống không lưu và chỉ rõ thông tin cần bổ sung. Nhân viên làm rõ phạm vi với khách hàng, cập nhật tại bước 4 rồi yêu cầu lưu lại.
**E3 - Dòng giá không hợp lệ**
Tại bước 8, nếu thiếu thông tin dòng giá, dịch vụ không thuộc hợp đồng, khu vực không đáp ứng điều kiện lựa chọn hoặc một loại dịch vụ có nhiều đơn giá, hệ thống không lưu và chỉ rõ nội dung chưa hợp lệ. Nhân viên sửa tại bước 4 hoặc bước 6 rồi yêu cầu lưu lại.
**E4 - Thời gian hiệu lực không hợp lệ**
Tại bước 8, nếu ngày bắt đầu sau ngày kết thúc hoặc thời gian hiệu lực vượt ngoài thời hạn hợp đồng, hệ thống không lưu và thông báo điều kiện chưa đạt. Nhân viên điều chỉnh tại bước 6 rồi yêu cầu lưu lại.
