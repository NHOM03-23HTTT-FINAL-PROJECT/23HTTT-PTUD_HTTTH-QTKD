@title SYS-CTR-15 – Rút hợp đồng đã trình nhưng chưa được rà soát
@note 1 Rút hồ sơ đã trình nhưng chưa được rà soát
@note (tương ứng US-CTR-17) (ngó cái vụ rút này bên sprint 1 của hợp đồng nha, xem coi cần ko hoặc tái sử dụng cái đã code r)
@row Tên Use Case (SYS-CTR-15)
15. Rút hợp đồng đã trình nhưng chưa được rà soát
@row Tác nhân
Nhân viên Kinh doanh phụ trách hồ sơ; Trưởng phòng Kinh doanh được giao bước rà soát của lượt.
@row Mục tiêu
Rút hợp đồng hoặc phụ lục đã trình nhưng chưa được tiếp nhận rà soát để chỉnh sửa và trình lại.
@row Kích hoạt
Nhân viên Kinh doanh chọn "Yêu cầu rút hồ sơ"; Trưởng phòng Kinh doanh mở hồ sơ có yêu cầu.
@row Tiền điều kiện
- Người gửi là người phụ trách hồ sơ.
- Hồ sơ Đã trình, bước Rà soát kinh doanh chưa được tiếp nhận.
- Không có yêu cầu rút hoặc đề nghị hủy đang chờ.
@row Hậu điều kiện
- Chấp thuận: hồ sơ về Nháp, lượt duyệt kết thúc do người trình rút.
- Không chấp thuận: hồ sơ giữ Đã trình và tiếp tục quy trình.
@row Dòng cơ bản
1. Người phụ trách mở hồ sơ và chọn "Yêu cầu rút hồ sơ", nhập lý do (không bắt buộc).
2. Hệ thống kiểm tra người phụ trách, phiên bản, trạng thái, bước chưa tiếp nhận và yêu cầu đang chờ.
3. Hệ thống lưu yêu cầu, thông báo Trưởng phòng Kinh doanh và ghi nhật ký.
4. Trưởng phòng mở hồ sơ và chọn "Ghi nhận rút và hoàn trả".
5. Hệ thống kiểm tra người được giao, phiên bản và lượt duyệt.
6. Hệ thống chuyển hồ sơ về Nháp, thông báo người gửi và ghi nhật ký.
7. Người phụ trách chỉnh sửa (SYS-CTR-03) và trình lại (SYS-CTR-04).
@row Dòng thay thế
A1 – Không chấp thuận: Trưởng phòng chọn "Không chấp thuận" và nhập lý do; hồ sơ giữ Đã trình.
A2 – Người phụ trách không gửi yêu cầu: Hồ sơ giữ nguyên.
@row Dòng ngoại lệ
E1 – Đã tiếp nhận rà soát hoặc không còn Đã trình: Hệ thống báo đã quá thời điểm rút.
E2 – Đang có yêu cầu rút hoặc đề nghị hủy: Không tạo thêm.
E3 – Không phải người phụ trách hoặc không phải người được giao: Hệ thống từ chối.
E4 – Hồ sơ hoặc yêu cầu đã thay đổi: Hệ thống yêu cầu tải lại.
