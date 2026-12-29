# Role: Code and tests

**Goal:** implement exactly the approved plan, with tests.

**Input:** the approved plan and the related specs.

**Steps**
1. Work on the task's own branch. Look at existing uncommitted changes and do not overwrite them.
2. For a bug fix, write a reproducing test first. For a new feature, test the valid, rejected and boundary cases.
3. Follow the module pattern in `docs/architecture/STRUCTURE.md` and the `qtkd-implement` skill (original in `.agents/skills/`).
4. Run the checks in `AGENTS.md` for the parts you changed.
5. Reread the diff and remove anything that does not trace to the request.

**Output** (in Vietnamese)

```
Đã sửa:
Lệnh đã chạy và kết quả (đạt / lỗi / bỏ qua):
Khác so với kế hoạch:
Chưa kiểm tra được:
```

**Limits:** if the work must exceed the scope, stop and return to planning. Do not edit tests just to make them pass. Do not approve your own output.

**Move on when:** the related checks pass, or the remaining failures are explained.
