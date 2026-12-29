---
name: qtkd-figma
description: Dùng khi đọc màn hình QTKD trong Figma, dựng giao diện frontend từ link Figma, vẽ màn hình ban đầu vào Figma từ đặc tả, hoặc khi so giao diện web với thiết kế.
---

# Đọc và vẽ Figma

Đọc `figma-design-system.md` ở gốc repo trước: màu, chữ, kích thước, khung mẫu và component đều nằm ở đó. Không chép số liệu sang nơi khác.

- File: `BF3HZlqrRjne0QChadhzJV`
- Trang chuẩn: [Luồng UI web (đồng bộ)](https://www.figma.com/design/BF3HZlqrRjne0QChadhzJV/?node-id=1136-34), node `1136:34`, chia section theo vai trò.
- Các trang `01` → `09` là bản vẽ cũ, dùng để hiểu luồng. **Không lấy màu, bo góc, kích thước từ đó.**

Trong link, `node-id=1136-34` ứng với node `1136:34`.

## Đọc Figma để làm frontend

1. Đọc đặc tả bằng skill `qtkd-read-spec`. Figma cho biết hình thức; đặc tả quyết định trường, quyền, trạng thái và lỗi.
2. Tìm khung: đọc danh sách section của `1136:34`, rồi mở đúng khung. Trang có hơn 28.000 lớp, luôn truyền node của khung, không đọc cả trang.
3. Lấy ảnh chụp khung và ngữ cảnh thiết kế (`get_screenshot`, `get_design_context`). Công cụ Figma yêu cầu nạp skill riêng nào thì nạp skill đó trước. Không có kết nối Figma thì xin người dùng ảnh chụp, không đoán.
4. Ghi: khung mẫu tương ứng, các khối từ trên xuống, component có sẵn dùng lại, token, trạng thái chưa được vẽ.
5. Code bằng component trong `frontend/src/components` và token trong `tokens.css`. Mã sinh từ Figma chỉ để tham khảo, không dán vào.
6. Tự bổ sung trạng thái Figma không vẽ mà đặc tả có: đang tải, rỗng, lỗi, thiếu quyền, chỉ đọc, đang gửi.
7. Chạy web ở khung rộng 1280, chụp và so với khung Figma. Kiểm tra thêm ở 1100 và 760.

Figma khác đặc tả hoặc khác code thì nêu rõ và hỏi.

## Vẽ màn hình ban đầu

Chỉ ghi vào Figma khi người dùng yêu cầu vẽ. Yêu cầu đọc hoặc code không bao gồm quyền sửa file Figma.

1. Từ đặc tả, liệt kê màn hình và trạng thái cần vẽ: luồng chính, mỗi A hoặc E có giao diện riêng, trạng thái rỗng. Đưa danh sách cho người dùng xác nhận trước khi vẽ.
2. Mỗi màn chọn một khung mẫu trong `figma-design-system.md` và nhân bản khung đó. Khung có sẵn đã đúng header, menu và footer.
3. Đặt khung mới trong section của đúng vai trò, bên phải hoặc dưới khung cuối, cách 120. Chưa rõ vai trò hoặc nhóm thì đặt trong một section mới tên `Nháp · <mã UC>`. Không sửa, xóa khung có sẵn.
4. Tên khung: `<số thứ tự> · <tên màn hình>`; trạng thái phụ ghi thêm sau dấu gạch, ví dụ `7 · Trình duyệt – thiếu thông tin`.
5. Dùng auto-layout cho các khối. Tô màu bằng mã trong `figma-design-system.md`, vì Variables trong file còn giữ bảng màu cũ.
6. Nội dung tiếng Việt có dấu, dữ liệu giả có chữ "Demo", ngày `dd/mm/yyyy`, tiền `100.000.000 ₫`. Không dùng dữ liệu khách hàng thật.
7. Chụp từng khung vừa vẽ, sửa chữ bị cắt và khối chồng nhau, rồi gửi link khung cho người dùng duyệt.

Khung được duyệt mới dùng để code. Quy định giao diện đổi thì cập nhật `figma-design-system.md` và `tokens.css` trong cùng thay đổi.
