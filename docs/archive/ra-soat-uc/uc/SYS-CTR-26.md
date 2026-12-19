@title SYS-CTR-26 – Phân công người xử lý hồ sơ hủy ngang/chấm dứt
@row Tên Use Case (SYS-CTR-26)
26. Phân công người xử lý hồ sơ hủy ngang/chấm dứt
@row Tác nhân
Trưởng phòng Pháp chế, Trưởng phòng Khai thác, Trưởng phòng Kế toán.
@row Mục tiêu
Giao phần việc của bộ phận trong hồ sơ hủy ngang/chấm dứt cho một người xử lý.
@row Kích hoạt
Trưởng bộ phận nhận thông báo hoặc mở hồ sơ có việc chưa phân công.
@row Tiền điều kiện
- Người dùng là trưởng bộ phận của phần việc; việc đang chưa phân công.
@row Hậu điều kiện
Việc có người xử lý, chuyển sang đang xử lý; người được giao nhận thông báo.
@row Dòng cơ bản
1. Trưởng bộ phận mở hồ sơ.
2. Hệ thống hiển thị phần việc của bộ phận và danh sách người có thể giao.
3. Trưởng bộ phận chọn "Người xử lý" và chọn "Phân công".
4. Hệ thống kiểm tra quyền, trạng thái việc và người được chọn.
5. Hệ thống lưu, ghi nhật ký và thông báo người được giao.
@row Dòng thay thế
A1 – Không phân công: Việc giữ nguyên.
@row Dòng ngoại lệ
E1 – Không phải trưởng bộ phận của phần việc: Hệ thống từ chối.
E2 – Việc đã được phân công hoặc người được chọn không hợp lệ: Hệ thống báo lỗi.
E3 – Hồ sơ đã đổi phiên bản hoặc đang trình duyệt: Yêu cầu tải lại.
