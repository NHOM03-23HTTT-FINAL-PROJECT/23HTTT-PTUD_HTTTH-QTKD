# SYS-PRC-01 – Lập bảng giá dự thảo

## Tác nhân

Nhân viên Kinh doanh.

## Mô tả

Cho phép Nhân viên Kinh doanh lập bảng giá dự thảo cho khách hàng và hợp đồng, xác định phạm vi áp dụng, các dòng giá và thời gian hiệu lực để gửi khách hàng xác nhận ở bước tiếp theo.

## Độ ưu tiên

Cao

## Kích hoạt

Nhân viên Kinh doanh chọn chức năng lập bảng giá khi hợp đồng vừa được duyệt hoặc khi khách hàng cần sử dụng dịch vụ thuộc hợp đồng chưa có giá.

## Tiền điều kiện

1. Nhân viên đã đăng nhập và có quyền lập bảng giá.

2. Khách hàng và hợp đồng liên quan đã tồn tại, khách hàng không bị tạm ngưng và hợp đồng ở trạng thái Nháp, Yêu cầu chỉnh sửa, Đã duyệt, Đã ký hoặc Có hiệu lực.

## Hậu điều kiện

Thành công: Bảng giá được lưu ở trạng thái **Dự thảo (Draft)**; lưu người lập, thời điểm lập, phạm vi áp dụng, các dòng giá và thời gian hiệu lực hợp lệ.

Không thành công hoặc chuyển sang xử lý bảng giá có sẵn: Không tạo bảng giá mới.

## Dòng cơ bản

1. Nhân viên chọn chức năng lập bảng giá và chọn khách hàng, hợp đồng liên quan.
2. Hệ thống kiểm tra khách hàng không bị tạm ngưng và hợp đồng ở trạng thái **Nháp, Yêu cầu chỉnh sửa, Đã duyệt, Đã ký** hoặc **Có hiệu lực**.
3. Hệ thống hiển thị thông tin hợp đồng, thời hạn hợp đồng và các dịch vụ thuộc hợp đồng để nhân viên xác định phạm vi áp dụng.
4. Nhân viên xác định phạm vi áp dụng gồm khách hàng, hợp đồng và các dịch vụ. Hệ thống tự lấy mỗi dịch vụ của hợp đồng thành một dòng giá, áp dụng tại mọi khu vực thực hiện; nhân viên không chọn khu vực và không thêm, bớt dòng trên biểu mẫu lập mới.
5. Hệ thống hiển thị các bảng giá cùng đối tượng ở trạng thái **Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa, Bị từ chối, Đã duyệt** hoặc **Đang áp dụng** để nhân viên rà soát trước khi tạo mới.
6. Nhân viên nhập thời gian hiệu lực từ ngày đến ngày và các dòng giá. Mỗi dòng gồm: loại dịch vụ thuộc hợp đồng, đơn vị tính (lấy theo danh mục dịch vụ), đơn giá và thuế suất (mặc định 8%). Nhân viên yêu cầu lưu bảng giá dự thảo.
7. Hệ thống kiểm tra: phạm vi áp dụng rõ ràng; đủ thông tin dòng giá; dịch vụ thuộc hợp đồng; mỗi loại dịch vụ chỉ có một đơn giá; ngày bắt đầu không sau ngày kết thúc; thời gian hiệu lực nằm trong thời hạn hợp đồng; không trùng thời gian với bảng giá **Đã duyệt/Đang áp dụng** cùng đối tượng; đồng thời kiểm tra lại điều kiện khách hàng, hợp đồng và các bảng giá cùng đối tượng để xử lý trường hợp không được tạo mới.
8. Hệ thống lưu bảng giá ở trạng thái **Dự thảo**, ghi nhận người lập và thời điểm lập.
9. Hệ thống thông báo lập bảng giá thành công và hiển thị chi tiết bảng giá dự thảo. Use case kết thúc.

## Dòng thay thế

**A1 - Tiếp tục bảng giá chưa được duyệt** Tại bước 5 hoặc bước 8, nếu cùng đối tượng đã có bảng giá ở trạng thái **Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa** hoặc **Bị từ chối**, hệ thống không tạo bảng giá mới và hiển thị bảng giá đó để nhân viên tiếp tục xử lý theo trạng thái hiện tại. Use case kết thúc.

**A2 - Trùng thời gian với bảng giá đã duyệt hoặc đang áp dụng**

Tại bước 8 (thời gian hiệu lực đã được nhập ở bước 6), nếu cùng đối tượng đã có bảng giá **Đã duyệt** hoặc **Đang áp dụng** trùng thời gian:

(a) nếu cùng phạm vi áp dụng, đây là thay đổi giá; hệ thống không tạo bảng giá mới và hướng dẫn nhân viên thực hiện **SYS-PRC-05 - Tạo phiên bản mới bảng giá**. Use case kết thúc.

(b) Nếu khác phạm vi áp dụng, hệ thống không lưu và chỉ rõ dịch vụ, khoảng thời gian bị trùng; nhân viên điều chỉnh thời gian hiệu lực tại bước 6 rồi yêu cầu lưu lại.

**A3 - Lập bảng giá cho phụ lục** Với phụ lục Nháp hoặc Yêu cầu chỉnh sửa, người phụ trách phụ lục lập phiên bản kế tiếp từ bảng giá Đã duyệt hoặc Đang áp dụng mới nhất: giữ các dòng giá hiện có (trừ dịch vụ bị gỡ), thêm dòng cho dịch vụ phụ lục bổ sung; thời gian hiệu lực nằm trong thời gian áp dụng của phụ lục.

## Dòng ngoại lệ

**E1 - Khách hàng hoặc hợp đồng không đủ điều kiện**

Tại bước 2 hoặc bước 8, nếu khách hàng bị tạm ngưng hoặc hợp đồng không ở trạng thái được lập bảng giá (đang chờ duyệt, đang ký, đã hủy, đã chấm dứt hoặc đã hết hiệu lực), hệ thống thông báo lý do và không tạo bảng giá. Nhân viên chọn lại khách hàng, hợp đồng ở bước 1 hoặc kết thúc use case.

**E2 - Phạm vi áp dụng chưa rõ**

Tại bước 8, nếu chưa xác định đầy đủ phạm vi áp dụng, hệ thống không lưu và chỉ rõ thông tin cần bổ sung. Nhân viên làm rõ phạm vi với khách hàng, cập nhật tại bước 4 rồi yêu cầu lưu lại.

**E3 - Dòng giá không hợp lệ**

Tại bước 8, nếu thiếu thông tin dòng giá, dịch vụ không thuộc hợp đồng hoặc một loại dịch vụ có nhiều đơn giá, hệ thống không lưu và chỉ rõ nội dung chưa hợp lệ. Nhân viên sửa tại bước 4 hoặc bước 6 rồi yêu cầu lưu lại.

**E4 - Thời gian hiệu lực không hợp lệ**

Tại bước 8, nếu ngày bắt đầu sau ngày kết thúc hoặc thời gian hiệu lực vượt ngoài thời hạn hợp đồng, hệ thống không lưu và thông báo điều kiện chưa đạt. Nhân viên điều chỉnh tại bước 6 rồi yêu cầu lưu lại.
