# SYS-CTR-26 – Phân công người xử lý hồ sơ hủy ngang/chấm dứt

## Tác nhân

Trưởng phòng Pháp chế, Trưởng phòng Khai thác, Trưởng phòng Kế toán.

## Mục tiêu

Giao phần việc của bộ phận trong hồ sơ hủy ngang/chấm dứt cho một người xử lý.

## Kích hoạt

Trưởng bộ phận nhận thông báo hoặc mở hồ sơ có việc chưa phân công.

## Tiền điều kiện

- Người dùng là trưởng bộ phận của phần việc; việc đang chưa phân công.

## Hậu điều kiện

Việc có người xử lý, chuyển sang đang xử lý; người được giao nhận thông báo.

## Dòng cơ bản

1. Trưởng bộ phận mở hồ sơ.

2. Hệ thống hiển thị phần việc của bộ phận và danh sách người có thể giao: nhân viên của bộ phận đang hoạt động, đã đổi mật khẩu lần đầu, và chính Trưởng bộ phận (đánh dấu "(tôi)").

3. Trưởng bộ phận chọn "Người xử lý" và chọn "Phân công".

4. Hệ thống kiểm tra quyền, trạng thái việc và người được chọn.

5. Hệ thống lưu, ghi nhật ký và thông báo người được giao.

## Dòng thay thế

A1 – Không phân công: Việc giữ nguyên.

A2 – Chưa có người nhận được việc: Hệ thống khóa nút "Phân công" và nhắc nhân viên cần đăng nhập, đổi mật khẩu lần đầu.

A3 – Trưởng bộ phận tự nhận việc: Chọn chính mình, sau đó xử lý theo SYS-CTR-19, 20 hoặc 21 tương ứng.

## Dòng ngoại lệ

E1 – Không phải trưởng bộ phận của phần việc: Hệ thống từ chối.

E2 – Việc đã được phân công hoặc người được chọn không hợp lệ: Hệ thống báo lỗi.

E3 – Hồ sơ đã đổi phiên bản hoặc đang trình duyệt: Yêu cầu tải lại.
