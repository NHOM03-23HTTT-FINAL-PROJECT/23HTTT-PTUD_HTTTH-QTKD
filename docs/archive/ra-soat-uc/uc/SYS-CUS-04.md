@title SYS-CUS-04 – Kích hoạt lại khách hàng để tiếp tục giao dịch
@row Tên Use Case (SYS-CUS-04)
4. Kích hoạt lại khách hàng để tiếp tục giao dịch
@row Tác nhân
Trưởng phòng Kinh doanh
@row Mục tiêu
Chuyển khách hàng từ Tạm ngưng sang Hoạt động khi nguyên nhân tạm ngưng đã được xử lý hoặc có quyết định cho phép tiếp tục hợp tác. Việc kích hoạt lại không tự động khôi phục hợp đồng đã hủy, gia hạn hợp đồng hết hiệu lực hoặc thay đổi trạng thái hồ sơ liên quan.
@row Kích hoạt
Trưởng phòng Kinh doanh mở hồ sơ khách hàng đang tạm ngưng và chọn “Kích hoạt lại” sau khi có căn cứ cho phép hợp tác trở lại.
@row Tiền điều kiện
Trưởng phòng Kinh doanh đã đăng nhập và có quyền kích hoạt lại. Hồ sơ khách hàng tồn tại và đang Tạm ngưng.
@row Hậu điều kiện
**Thành công**: Khách hàng ở trạng thái Hoạt động, hạn chế phát sinh giao dịch mới do Tạm ngưng được gỡ bỏ. Lý do, căn cứ, người xác nhận, thời điểm và lịch sử chuyển trạng thái được lưu. Yêu cầu thông báo các bộ phận liên quan được ghi nhận. Hợp đồng, bảng giá và hồ sơ đã phát sinh giữ nguyên trạng thái, không tự động khôi phục hoặc gia hạn.
**Thất bại:** Khách hàng vẫn ở trạng thái Tạm ngưng, không phát sinh quyết định kích hoạt lại có hiệu lực và không ghi lịch sử chuyển trạng thái.
@row Dòng cơ bản
1. Trưởng phòng Kinh doanh mở hồ sơ khách hàng đang Tạm ngưng và chọn "Kích hoạt lại".
2. Hệ thống hiển thị lý do và phương án lúc tạm ngưng cùng kết quả kiểm tra điều kiện theo nguyên nhân.
3. Trưởng phòng nhập lý do kích hoạt lại và căn cứ xác nhận đủ điều kiện (có thể dùng căn cứ đã được xác minh sẵn).
4. Trưởng phòng xác nhận.
5. Hệ thống kiểm tra quyền, trạng thái, phiên bản hồ sơ và các điều kiện.
6. Hệ thống chuyển khách hàng sang Hoạt động, lưu quyết định, căn cứ và lịch sử.
7. Hệ thống thông báo các bộ phận liên quan và hiển thị kết quả.
@row Dòng thay thế
A1 – Kích hoạt theo quyết định ngoại lệ: Trưởng phòng ghi nhận căn cứ ngoại lệ khi điều kiện chưa đáp ứng đầy đủ nhưng được phép.
A2 – Hủy thao tác: Khách hàng giữ Tạm ngưng.
@row Dòng ngoại lệ
E1 – Không có quyền: Hệ thống từ chối.
E2 – Khách hàng đã Hoạt động: Không thực hiện lại.
E3 – Không tải đủ thông tin kiểm tra: Không cho xác nhận.
E4 – Điều kiện chưa đáp ứng: Giữ Tạm ngưng.
E5 – Thiếu lý do hoặc căn cứ: Yêu cầu bổ sung.
E6 – Hồ sơ đã thay đổi: Yêu cầu tải lại.
E7 – Lưu không thành công hoặc mất kết nối: Hoàn tác; gửi lại cùng yêu cầu không ghi trùng.
