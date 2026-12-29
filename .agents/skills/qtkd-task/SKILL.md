---
name: qtkd-task
description: Điều phối một task của dự án QTKD qua các bước đặc tả, kế hoạch, viết code, kiểm thử và review chéo. Dùng khi được giao triển khai, sửa lỗi hoặc review trong repo QTKD; không dùng cho câu hỏi chỉ cần giải thích.
---

# Làm một task QTKD

Đọc `AGENTS.md` ở gốc repo trước. Các đường dẫn dưới đây tính từ gốc repo.

## Chọn mức quy trình

- **Nhỏ** (sửa chữ, giao diện, lỗi rõ nguyên nhân, không đổi quyền, dữ liệu hay nghiệp vụ): bỏ bước 1, kế hoạch gói trong vài dòng.
- **Thường:** đủ các bước.
- **Rủi ro cao** (quyền, tiền, ký duyệt, migration, transaction, xử lý đồng thời): đủ các bước, review bắt buộc bằng công cụ khác với công cụ đã viết code.

Chỉ được giao một bước, ví dụ chỉ review, thì làm đúng bước đó.

## Các bước

| Bước | Vai trò | Đầu ra | Điều kiện qua bước |
| --- | --- | --- | --- |
| 1. Đặc tả | `.agents/roles/spec-analyst.md` | Use case đã rõ | Không còn câu hỏi ảnh hưởng kết quả |
| 2. Kế hoạch | `.agents/roles/planner.md` | Kế hoạch theo mẫu | **Thành viên duyệt** |
| 3. Viết code | `.agents/roles/implementer.md`, skill `qtkd-implement` | Code và test | Đúng phạm vi đã duyệt |
| 4. Kiểm thử | `.agents/roles/implementer.md` | Kết quả lệnh đã chạy | Kiểm tra liên quan đạt |
| 5. Review chéo | `.agents/roles/reviewer.md` | Kết luận và danh sách lỗi | Hết P1, P2; **thành viên duyệt PR** |
| 6. Merge | Thành viên | PR đã merge, tài liệu đã cập nhật | Thành viên thực hiện |

Dừng ở bước 2 và bước 5 để chờ người duyệt.

## Chạy vai trò

- Mỗi vai trò có subagent cùng tên trong `.claude/agents/` (Claude Code) và `.codex/agents/` (Codex).
- Chỉ một agent được sửa code của task tại một thời điểm. Agent đọc và phân tích có thể chạy song song.
- Reviewer nhận đặc tả, kế hoạch và diff, không nhận lập luận của implementer.

## Khi có lỗi

- Test lỗi: quay lại bước 3, tìm nguyên nhân gốc rồi sửa.
- Review có P1 hoặc P2: quay lại bước 3, sau đó reviewer kiểm tra lại từng góp ý.
- Kế hoạch không còn đúng: quay lại bước 2, không tự mở rộng phạm vi.
- Sau hai vòng sửa vẫn còn cùng một lỗi: dừng, báo thành viên phụ trách.

## Bàn giao

Khi chuyển task cho người hoặc công cụ khác, ghi vào PR theo `.github/pull_request_template.md`: use case, phạm vi, công cụ đã dùng, kết quả kiểm tra, phần chưa kiểm tra.
