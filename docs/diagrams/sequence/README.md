# Sequence diagram

Mỗi use case một file: `<module>/<MÃ-UC>-ten-khong-dau.puml`, xuất kèm `.png` hoặc `.svg`. Bắt đầu từ [_template.puml](_template.puml).

## Cách vẽ từ spec

1. Mở `docs/specs/<module>/<MÃ-UC>.md`.
2. `Tác nhân` → `actor`. Trang giao diện → `boundary`, service → `control`, lưu trữ → `database`; tên thật xem ở `docs/specs/<module>/README.md`.
3. `Dòng cơ bản` → chuỗi thông điệp chính. `Dòng thay thế` → `alt`/`opt`. `Dòng ngoại lệ` → `break`.
4. `Hậu điều kiện` → phản hồi cuối.

Sơ đồ có sẵn được vẽ theo spec cũ: đối chiếu lại với spec hiện tại trước khi dùng.
