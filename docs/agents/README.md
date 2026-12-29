# Thiết kế, tổ chức và điều phối agent

Nhóm có 7 thành viên: 5 người dùng Claude Code, 2 người dùng Codex. Agent ở đây là công cụ hỗ trợ xây dựng hệ thống, không phải chức năng trong sản phẩm.

**Về thời điểm:** bộ vai trò và quy trình này được chuẩn hóa ngày 28/12/2026, sau khi các chức năng chính đã hoàn thành. Nó gom lại cách làm đã hình thành trong dự án (hướng dẫn trong repo từ 28/10, đặc tả trước khi code, nhánh theo task, review chéo) và bổ sung phần còn thiếu. Việc đã diễn ra thực tế nằm ở [MINH-CHUNG.md](MINH-CHUNG.md).

## 1. Thiết kế

Bốn vai trò, mỗi vai trò có đầu vào, đầu ra và giới hạn riêng:

| Vai trò | Đầu ra | Giới hạn chính |
| --- | --- | --- |
| [Phân tích, đặc tả](../../.agents/roles/spec-analyst.md) | Đặc tả use case, câu hỏi mở | Không sửa code, không tự điền tiêu chí thiếu |
| [Lập kế hoạch](../../.agents/roles/planner.md) | Phạm vi, các bước, ca kiểm thử, rủi ro | Không sửa file |
| [Viết code và test](../../.agents/roles/implementer.md) | Code, test, kết quả chạy | Chỉ trong phạm vi đã duyệt |
| [Review](../../.agents/roles/reviewer.md) | Kết luận và lỗi theo mức P1, P2, P3 | Không sửa code, độc lập với người viết |

Lý do tách vai trò:

- Agent viết code dễ bỏ sót lỗi của chính nó, nên review phải chạy ở phiên khác và bắt đầu từ đặc tả.
- Kế hoạch được duyệt trước để phát hiện hiểu sai khi chưa tốn công viết code.
- Con người giữ quyết định nghiệp vụ, duyệt kế hoạch và duyệt PR.

## 2. Tổ chức

Quy tắc và vai trò chỉ viết một lần. Mỗi công cụ có một lớp cấu hình mỏng trỏ về bản gốc, nên Claude và Codex không lệch nhau.

```
AGENTS.md                         Quy tắc chung (bản gốc)
.agents/
  roles/*.md                      Bốn vai trò (bản gốc)
  skills/qtkd-task/               Quy trình một task (bản gốc)
  skills/qtkd-read-spec/          Đọc đặc tả SYS theo sprint (bản gốc)
  skills/qtkd-clean-code/         Code sạch, đúng và đủ theo đặc tả (bản gốc)
  skills/qtkd-backend-dotnet/     Viết backend ASP.NET Core, EF Core (bản gốc)
  skills/qtkd-frontend-react/     Viết frontend React, TypeScript (bản gốc)
  skills/qtkd-figma/              Đọc và vẽ Figma, dựng giao diện, cập nhật Figma theo giao diện đã chốt (bản gốc)
  skills/qtkd-implement/          Triển khai chức năng từ DB, API đến giao diện (bản gốc)
  skills/qtkd-review-pr/          Review PR được gán và comment lên PR (bản gốc)
.claude/                          Lớp Claude Code
  CLAUDE.md                       Nạp AGENTS.md
  agents/*.md                     Subagent, trỏ về .agents/roles
  skills/*/SKILL.md               Trỏ về skill gốc
.codex/
  agents/*.toml                   Agent của Codex, trỏ về .agents/roles
context/                          Bối cảnh, phạm vi sprint, quy tắc từ đề bài
docs/specs/                       Đặc tả, căn cứ nghiệp vụ chính
docs/architecture/, decisions/    Kiến trúc và quyết định kỹ thuật
.github/pull_request_template.md  Mẫu bàn giao giữa người và agent
```

| Nội dung | Claude Code | Codex |
| --- | --- | --- |
| Quy tắc chung | `CLAUDE.md` nạp `AGENTS.md` | Đọc thẳng `AGENTS.md` |
| Vai trò | `.claude/agents/*.md` | `.codex/agents/*.toml` |
| Quy trình | `.claude/skills/` trỏ về `.agents/skills/` | Đọc thẳng `.agents/skills/` |

## 3. Điều phối

```mermaid
flowchart LR
  A[1. Đặc tả] --> B[2. Kế hoạch]
  B --> G1{Người duyệt}
  G1 -->|Đồng ý| C[3. Viết code]
  G1 -->|Sửa| B
  C --> D[4. Kiểm thử]
  D -->|Lỗi| C
  D -->|Đạt| E[5. Review chéo]
  E -->|P1, P2| C
  E -->|Hết lỗi chặn| G2{Người duyệt PR}
  G2 --> F[6. Merge]
```

- **Chia việc:** theo module và use case. Mỗi task một nhánh, một người phụ trách, một agent được sửa code tại một thời điểm.
- **Trao đổi:** hai công cụ không nói chuyện trực tiếp. Chúng bàn giao qua đặc tả, kế hoạch, diff và mô tả PR.
- **Bất đồng:** thành viên phụ trách module chốt cách hiểu nghiệp vụ, rồi cập nhật đặc tả.
- **Vòng lặp:** sau hai vòng vẫn còn cùng một lỗi thì dừng để người xử lý.

### Review chéo Claude và Codex

Hai công cụ khác mô hình nên ít bỏ sót cùng một kiểu lỗi hơn. Vì tỷ lệ là 5:2, review khác công cụ được ưu tiên cho phần rủi ro:

- **Rủi ro cao** (quyền, tiền, ký duyệt, migration, xử lý đồng thời): bắt buộc review bằng công cụ khác với công cụ đã viết code.
- **PR viết bằng Codex:** một trong năm người dùng Claude review.
- **PR viết bằng Claude, rủi ro thường:** thành viên khác review ở phiên mới, có thể cùng dùng Claude, để không dồn hết cho hai người dùng Codex.

### Phân công

Module lấy theo cột `Module spec` trong kế hoạch.

| Thành viên | Module chính | Công cụ | Căn cứ |
| --- | --- | --- | --- |
| Xuân | Bảng giá, điều phối chung | Claude Code | Dùng Claude Code để lập bộ file này |
| Hiếu | Khách hàng | Claude Code | Dòng đồng tác giả trong commit, mô tả PR |
| Phong | Hợp đồng | Claude Code | Dòng đồng tác giả trong commit |
| Lộc | Phê duyệt, ký điện tử | Codex | Các nhánh `codex/*` |
| Minh | Sản lượng | Codex | Nhóm xác nhận |
| Đan Anh | Thanh toán | Claude Code | Nhóm xác nhận |
| Tuấn | Khu vực | Claude Code | Nhóm xác nhận |

## 4. Cách dùng

| Việc | Claude Code | Codex |
| --- | --- | --- |
| Làm trọn một task | `/qtkd-task <use case hoặc issue>` | "Dùng skill qtkd-task cho <use case hoặc issue>" |
| Triển khai một chức năng | `/qtkd-implement <use case>` | "Dùng skill qtkd-implement cho <use case>" |
| Viết code backend, frontend | `/qtkd-backend-dotnet`, `/qtkd-frontend-react` | "Dùng skill qtkd-... cho ..." |
| Đọc đặc tả, tự soát code, Figma | `/qtkd-read-spec`, `/qtkd-clean-code`, `/qtkd-figma` | "Dùng skill qtkd-... cho ..." |
| Review PR được gán, comment lên PR | `/qtkd-review-pr` hoặc `/qtkd-review-pr <số PR>`; tự kiểm tra: `/loop 15m /qtkd-review-pr` | "Dùng skill qtkd-review-pr cho PR #..." |
| Chỉ lập kế hoạch | "Dùng subagent planner cho ..." | "Dùng agent planner cho ..." |
| Chỉ review | "Dùng subagent reviewer cho PR #..." | "Dùng agent reviewer cho PR #..." |

Ví dụ yêu cầu review:

> Dùng reviewer cho PR #825. Đọc SYS-PAY-12, SYS-PAY-13 trước, sau đó mới đọc diff. Chỉ nêu lỗi đã xác minh, kèm file, dòng và cách tái hiện.
