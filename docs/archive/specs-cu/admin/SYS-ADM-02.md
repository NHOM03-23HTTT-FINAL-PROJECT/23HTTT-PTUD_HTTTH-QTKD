# SYS-ADM-02 — Xem nhật ký hoạt động của từng tài khoản

| Mục | Nội dung |
|---|---|
| Tác nhân | Quản trị hệ thống. |
| Mục tiêu | Tra cứu danh sách nhật ký hoạt động của một tài khoản và xem chi tiết từng hoạt động để truy vết ai đã làm gì, lúc nào, trên đối tượng nào, thay đổi ra sao. (US-ADM-02 – Xem danh sách và chi tiết nhật ký hoạt động của từng tài khoản) |
| Kích hoạt | Người dùng chọn một tài khoản trong danh sách tài khoản, chọn "Nhật ký truy vết" trong menu quản trị, hoặc chọn một số liệu trên dashboard (SYS-ADM-01). |

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01).
- Người dùng có quyền xem nhật ký truy vết (`audit.view`).

## Hậu điều kiện

- Hệ thống hiển thị các dòng nhật ký thỏa điều kiện lọc, có phân trang.
- Nhật ký và dữ liệu nghiệp vụ không thay đổi.
- Mỗi lần tra cứu danh sách và mỗi lần xem chi tiết được ghi thêm một dòng nhật ký.

## Phạm vi dữ liệu

- Nhật ký chỉ đọc. Không có thao tác sửa hoặc xóa.
- Trường nhạy cảm (mật khẩu, mã xác thực, token) không hiển thị ở danh sách và chi tiết, kể cả giá trị trước và sau.
- Danh sách sắp xếp mới nhất trước.

## Danh sách

| Cột | Nội dung |
|---|---|
| Thời điểm | Thời điểm thực hiện. |
| Người thực hiện | Họ tên, tài khoản. |
| Phòng ban | Phòng ban của người thực hiện. |
| Hành động | Tên hành động, ví dụ đăng nhập, tạo, sửa, trình, duyệt. |
| Đối tượng | Loại và mã đối tượng. |
| Trạng thái | Trạng thái trước và sau (nếu có). |
| Địa chỉ IP | Địa chỉ IP của người thực hiện. |

## Chi tiết

- Toàn bộ thông tin ở danh sách.
- Danh sách trường thay đổi: tên trường, giá trị trước, giá trị sau.
- Ghi chú hoặc lý do kèm theo (nếu có).
- Liên kết "Xem các hoạt động khác trên đối tượng này".

## Dòng cơ bản

1. Người dùng chọn một tài khoản hoặc chọn "Nhật ký truy vết".
2. Hệ thống kiểm tra quyền và hiển thị bộ lọc: khoảng thời gian (mặc định 7 ngày gần nhất), phòng ban, người thực hiện, loại đối tượng, mã đối tượng, hành động. Khi vào từ một tài khoản hoặc từ dashboard, các điều kiện tương ứng được điền sẵn.
3. Người dùng nhập điều kiện lọc và chọn "Tìm".
4. Hệ thống kiểm tra điều kiện lọc hợp lệ.
5. Hệ thống truy vấn nhật ký, sắp xếp mới nhất trước, phân trang (mặc định 20 dòng, tối đa 100 dòng mỗi trang).
6. Hệ thống hiển thị danh sách theo bảng "Danh sách".
7. Hệ thống ghi nhận việc tra cứu vào nhật ký (người tra cứu, thời điểm, điều kiện lọc).
8. Người dùng chọn một dòng nhật ký.
9. Hệ thống hiển thị chi tiết theo mục "Chi tiết".
10. Hệ thống ghi nhận việc xem chi tiết vào nhật ký (người xem, mã dòng nhật ký). Use Case kết thúc.

## Dòng thay thế

### A1 — Xem toàn bộ lịch sử của một đối tượng (bước 2)

- Khi lọc theo mã đối tượng mà không chọn ngày, hệ thống bỏ giới hạn thời gian mặc định và giới hạn khoảng tối đa, trả toàn bộ lịch sử của đối tượng đó. Tiếp tục bước 4.

### A2 — Không có kết quả (bước 6)

- Hệ thống hiển thị "Không có nhật ký phù hợp với điều kiện tìm kiếm", giữ nguyên bộ lọc và cho phép sửa điều kiện. Quay lại bước 3.

### A3 — Đặt lại bộ lọc (bước 3)

- Người dùng chọn "Đặt lại" → hệ thống trả bộ lọc về mặc định (7 ngày gần nhất, không lọc tài khoản). Quay lại bước 3.

### A4 — Xem hoạt động khác trên cùng đối tượng (bước 9)

- Người dùng chọn liên kết ở chi tiết → hệ thống mở danh sách đã lọc theo loại và mã đối tượng, áp dụng A1. Tiếp tục bước 4.

### A5 — Quay lại danh sách (bước 9)

- Người dùng chọn "Quay lại" → hệ thống hiển thị lại danh sách với đúng bộ lọc và trang đang xem.

### A6 — Mở đối tượng liên quan (bước 9)

- Người dùng chọn mã đối tượng → hệ thống mở chi tiết đối tượng nếu còn tồn tại và người dùng có quyền xem; nếu không, hệ thống thông báo không mở được và vẫn giữ chi tiết nhật ký.

## Dòng ngoại lệ

### E1 — Không có quyền (bước 2)

- Hệ thống từ chối truy cập, hiển thị "Bạn không có quyền xem nhật ký truy vết" và không trả dữ liệu.

### E2 — Điều kiện lọc không hợp lệ (bước 4)

- Thời điểm kết thúc trước thời điểm bắt đầu hoặc khoảng vượt 366 ngày → hệ thống chỉ rõ lỗi tại trường lọc, không truy vấn. Quay lại bước 3.

### E3 — Yêu cầu sửa hoặc xóa nhật ký

- Hệ thống không cung cấp thao tác sửa, xóa. Yêu cầu thay đổi nhật ký gửi trực tiếp tới Back-end bị từ chối (405), nhật ký không đổi và việc từ chối được ghi nhận.

### E4 — Không thể tải danh sách (bước 5)

- Hệ thống thông báo "Không tải được nhật ký" kèm nút "Tải lại"; không hiển thị "Không có nhật ký" thay cho lỗi.

### E5 — Dòng nhật ký không tồn tại (bước 9)

- Hệ thống thông báo không tìm thấy dòng nhật ký và quay lại danh sách.

## Ngoài phạm vi

- Sửa, xóa, ẩn hoặc chú thích nhật ký.
- Xuất danh sách nhật ký.
- Tìm kiếm toàn văn trong nội dung thay đổi.

## Đối chiếu tiêu chí chấp nhận

| Tiêu chí | Nội dung đáp ứng |
|---|---|
| AC-01 | Tiền điều kiện; Dòng cơ bản bước 2; E1. |
| AC-02 | Dòng cơ bản bước 1, 5. |
| AC-03 | Bảng "Danh sách". |
| AC-04 | Dòng cơ bản bước 2–3; A3. |
| AC-05 | A1. |
| AC-06 | A2, E2, E4. |
| AC-07 | Dòng cơ bản bước 8–9; mục "Chi tiết". |
| AC-08 | A4, A5. |
| AC-09 | Phạm vi dữ liệu. |
| AC-10 | E3. |
| AC-11 | Dòng cơ bản bước 7, 10. |

## Tái sử dụng và phần cần sửa

| Thành phần có sẵn | Cách dùng lại | Cần sửa |
|---|---|---|
| `GET /audit-logs` và `GET /audit-logs/{id}` (UC-CHUNG-06) | Giữ đường dẫn, quyền, phân trang, ghi nhật ký tra cứu và xem chi tiết. | Thêm bộ lọc và cột phòng ban. |
| `GET /audit-logs/options` | Giữ làm nguồn giá trị cho bộ lọc. | Thêm danh sách phòng ban. |
| Chặn sửa, xóa nhật ký (405 `AUDIT_IMMUTABLE`) | Dùng nguyên. | Không cần. |
| Màn hình "Nhật ký truy vết" trong menu quản trị | Giữ làm màn hình danh sách. | Thêm điểm vào từ tài khoản và từ dashboard; che trường nhạy cảm ở chi tiết nếu chưa có. |

## Điểm cần xác nhận

| # | Spec đang chọn | Lý do cần xác nhận |
|---|---|---|
| 1 | Bộ lọc phòng ban dựa trên phòng ban hiện tại của người thực hiện. | Nhật ký chưa chắc lưu phòng ban tại thời điểm thực hiện. |
| 2 | Danh sách trường nhạy cảm cần che: mật khẩu, mã xác thực, token. | Cần nhóm chốt danh sách đầy đủ. |
| 3 | Khoảng tối đa 366 ngày. | Theo `list_api-audit.md`, giá trị này do nhóm tự đặt và chưa xác nhận. |
