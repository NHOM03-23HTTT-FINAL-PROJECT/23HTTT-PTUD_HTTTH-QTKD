# CLAUDE.md

@../AGENTS.md

## Riêng cho Claude Code

- Quy tắc chung nằm ở `AGENTS.md`. File này chỉ ghi phần khác biệt của Claude Code.
- Bốn vai trò có sẵn dưới dạng subagent trong `.claude/agents/`: `spec-analyst`, `planner`, `implementer`, `reviewer`. Chỉ gọi subagent khi người dùng yêu cầu hoặc khi đang chạy skill `qtkd-task`.
- Review phải chạy ở phiên hoặc subagent khác với phiên đã viết code.
