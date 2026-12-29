---
name: qtkd-clean-code
description: Dùng khi viết, sửa hoặc tự soát code QTKD (backend hoặc frontend), khi cần biết code đã đúng và đủ theo đặc tả SYS chưa, hoặc trước khi báo một use case đã xong.
---

# Code sạch, đúng và đủ theo đặc tả

Đọc `AGENTS.md` ở gốc repo trước. Nguyên tắc chung nằm ở đó; skill này nói cách áp dụng khi viết code.

**Đúng** là hành vi khớp đặc tả. **Đủ** là mọi bước, nhánh và lỗi trong đặc tả đều có chỗ xử lý và có test. **Sạch** là không có gì ngoài hai điều đó.

## 1. Lập bảng đối chiếu trước khi viết

Lấy đặc tả bằng skill `qtkd-read-spec`. Mỗi ý trong đặc tả là một dòng:

| Mục đặc tả | Kết quả mong đợi | Code (file:dòng) | Test |
| --- | --- | --- | --- |
| Tiền điều kiện | | | |
| Dòng cơ bản, từng bước | | | |
| Dòng thay thế, từng A | | | |
| Dòng ngoại lệ, từng E | | | |
| Hậu điều kiện, cả khi thất bại | | | |

Bảng đặt trong kế hoạch hoặc mô tả PR, không đặt trong code. Một ý không cần code thì ghi lý do. Một ý chưa rõ thì ghi câu hỏi và hỏi người phụ trách.

## 2. Viết code

**Đặt đúng chỗ**

| Việc | Chỗ đặt |
| --- | --- |
| Nhận request, lấy người thao tác, trả kết quả | Controller |
| Kiểm tra đầu vào | Validator của module |
| Quy tắc nghiệp vụ, đổi entity sang DTO | Service |
| Truy vấn, khóa dòng, transaction, phạm vi dữ liệu | Repository |
| Gọi API | `features/<module>/api` |
| Tải dữ liệu, trạng thái màn hình | `hooks` |
| Hàm thuần: định dạng, đổi lỗi thành câu báo | `utils` |
| Hiển thị | `components`, `pages` |

**Tên và hàm**

- Tên nói đúng nghiệp vụ, dùng cùng từ với module đang có. Tìm trong code trước khi đặt từ mới.
- Mỗi hàm một việc. Thoát sớm khi không hợp lệ thay cho `if` lồng nhau.
- Giá trị có ý nghĩa nghiệp vụ (ngưỡng tiền, số ngày, cỡ tệp) đặt thành hằng số có tên, ở một nơi.
- Tìm hàm, component, mã lỗi có sẵn trước khi viết mới. Chỉ tách hàm dùng chung khi đã có hai chỗ thật sự dùng.

**Comment:** theo mục Comment trong `AGENTS.md`. Mã use case nằm ở PR và đặc tả.

## 3. Viết test

Mỗi dòng A và E có một test bị từ chối hoặc rẽ nhánh; dòng cơ bản có một test thành công. Thêm ca biên cho ngưỡng: ngay dưới, đúng bằng, ngay trên. Tên test mô tả hành vi, ví dụ `Create_rejects_quantity_below_zero`.

Thao tác ghi cần thêm: gửi lặp, phiên bản cũ, sai người, sai phạm vi, sai trạng thái.

## 4. Tự soát trước khi báo xong

1. Điền hết cột Code và Test của bảng đối chiếu. Còn ô trống thì chưa xong.
2. Đọc `git diff`: mỗi dòng gắn với một dòng trong bảng. Dòng không gắn được thì bỏ.
3. Xóa import, biến, hàm thừa do chính mình tạo ra, code bị comment lại và `console.log`.
4. Chạy các lệnh kiểm tra trong `AGENTS.md`. Báo số đạt, lỗi và bỏ qua.

## Lỗi hay gặp

| Lỗi | Cách đúng |
| --- | --- |
| Chỉ làm dòng cơ bản, để A và E lại sau | Lập bảng ở bước 1, chưa đủ thì ghi rõ phần thiếu |
| Ẩn nút ở frontend rồi coi như đã phân quyền | Backend kiểm tra quyền, phạm vi, người được giao, trạng thái |
| Đặc tả khác code, tự chọn một bên | Nêu chỗ khác và hỏi |
| Sửa test cho khớp code sai | Đọc lại đặc tả, sửa code |
| Thêm tùy chọn, lớp trừu tượng "để sau dùng" | Bỏ |
