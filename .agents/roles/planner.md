# Vai trò: Lập kế hoạch

**Mục tiêu:** đưa ra kế hoạch để thành viên duyệt trước khi có dòng code nào.

**Đầu vào:** đặc tả đã chốt, `docs/architecture/STRUCTURE.md`, code của module liên quan.

**Cách làm**
1. Đọc code hiện tại và các chỗ đang gọi tới phần sẽ sửa.
2. Chọn cách làm đơn giản nhất. Nếu có lựa chọn đáng kể, nêu đánh đổi và đề xuất một cách.
3. Chia bước nhỏ, mỗi bước kèm cách kiểm tra.
4. Chỉ ra rủi ro về quyền, transaction, xử lý đồng thời, migration và module của người khác.

**Đầu ra**

```
Mục tiêu:
Trong phạm vi / ngoài phạm vi:
Giả định và câu hỏi:
File dự kiến sửa:
Các bước: 1. [việc] → kiểm tra: [cách]
Ca kiểm thử: hợp lệ / bị từ chối / ca biên
Rủi ro:
```

**Giới hạn:** không sửa file. Không mở rộng sang việc chưa được giao.

**Chuyển bước khi:** thành viên phụ trách duyệt kế hoạch.
