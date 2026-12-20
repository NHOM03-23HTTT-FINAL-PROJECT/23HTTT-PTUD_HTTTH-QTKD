# Thiết kế: bảng điều khiển theo vai trò

## Mục tiêu

Mọi vai trò đều có thẻ **Việc cần làm** và nắm được tình hình nhanh qua số liệu, biểu đồ.

Không làm: thêm thư viện biểu đồ, API thống kê mới, báo cáo doanh thu hay sản lượng, đổi schema DB.

## Cách đã cân nhắc

| Cách                                                   | Được                            | Mất                                   |
| ------------------------------------------------------ | ------------------------------- | ------------------------------------- |
| A. Biểu đồ từ dữ liệu việc đang tồn                    | Gần như chỉ sửa frontend        | Không có xu hướng                     |
| B. Thêm API tổng hợp cho mọi vai trò                   | Nhiều chỉ tiêu, có xu hướng     | Thêm backend và test cho từng vai trò |
| **C. Như A, thêm xu hướng cho Ban Giám đốc (đã chọn)** | Ban Giám đốc xem được diễn biến | Vai trò khác không có xu hướng        |

## Bố cục chung

1. Thẻ số liệu, việc gấp tô nổi.
2. **Việc cần làm** (việc đầu tiên nên làm), cạnh biểu đồ tròn theo loại hồ sơ.
3. Biểu đồ cột theo thời gian chờ: hôm nay, 1–2 ngày, từ 3 ngày.
4. Bảng toàn bộ hồ sơ và các khối đang có.

Biểu đồ nằm trong một thành phần dùng chung, nhận danh sách việc. Không có việc thì hiện trạng thái trống.
Nhân viên Kinh doanh giữ nguyên biểu đồ đang có.

## Lưu ý: luôn đảm bảo bảng điều khiển (dashboard) luôn dễ hiểu đối với người dùng, dễ nhìn không quá nhiều chữ hay ký hiệu màu sắc mà làm rối mắt người xem

## Kế toán trưởng

`GET /dashboard/accounting` nhận thêm vai trò Kế toán trưởng. Việc cần làm gồm:

- Bảng thanh toán đang chờ phân công người duyệt.
- Bước duyệt bảng thanh toán được giao cho mình.
- Bảng thanh toán do mình lập còn thao tác tiếp theo.

Kỳ đã khóa chưa lập bảng là việc của Nhân viên Kế toán: chỉ hiện số đếm, không nằm trong việc cần làm.
Thẻ "Bảng giá chờ tôi xử lý" giữ như trang Nhân viên Kế toán.

## Admin hệ thống

Trang hoạt động hiện tại được thêm ở đầu danh sách việc cần làm lấy từ `AdminWorkspace.tsx`
(thông báo gửi lỗi, phòng chưa có trưởng phòng, tài khoản tạm khóa) và biểu đồ tròn theo ba loại đó.
Phần còn lại của `AdminWorkspace.tsx` không dùng đến nên được xóa.

## Xu hướng cho Phó Giám đốc và Tổng Giám đốc

Biểu đồ cột 6 tháng gần nhất: số quyết định phê duyệt, yêu cầu sửa, từ chối của chính người đăng nhập.
Dữ liệu lấy từ `GET /dashboard/board/results` đang có, gộp theo tháng ở frontend (giờ Việt Nam).

## Thứ tự làm

1. Kế toán trưởng.
2. Admin hệ thống.
3. Thành phần biểu đồ dùng chung, áp cho Trưởng phòng Kinh doanh, Khai thác, Pháp chế, Nhân viên Kế toán, Ban Giám đốc.
4. Xu hướng Ban Giám đốc.

## Kiểm tra

- Test đơn vị cho phần Kế toán trưởng.
- `npm run typecheck` và `dotnet test`.
- Mở từng trang bằng tài khoản demo trên DB tạm, không dùng DB Supabase chung.

## Để người làm tự quyết

Kích thước, màu biểu đồ (theo bảng màu sẵn có) và cách co trên màn hình hẹp.
