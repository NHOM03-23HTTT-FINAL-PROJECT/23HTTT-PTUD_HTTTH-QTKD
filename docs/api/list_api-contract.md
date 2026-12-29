# API Hợp đồng và phê duyệt

Nguồn: controller trong `backend/src/QTKD.Api/Controllers/Contracts`, `ContractApprovals`, `Signatures`. Quy ước chung (JWT, CSRF, Idempotency-Key, mã lỗi) xem [README](README.md). Danh sách đầy đủ gồm phụ lục, chấm dứt và ký: [đặc tả Hợp đồng](../specs/contracts/README.md).

## Hồ sơ hợp đồng

Lệnh ghi cần CSRF; lệnh tạo, trình, hủy và quyết định cần `Idempotency-Key`. Người thao tác lấy từ phiên, không nhận từ body.

| Method | Endpoint | Quyền | Ghi chú |
|---|---|---|---|
| GET | `/contracts/form-options` | `customers.view` | Khách hàng, khu vực, mẫu, dịch vụ, loại hợp đồng để lập hồ sơ |
| GET | `/contracts/filter-options` | `contracts.view` | Lựa chọn cho bộ lọc |
| GET | `/contracts` | `contracts.view` | Danh sách trong phạm vi người dùng, có lọc và phân trang |
| GET | `/contracts/{code}` | `contracts.view` | Chi tiết, tiến độ, lịch sử; ý kiến nội bộ của Pháp chế ẩn với người ngoài Pháp chế |
| GET | `/contracts/{code}/effective` | `contracts.view` | Nội dung đang có hiệu lực sau các phụ lục |
| GET | `/contracts/{code}/locked-volumes` | `contracts.view` | Sản lượng đã khóa |
| POST | `/contracts` | `contracts.create`, `customers.view` | `{draft}`; lưu Nháp. Khu vực do Trưởng phòng Khai thác gán, gửi khu vực trả 422 `VALIDATION` |
| PUT | `/contracts/{code}` | `contracts.create`, `customers.view` | `{baseVersion, draft}`; người phụ trách sửa khi Nháp hoặc Yêu cầu chỉnh sửa |
| GET | `/contracts/{code}/submit-check` | `contracts.create` | Kiểm tra điều kiện trình duyệt |
| POST | `/contracts/{code}/submit` | `contracts.create` | Idempotency-Key → `{contract, replayed}`; tạo lượt duyệt: Rà soát kinh doanh, Rà soát pháp lý rồi Ban Giám đốc theo giá trị hợp đồng; submit lặp không tạo lượt trùng; cần `X-QTKD-CSRF: 1` và `Origin` hợp lệ, sai trả 403 `CSRF_REJECTED` |
| POST | `/contracts/{code}/cancel` | `contracts.create` | `{baseVersion, reason}`; hủy nháp |
| POST | `/contracts/{code}/cancellation-requests` | `contracts.create` | `{baseVersion, party: company \| customer, reason}` |
| POST | `/contracts/{code}/cancellation-requests/{id}/decision` | `approvals.approve` | `{baseVersion, approve, reason}`; từ chối phải có lý do |
| POST | `/contracts/{code}/attachments` | `contracts.create` | multipart `file`, `baseVersion`; tối đa 20 MiB |
| GET | `/contracts/{code}/attachments/{id}` | `contracts.view` | Tải tệp |
| DELETE | `/contracts/{code}/attachments/{id}?baseVersion=` | `contracts.create` | Gỡ tệp khi Nháp hoặc Yêu cầu chỉnh sửa |

### Gán khu vực cho hợp đồng và phụ lục (US-ARE-17)

Quyền `areas.manage`, là Trưởng phòng Khai thác quản lý phòng ban của mình.

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/contract-areas` | `items`: hồ sơ Nháp hoặc Yêu cầu chỉnh sửa có dịch vụ gắn mặt bằng chưa có khu vực hoặc khu vực đã tạm ngưng; `areas`: khu vực Hoạt động có cung cấp từng dịch vụ. Không trả giá trị hợp đồng và đơn giá. |
| PUT | `/contract-areas/{code}` | CSRF; `{baseVersion, assignments: [{itemId, areaCode}]}` → 204, tăng phiên bản hồ sơ, ghi `CONTRACT_AREAS_ASSIGNED` và báo người phụ trách. Lỗi `STATUS` / `CONFLICT` / `CANCELLATION_PENDING` / `AREA_ALREADY_ASSIGNED` / `AREA_INACTIVE` / `AREA_SERVICE_UNAVAILABLE` / `AREA_DUPLICATE` / `SERVICE_CHANGE_CONFLICT`. |

## Rà soát, phê duyệt và phân công (SYS-CTR-07 → 10)

Cần đăng nhập. `{id}` là `contract_id` (UUID), `step` là `sales | legal | board`. Route ghi cần `X-QTKD-CSRF: 1`, Origin hợp lệ và header `Idempotency-Key` (trừ `assignment` và `coordination`). BE kiểm tra vai trò, quyền, phạm vi phòng ban, assignee, thứ tự bước và phiên bản hồ sơ trong transaction.

| Method | Endpoint | SYS UC | Hàm FE (`approvalApi`) | Body / ghi chú |
|---|---|---|---|---|
| GET | `/approvals/inbox?step=&done=` | CTR-07/08/09 | `inbox` | Hồ sơ chờ xử lý (`done=false`) hoặc đã xử lý theo bước của người gọi |
| GET | `/approvals/contracts/{id}?step=` | CTR-07/08/09 | `read` | Hồ sơ kèm lượt duyệt hiện tại; chỉ người được giao trong phạm vi |
| POST | `/approvals/contracts/{id}/accept` | CTR-07 b5–6 | `accept` | `{roundId, stepId, viewedVersion, step}`; Submitted → Under Review |
| POST | `/approvals/contracts/{id}/decisions` | CTR-07/08/09 | `decide` | `{roundId, stepId, viewedVersion, step, decision: approve \| revision \| reject, comment}`; `comment` bắt buộc, tối đa 4000 ký tự |
| POST | `/approvals/contracts/{id}/sign-approval` | CTR-09 | — | `{roundId, stepId, viewedVersion, step: "board"}`; mở liên kết ký duyệt cho người ký của Ban Giám đốc |
| POST | `/approvals/contracts/{id}/handoff` | CTR-08 → 09 | `handoff` | `{roundId, stepId, viewedVersion, step}`; API tương thích cũ; UI mới dùng quyết định approve ở bước legal để lưu kết luận và chuyển bước nguyên tử, không gọi handoff riêng |
| GET | `/approvals/assignments` | CTR-10 | `assignments` | Quyền `approvals.assign` (vai trò SalesManager, LegalManager, BoardChair); hồ sơ đang trong lượt duyệt có bước người gọi phụ trách → `[{document, managedSteps}]` |
| GET | `/approvals/assignments/workload` | CTR-10 | — | Quyền `approvals.assign`; số hồ sơ đang chờ và đang rà soát của từng người |
| GET | `/approvals/contracts/{id}/candidates?step=` | CTR-10 b4 | `candidates` | Quyền `approvals.assign`; người còn hoạt động, đúng vai trò và quyền duyệt của bước, không gồm người lập; bước `sales` phải cùng phòng hồ sơ |
| POST | `/approvals/contracts/{id}/assignment` | CTR-10, CTR-08 A4 | `assign` | Quyền `approvals.assign`, người gọi là trưởng (`department.manager_id`) phòng phụ trách bước; `{roundId, stepId, viewedVersion, assigneeId}` → `ReviewDocument`. Gán hoặc đổi người khi bước chưa bắt đầu; kích hoạt bước nếu đã tới lượt (trừ bước chờ bàn giao) |
| POST | `/approvals/contracts/{id}/pending-task/retry?step=` | CTR-07 → 09 | `retryPendingTask` | Gửi lại thông báo đang chờ; không chạy lại quyết định |
| GET | `/approvals/coordination-inbox` | CTR-08 A1 | `coordinationInbox` | Yêu cầu phối hợp gửi tới phòng ban của người gọi |
| GET | `/approvals/contracts/{id}/coordination` | CTR-08 A1 | `coordination` | Yêu cầu phối hợp của hồ sơ |
| POST | `/approvals/contracts/{id}/coordination` | CTR-08 A1.2 | `requestCoordination` | `{expected: {roundId, stepId, viewedVersion, step}, department, content}` |
| POST | `/approvals/contracts/{id}/coordination/{coordinationId}/reply` | CTR-08 A1.3–4 | `replyCoordination` | `{reply}` |

Kết quả ghi: `{document, pendingTask}`. Mã lỗi: 400 `VALIDATION` / `IDEMPOTENCY_KEY_REQUIRED` / `INVALID_ASSIGNEE`; 403 `FORBIDDEN` / `NOT_ASSIGNEE` / `CSRF_REJECTED`; 404 `NOT_FOUND`; 409 `STEP_DONE` / `STEP_NOT_READY` / `VERSION_MISMATCH` / `IDEMPOTENCY_CONFLICT` / `ASSIGNMENT_IMMUTABLE` / `WORKFLOW_SNAPSHOT_MISSING` / `WORKFLOW_CONFIGURATION_INVALID`. Phân công: 403 `FORBIDDEN` khi không phải trưởng bộ phận phụ trách bước, 409 `ASSIGNMENT_IMMUTABLE` khi bước đã bắt đầu, 400 `INVALID_ASSIGNEE` khi người được chọn không hợp lệ.

Thông báo trong ứng dụng: `GET /api/v1/notifications` (100 thông báo mới nhất của người gọi).

## Đề xuất gia hạn và không gia hạn (SYS-CTR-23, SYS-CTR-24)

Các endpoint dưới `/api/v1` cần quyền `contracts.view`; ghi cần CSRF. Người phụ trách là Nhân viên Kinh doanh sở hữu hợp đồng; Trưởng phòng là Trưởng phòng Kinh doanh quản lý phòng sở hữu hợp đồng.

| Method | Đường dẫn | Hành vi |
|---|---|---|
| GET | `/contracts/{code}/renewal` | Tình trạng gia hạn (`none`, `proposing`, `approved`, `appendix-in-progress`, `renewed`, `not-renewed`), ngày kết thúc hiện hành, đề xuất đang mở, ghi nhận không gia hạn, lịch sử thông báo kết thúc, các bộ phận sẽ nhận thông báo và quyền thao tác. Người phụ trách, Trưởng phòng, Ban Giám đốc và Trưởng phòng Pháp chế xem được; người khác nhận 404. |
| POST | `/contracts/{code}/renewal-proposals` | Lập đề xuất (multipart: `payload` JSON + `files`). `submit: true` gửi Trưởng phòng, ngược lại lưu nháp. |
| GET/PUT | `/renewal-proposals/{code}` | Xem; sửa nháp hoặc đề xuất chờ thanh toán (kèm `version`, `removeFiles`, `submit`). |
| POST | `/renewal-proposals/{code}/cancel` | Người phụ trách hủy trước khi được chấp thuận; `{version, reason}`. |
| POST | `/renewal-proposals/{code}/decide` | Trưởng phòng quyết định `{version, decision: approve \| require-payment \| return \| reject, comment, paymentDueDate}`. Ý kiến bắt buộc trừ khi chấp thuận đề xuất không có công nợ quá hạn; `require-payment` chỉ khi có công nợ quá hạn. `reject` ghi nhận không gia hạn và gửi thông báo kết thúc. |
| POST | `/renewal-proposals/{code}/appendix` | Liên kết phụ lục gia hạn vừa lập `{version, appendixCode}`. Khi phụ lục Có hiệu lực, tác vụ vòng đời chuyển đề xuất sang `Renewed`. |
| GET | `/renewal-proposals/pending` | Đề xuất chờ quyết định của phòng Trưởng phòng quản lý. |
| GET | `/renewal-proposals/{code}/files/{fileId}` | Tải tài liệu đính kèm. |
| POST | `/contracts/{code}/non-renewal` | Ghi nhận không gia hạn `{reason: CustomerDeclined \| Other, noticeDate, note}`; đóng đề xuất đang mở và gửi thông báo kết thúc. |
| POST | `/contracts/{code}/end-notices` | Gửi lại thông báo kết thúc (đã ghi nhận không gia hạn hoặc đã hết hiệu lực). |

Mã lỗi: 403 `NOT_OWNER`/`FORBIDDEN`; 404 `NOT_FOUND`; 409 `CONTRACT_NOT_ACTIVE` (`details.status`), `RENEWAL_OPEN_EXISTS` (`details.code`, `details.status`), `RENEWAL_EXTENDED`, `NON_RENEWAL_EXISTS`, `NO_APPROVER`, `CONFLICT` (phiên bản cũ hoặc đề xuất đã đổi trạng thái); 422 `VALIDATION` với `details.fieldErrors`.

Thông báo kết thúc gửi cho Trưởng phòng Khai thác, Nhân viên Khai thác đang phụ trách khu vực của hợp đồng và Nhân viên Kế toán, ghi người nhận và thời điểm gửi; không có người nhận thì lưu `delivered = false` để gửi lại. Khi tác vụ vòng đời chuyển hợp đồng sang Hết hiệu lực, hệ thống báo người phụ trách và Trưởng phòng, gửi thông báo kết thúc nếu chưa gửi được lần nào và đóng đề xuất đang mở, trong cùng giao dịch với việc chuyển trạng thái. Tác vụ hiện chạy mỗi 30 giây thay vì lúc 00:00; mỗi hợp đồng chỉ chuyển một lần nên không gửi trùng.

Bộ lọc `renewalStatus=none` của danh sách sắp hết hạn và thẻ hợp đồng của khu vực ("Chưa có phụ lục gia hạn") gồm `none`, `proposing` và `approved`.
