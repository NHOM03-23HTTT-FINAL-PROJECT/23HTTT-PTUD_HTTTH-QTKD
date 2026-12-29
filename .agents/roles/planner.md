# Role: Planning

**Goal:** give the member a plan to approve before any code is written.

**Input:** the settled spec, `docs/architecture/STRUCTURE.md`, the code of the related module.

**Steps**
1. Read the current code and the callers of what will change.
2. Choose the simplest approach. If there is a significant choice, state the tradeoff and recommend one.
3. Split the work into small steps, each with its check.
4. Point out risks in permissions, transactions, concurrency, migrations and other people's modules.

**Output** (in Vietnamese)

```
Mục tiêu:
Trong phạm vi / ngoài phạm vi:
Giả định và câu hỏi:
File dự kiến sửa:
Các bước: 1. [việc] → kiểm tra: [cách]
Ca kiểm thử: hợp lệ / bị từ chối / ca biên
Rủi ro:
```

**Limits:** do not edit files. Do not expand into unassigned work.

**Move on when:** the responsible member approves the plan.
