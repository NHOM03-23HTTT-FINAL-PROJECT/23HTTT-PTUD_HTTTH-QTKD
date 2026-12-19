@title SYS-ADM-04 – Dashboard theo dõi hoạt động tài khoản phòng ban
@row Tên Use Case (SYS-ADM-04)
Dashboard theo dõi hoạt động tài khoản phòng ban
@row Tác nhân
Quản trị hệ thống
@row Mục tiêu
Xem tổng hợp hoạt động của các tài khoản theo từng phòng ban để nắm tình hình sử dụng hệ thống và phát hiện tài khoản hoạt động bất thường.
@row Kích hoạt
Quản trị hệ thống mở Bảng điều khiển (trang làm việc sau khi đăng nhập).
@row Tiền điều kiện
Người dùng đã đăng nhập (UC-CHUNG-01). Người dùng có quyền xem nhật ký truy vết (audit.view).
@row Hậu điều kiện
Hệ thống hiển thị số liệu tổng hợp theo điều kiện lọc đã chọn. Không làm thay đổi nhật ký, tài khoản hoặc dữ liệu nghiệp vụ. Việc xem dashboard được ghi nhận vào nhật ký (người xem, thời điểm, điều kiện lọc).
@row Dòng cơ bản
Quản trị hệ thống mở Bảng điều khiển.
Hệ thống kiểm tra quyền xem nhật ký truy vết.
Hệ thống hiển thị bộ lọc khoảng thời gian (Hôm nay, 7 ngày, 30 ngày, Tùy chọn; mặc định 7 ngày) và Phòng ban (mặc định tất cả).
Hệ thống tổng hợp nhật ký theo điều kiện lọc, theo phòng ban hiện tại của mỗi tài khoản, và ghi nhận việc xem vào nhật ký.
Hệ thống hiển thị: 4 chỉ số (tài khoản có hoạt động trên tổng số, lượt đăng nhập kèm so sánh với kỳ trước, đăng nhập thất bại kèm số tài khoản bị tạm khóa, thao tác ghi dữ liệu); bảng Hoạt động theo phòng ban; khối Cảnh báo bất thường; bảng 5 tài khoản hoạt động nhiều nhất.
Cảnh báo gồm: từ 5 lần đăng nhập thất bại; có thao tác ngoài 06:00–22:00; số thao tác gấp từ 3 lần trung bình toàn công ty; tài khoản đang hoạt động nhưng không đăng nhập quá 30 ngày.
Quản trị hệ thống chọn một chỉ số, dòng phòng ban, tài khoản, cảnh báo hoặc Mở nhật ký hệ thống.
Hệ thống mở Nhật ký hệ thống (SYS-ADM-05) với điều kiện lọc tương ứng. Use case kết thúc.
@row Dòng thay thế
**A1 – Đổi điều kiện lọc (bước 3).** Chọn khoảng có sẵn thì hệ thống tổng hợp lại ngay; chọn ngày tùy chọn hoặc phòng ban rồi chọn Áp dụng thì hệ thống tổng hợp lại. Quay lại bước 4.
**A2 – Đặt lại (bước 3).** Hệ thống đưa bộ lọc về 7 ngày, tất cả phòng ban. Quay lại bước 4.
**A3 – Không có hoạt động trong kỳ (bước 4).** Hệ thống hiển thị “Không có hoạt động nào trong khoảng thời gian đã chọn” thay cho các khối số liệu.
**A4 – Không có cảnh báo (bước 5).** Khối cảnh báo ghi “Không phát hiện tài khoản bất thường trong kỳ”; các khối khác hiển thị bình thường.
@row Dòng ngoại lệ
**E1 – Không có quyền (bước 2).** Hệ thống hiển thị “Bạn không có quyền xem bảng điều khiển” và không trả số liệu.
**E2 – Điều kiện lọc không hợp lệ (bước 3).** Thiếu ngày, ngày kết thúc trước ngày bắt đầu hoặc khoảng vượt 366 ngày: hệ thống báo lỗi tại ô ngày và không tổng hợp.
**E3 – Không thể tải số liệu (bước 4).** Hệ thống báo “Không tải được bảng điều khiển” kèm liên kết Tải lại.
