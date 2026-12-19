@title SYS-CTR-16 – Đề nghị hủy hợp đồng chưa ký
@note 2 Đề nghị hủy hồ sơ chưa ký (tương ứng US-CTR-19)
@row Tên Use Case (SYS-CTR-16)
16. Đề nghị hủy hợp đồng chưa ký
@row Tác nhân
Nhân viên Kinh doanh phụ trách lập đề nghị; Trưởng phòng Kinh doanh xem xét; thành viên Ban Giám đốc quyết định cuối nếu hồ sơ Đã duyệt.
@row Mục tiêu
Hủy hợp đồng hoặc phụ lục chưa ký sau khi đã trình duyệt, theo đề nghị của công ty hoặc khách hàng.
@row Kích hoạt
Người phụ trách chọn "Đề nghị hủy" tại chi tiết hồ sơ; người được giao mở hồ sơ để quyết định.
@row Tiền điều kiện
- Người gửi là người phụ trách hồ sơ.
- Hồ sơ Đã trình, Đang rà soát, Yêu cầu chỉnh sửa hoặc Đã duyệt, chưa ký.
- Không có đề nghị hủy khác đang chờ; phòng có Trưởng phòng Kinh doanh (và Ban Giám đốc nếu Đã duyệt) khác người gửi.
@row Hậu điều kiện
- Chấp thuận cuối: hồ sơ Đã hủy, phiên ký đang chạy bị hủy, lượt duyệt dừng; người phụ trách được thông báo và khách hàng được gửi email kết quả.
- Không chấp thuận: hồ sơ giữ nguyên trạng thái.
@row Dòng cơ bản
1. Người phụ trách mở hồ sơ, chọn "Bên đề nghị" (công ty hoặc khách hàng), nhập lý do và gửi "Đề nghị hủy".
2. Hệ thống kiểm tra người phụ trách, phiên bản, trạng thái, chữ ký và đề nghị đang chờ.
3. Hệ thống lưu đề nghị, thông báo Trưởng phòng Kinh doanh; trong thời gian chờ, người phụ trách không sửa hoặc trình hồ sơ.
4. Trưởng phòng Kinh doanh xem và quyết định chấp thuận.
5. Nếu hồ sơ Đã duyệt khi đề nghị, hệ thống chuyển tiếp Ban Giám đốc quyết định.
6. Khi chấp thuận cuối, hệ thống hủy phiên ký đang chạy, chuyển hồ sơ sang Đã hủy, dừng lượt duyệt, ghi nhật ký và thông báo.
@row Dòng thay thế
A1 – Không chấp thuận (bước 4 hoặc 5): Người quyết định bắt buộc nhập lý do; hồ sơ giữ nguyên, người phụ trách và khách hàng được thông báo.
A2 – Hồ sơ Nháp: Hủy trực tiếp theo SYS-CTR-05.
@row Dòng ngoại lệ
E1 – Hồ sơ đã có chữ ký hoặc trạng thái không cho phép: Không tạo hoặc không hoàn tất đề nghị.
E2 – Không phải người phụ trách hoặc người được giao: Hệ thống từ chối.
E3 – Đã có đề nghị đang chờ: Không tạo thêm.
E4 – Trạng thái hoặc phiên bản hồ sơ khác lúc gửi đề nghị: Hệ thống báo xung đột, không hủy.
E5 – Không có người duyệt phù hợp: Hệ thống báo lỗi.
