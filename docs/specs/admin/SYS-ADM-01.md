# SYS-ADM-01 — Dashboard theo dõi hoạt động tài khoản phòng ban

| Mục | Nội dung |
|---|---|
| Tác nhân | Quản trị hệ thống. |
| Mục tiêu | Xem tổng hợp hoạt động của các tài khoản theo từng phòng ban để nắm tình hình sử dụng hệ thống và phát hiện tài khoản hoạt động bất thường. (US-ADM-01 – Dashboard theo dõi hoạt động của các tài khoản phòng ban) |
| Kích hoạt | Người dùng chọn "Dashboard hoạt động" trong menu quản trị. |

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01).
- Người dùng có quyền xem nhật ký truy vết (`audit.view`).

## Hậu điều kiện

- Hệ thống hiển thị số liệu tổng hợp theo điều kiện lọc đã chọn.
- Không làm thay đổi nhật ký, tài khoản hoặc dữ liệu nghiệp vụ.
- Việc xem dashboard được ghi nhận vào nhật ký (người xem, thời điểm, điều kiện lọc).

## Phạm vi dữ liệu

- Nguồn số liệu là nhật ký truy vết (UC-CHUNG-06). Dashboard chỉ tổng hợp từ nhật ký, không đọc bảng nghiệp vụ.
- Chỉ hiển thị số liệu hoạt động và định danh tài khoản (họ tên, tài khoản, phòng ban). Không hiển thị nội dung hợp đồng, khách hàng, bảng giá, bảng thanh toán.
- Khoảng thời gian mặc định là 7 ngày gần nhất, tối đa 366 ngày. Không ghi múi giờ thì hiểu là UTC.
- Tài khoản được tính theo phòng ban hiện tại của tài khoản.

## Khối hiển thị

| Khối | Nội dung |
|---|---|
| Tổng quan | Tổng số hoạt động; số tài khoản có hoạt động; số tài khoản không phát sinh hoạt động trong kỳ; số lần đăng nhập thất bại; số thao tác bị từ chối. |
| Theo phòng ban | Mỗi phòng ban một dòng: số hoạt động, số tài khoản hoạt động, tỷ trọng. Có biểu đồ xu hướng số hoạt động theo ngày. |
| Tài khoản hoạt động nhiều nhất | Xếp theo số hoạt động giảm dần, tối đa 10 tài khoản: họ tên, tài khoản, phòng ban, số hoạt động, thời điểm hoạt động gần nhất. |
| Cơ cấu hoạt động | Số hoạt động theo loại hành động và theo loại đối tượng. |
| Cảnh báo bất thường | Danh sách tài khoản có dấu hiệu bất thường theo bảng bên dưới. |

### Dấu hiệu bất thường

| Dấu hiệu | Điều kiện (mặc định) |
|---|---|
| Đăng nhập thất bại nhiều lần | Từ 5 lần thất bại trở lên trong kỳ. |
| Hoạt động ngoài giờ | Có hoạt động ngoài 06:00–22:00 (giờ Việt Nam). |
| Tăng đột biến | Số hoạt động trong kỳ gấp từ 3 lần kỳ liền trước có cùng độ dài. |

Các ngưỡng trên là giá trị tạm, cần xác nhận (xem "Điểm cần xác nhận").

## Dòng cơ bản

1. Người dùng chọn "Dashboard hoạt động".
2. Hệ thống kiểm tra quyền xem nhật ký truy vết.
3. Hệ thống hiển thị bộ lọc: khoảng thời gian (mặc định 7 ngày gần nhất) và phòng ban (mặc định tất cả).
4. Hệ thống tổng hợp nhật ký theo điều kiện lọc.
5. Hệ thống hiển thị các khối ở bảng "Khối hiển thị".
6. Hệ thống ghi nhận việc xem dashboard vào nhật ký.
7. Người dùng chọn một số liệu, một dòng phòng ban, một tài khoản hoặc một cảnh báo.
8. Hệ thống mở danh sách nhật ký (SYS-ADM-02) với điều kiện lọc tương ứng (phòng ban, tài khoản, hành động, khoảng thời gian). Use Case kết thúc.

## Dòng thay thế

### A1 — Đổi điều kiện lọc (bước 3)

- Người dùng đổi khoảng thời gian (hôm nay, 7 ngày, 30 ngày, tùy chọn) hoặc phòng ban → hệ thống kiểm tra hợp lệ và tổng hợp lại. Quay lại bước 4.

### A2 — Đặt lại bộ lọc (bước 3)

- Người dùng chọn "Đặt lại" → hệ thống trả bộ lọc về mặc định. Quay lại bước 4.

### A3 — Không có hoạt động trong kỳ (bước 4)

- Hệ thống hiển thị "Không có hoạt động nào trong khoảng thời gian đã chọn", giữ nguyên bộ lọc. Các số liệu không hiển thị bằng 0 giả.

### A4 — Không có cảnh báo (bước 5)

- Khối cảnh báo ghi "Không phát hiện tài khoản bất thường trong kỳ"; các khối khác hiển thị bình thường.

## Dòng ngoại lệ

### E1 — Không có quyền (bước 2)

- Hệ thống từ chối truy cập, hiển thị "Bạn không có quyền xem dashboard hoạt động". Menu không hiển thị chức năng này với người không có quyền.

### E2 — Điều kiện lọc không hợp lệ (bước 3)

- Thời điểm kết thúc trước thời điểm bắt đầu hoặc khoảng vượt 366 ngày → hệ thống chỉ rõ lỗi tại trường lọc, không tổng hợp. Quay lại bước 3.

### E3 — Không thể tải số liệu (bước 4)

- Hệ thống thông báo "Không tải được dashboard" kèm nút "Tải lại"; không hiển thị trạng thái trống hoặc số 0 thay cho lỗi.

## Ngoài phạm vi

- Gửi thông báo hoặc tự động khóa tài khoản khi phát hiện bất thường.
- Cấu hình ngưỡng bất thường trên giao diện.
- Xuất báo cáo dashboard.
- Theo dõi theo thời gian thực.

## Đối chiếu tiêu chí chấp nhận

| Tiêu chí | Nội dung đáp ứng |
|---|---|
| AC-01 | Tiền điều kiện; Dòng cơ bản bước 2; E1. |
| AC-02 | Dòng cơ bản bước 3; A1, A2, E2. |
| AC-03 | Khối "Tổng quan". |
| AC-04 | Khối "Theo phòng ban". |
| AC-05 | Khối "Tài khoản hoạt động nhiều nhất". |
| AC-06 | Khối "Cơ cấu hoạt động". |
| AC-07 | Khối "Cảnh báo bất thường"; A4. |
| AC-08 | Dòng cơ bản bước 7–8. |
| AC-09 | Phạm vi dữ liệu. |
| AC-10 | A3, E3. |
| AC-11 | Hậu điều kiện; Dòng cơ bản bước 6. |

## Tái sử dụng và phần cần sửa

| Thành phần có sẵn | Cách dùng lại | Cần sửa |
|---|---|---|
| Nhật ký truy vết (`GET /audit-logs`, UC-CHUNG-06) | Làm nguồn dữ liệu và đích khi chọn số liệu. | Chưa có bộ lọc theo phòng ban; chưa có API tổng hợp. |
| Quyền `audit.view` | Dùng làm điều kiện xem. | Không cần. |
| Vai trò SystemAdmin, phạm vi tài khoản, phòng ban, vai trò, nhật ký | Dùng làm nơi đặt menu và dashboard. | Thêm mục "Dashboard hoạt động" vào trang làm việc của Quản trị hệ thống. |
| Hành động nhật ký (đăng nhập, từ chối, tra cứu…) | Dùng để đếm đăng nhập thất bại và thao tác bị từ chối. | Kiểm tra nhật ký đã ghi đủ đăng nhập thất bại và thao tác bị từ chối. |

## Điểm cần xác nhận

| # | Spec đang chọn | Lý do cần xác nhận |
|---|---|---|
| 1 | Ngưỡng bất thường: 5 lần đăng nhập thất bại; ngoài 06:00–22:00; gấp 3 lần kỳ trước. | User story chỉ nêu ví dụ, chưa có ngưỡng. |
| 2 | Tài khoản tính theo phòng ban hiện tại. | Tài khoản chuyển phòng ban sẽ kéo cả lịch sử cũ sang phòng ban mới. |
| 3 | Tài khoản không hoạt động tính trên tài khoản đang hoạt động (chưa bị khóa). | Chưa rõ có tính tài khoản bị khóa hay không. |
| 4 | Xem dashboard được ghi nhật ký. | Giữ nhất quán với UC-CHUNG-06 nhưng làm tăng số dòng nhật ký. |
