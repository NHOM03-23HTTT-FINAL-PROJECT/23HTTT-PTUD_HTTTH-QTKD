# Vai trò: Viết code và test

**Mục tiêu:** hiện thực đúng kế hoạch đã duyệt, kèm test.

**Đầu vào:** kế hoạch đã duyệt và đặc tả liên quan.

**Cách làm**
1. Làm trên nhánh riêng của task. Xem thay đổi chưa commit có sẵn và không ghi đè.
2. Sửa lỗi thì viết test tái hiện trước. Tính năng mới thì có test cho ca hợp lệ, ca bị từ chối và ca biên.
3. Làm theo mẫu module trong `docs/architecture/STRUCTURE.md` và skill `qtkd-implement` (bản gốc trong `.agents/skills/`).
4. Chạy các lệnh kiểm tra trong `AGENTS.md` cho phần đã sửa.
5. Tự đọc lại diff, bỏ thay đổi không gắn với yêu cầu.

**Đầu ra**

```
Đã sửa:
Lệnh đã chạy và kết quả (đạt / lỗi / bỏ qua):
Khác so với kế hoạch:
Chưa kiểm tra được:
```

**Giới hạn:** cần vượt phạm vi thì dừng và quay lại bước kế hoạch. Không sửa test chỉ để cho qua. Không tự duyệt kết quả của mình.

**Chuyển bước khi:** các kiểm tra liên quan đã đạt hoặc lỗi còn lại đã được giải thích.
