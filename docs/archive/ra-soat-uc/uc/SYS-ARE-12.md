@title SYS-ARE-12 – Tra cứu hợp đồng và khách hàng liên kết theo khu vực
@note US-ARE-15
@note Tra cứu hợp đồng và khách hàng liên kết theo khu vực
@row Tên Use Case (SYS-ARE-12)
12. Tra cứu hợp đồng và khách hàng liên kết theo khu vực
@row Tác nhân
Người được cấp quyền xem hợp đồng (Kinh doanh, Pháp chế, Ban Giám đốc và vai trò khác được cấp quyền). Nhân viên và Trưởng phòng Khai thác xem thông tin rút gọn.
@row Mục tiêu
Biết khu vực mặt bằng đang phục vụ hợp đồng và khách hàng nào, để nắm cam kết khai thác và phối hợp gia hạn hoặc giải phóng mặt bằng khi hợp đồng sắp hết hạn. (US-ARE-15 – Tra cứu hợp đồng và khách hàng liên kết theo khu vực)
@row Kích hoạt
Người dùng mở tab "Hợp đồng" trên trang chi tiết khu vực, hoặc chọn thẻ tóm tắt hợp đồng tại tab Tổng quan.
@row Tiền điều kiện
Người dùng đã đăng nhập và được xem khu vực.
@row Hậu điều kiện
Hệ thống chỉ trả về hợp đồng và thông tin khách hàng thuộc phạm vi và mức thông tin được phép xem. Không làm thay đổi khu vực, hợp đồng, phụ lục hoặc khách hàng.
@row Dòng cơ bản
Người dùng mở trang chi tiết khu vực và chọn tab "Hợp đồng".
Hệ thống kiểm tra quyền và xác định phạm vi, mức thông tin.
Hệ thống hiển thị các thẻ: Hợp đồng đang khai thác, Sắp hết hạn (trong 30 ngày), Cần phối hợp (sắp hết hạn, chưa có phụ lục gia hạn) và, nếu có, số hợp đồng ngoài phạm vi.
Hệ thống hiển thị danh sách 10 hợp đồng mỗi trang: số hợp đồng, khách hàng, loại hợp đồng, dịch vụ tại khu vực, ngày bắt đầu, ngày kết thúc, trạng thái (kèm nhãn "Hết hạn sau N ngày"/"Hết hạn hôm nay", "Cần phối hợp"), tình trạng gia hạn, người phụ trách.
Hệ thống xếp hợp đồng sắp hết hạn lên đầu, rồi hợp đồng đang hiệu lực theo ngày kết thúc, sau đó các hợp đồng khác theo ngày bắt đầu mới nhất.
Người dùng chọn số hợp đồng hoặc khách hàng để mở hồ sơ khi được phép.
@row Dòng thay thế
**A1 (Tìm và lọc):** Người dùng tìm theo khách hàng, số hợp đồng (mức đầy đủ tìm được cả mã số thuế); lọc trạng thái, loại hợp đồng, tình trạng gia hạn, "Chỉ sắp hết hạn", "Bao gồm khu vực con"; "Xóa bộ lọc" để bỏ.
**A2 (Chọn thẻ tóm tắt):** Hệ thống áp dụng bộ lọc tương ứng.
**A3 (Phòng Khai thác):** Chỉ thấy hợp đồng đang hiệu lực, không có loại hợp đồng, mã số thuế và liên kết hồ sơ; không lọc theo trạng thái, loại.
**A4 (Không có dữ liệu):** Hệ thống báo không có hợp đồng gắn với khu vực trong phạm vi được xem, hoặc không có hợp đồng đáp ứng bộ lọc.
@row Dòng ngoại lệ
**Không có quyền xem hợp đồng:** Tab không hiển thị; hệ thống không trả dữ liệu.
**Khu vực không tồn tại hoặc ngoài phạm vi:** Hệ thống báo không tìm thấy.
**Lỗi tải:** Hệ thống báo "Không tải được dữ liệu hợp đồng", giữ điều kiện lọc và cho thử lại.
