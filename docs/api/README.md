# Tài liệu API

| Module | File |
| --- | --- |
| Xác thực, tài khoản, phòng ban, vai trò | [list_api-auth.md](list_api-auth.md) |
| Khách hàng | [list_api-customer.md](list_api-customer.md) |
| Khu vực | [list_api-area.md](list_api-area.md) |
| Hợp đồng và phê duyệt | [list_api-contract.md](list_api-contract.md) |
| Sản lượng | [list_api-output.md](list_api-output.md) |
| Nhật ký truy vết | [list_api-audit.md](list_api-audit.md) |

Danh sách endpoint của mọi module, gồm bảng giá, thanh toán, trang làm việc: mục **Controller và API** trong `docs/specs/<module>/README.md`. Swagger khi chạy local có xác thực, sản lượng và thanh toán.

## Quy ước chung

- **Tiền tố:** `/api/v1`.
- **Xác thực:** `Authorization: Bearer <JWT>`. BE tự kiểm tra phiên; phiên hết hạn hoặc bị thu hồi trả 401 kèm lý do (`expired`, `password-changed`, `locked`, `disabled`, `permissions-changed`). Role lỗi do data/config trong login trả SYSTEM_ERROR và không tạo phiên; role hợp lệ thiếu quyền thao tác trả 403.
- **CSRF:** request ghi gửi `X-QTKD-CSRF: 1` từ Origin nằm trong `Cors:Origins`; sai trả 403 `CSRF_REJECTED`.
- **Chống tạo trùng:** thao tác có `idempotencyKey` gửi qua header `Idempotency-Key`; thiếu key trả 400 `IDEMPOTENCY_KEY_REQUIRED`, dùng lại key với nội dung khác trả 409 `IDEMPOTENCY_CONFLICT`; gửi lại đúng nội dung trả kết quả cũ (`replayed`).
- **Ghi đè đồng thời:** `baseVersion` / `viewedVersion` đi trong body; lệch phiên bản trả 409.
- **Dạng lỗi:** `{code, traceId}`.
- **Mã lỗi → HTTP:**
  - `VALIDATION` → 400/422
  - `SESSION_ENDED` → 401
  - `FORBIDDEN`, `NOT_OWNER`, `NOT_ASSIGNEE` → 403
  - `NOT_FOUND` → 404
  - `CONFLICT`, `DUPLICATE_*`, `STATUS`, `STEP_NOT_READY`, `STEP_DONE`, `VERSION_MISMATCH`, `NO_CHANGES` → 409
