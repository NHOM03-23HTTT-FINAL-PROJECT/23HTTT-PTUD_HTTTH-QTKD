# API Hợp đồng và phê duyệt (SYS-CTR-01 → 11)

Nguồn: `frontend/src/features/contracts/api/contractsApi.ts`, `approvalApi.ts`, `frontend/src/mocks/contractsServer.ts` và `backend/src/QTKD.Api/Endpoints/ContractApprovalEndpoints.cs`. Quy ước chung (tiền tố, JWT, Idempotency-Key, mã lỗi) xem [list_api.md](../../../list_api.md).

> Sau khi ghép main: CRUD hợp đồng (SYS-CTR-01/02/03/05/06), tệp và US-CTR-19 có controller .NET; rà soát/phê duyệt và phân công người duyệt sử dụng implementation từ main. Trình duyệt (SYS-CTR-04) có endpoint `submit-check` và `submit` trong cùng controller. Xem [cách chạy và giới hạn](../../../backend/GETTING-STARTED.md).

## Endpoint thực thi bổ sung / điều chỉnh

Mọi endpoint cần Bearer JWT. Lệnh tạo, hủy, tải/xóa tệp và quyết định đề nghị hủy cần `Idempotency-Key`. BE không dùng `userId`/role từ body.

| Method | Endpoint | Body / quy tắc |
|---|---|---|
| POST | `/contracts/{code}/attachments` | multipart `file`, `baseVersion`; tối đa 20 MiB |
| GET | `/contracts/{code}/attachments/{id}` | Download có kiểm tra phạm vi hợp đồng |
| DELETE | `/contracts/{code}/attachments/{id}?baseVersion=` | Xóa liên kết ở Draft/RevisionRequested |
| POST | `/contracts/{code}/cancel` | `{baseVersion, reason}`; hủy nháp trực tiếp |
| POST | `/contracts/{code}/cancellation-requests` | `{baseVersion, party: company\|customer, reason}` |
| POST | `/contracts/{code}/cancellation-requests/{id}/decision` | `{baseVersion, approve, reason}`; version của đề nghị, lý do bắt buộc khi từ chối |

GET chi tiết trả thêm `customerSnapshot`, `history`, `cancellationRequests`. PUT tệp theo toàn bộ danh sách trong bảng đề xuất cũ không được triển khai. Thay bằng các endpoint tệp ở trên. Đợt này chỉ xử lý document_type Contract.
Trạng thái 03/11/2026:

| Phần | BE | FE |
|---|---|---|
| Rà soát, phê duyệt SYS-CTR-07 → 09 | Đã có (`ContractApprovalEndpoints.cs`) | `approvalApi.ts` gọi BE |
| Phân công người duyệt SYS-CTR-10 | Đã có (`ContractApprovalEndpoints.cs`, `ApprovalAssignmentService.cs`) | `approvalApi.ts` gọi BE (tab "Phân công người duyệt") |
| CRUD hồ sơ SYS-CTR-01/02/03/05/06, tệp và US-CTR-19 | Đã có (`ContractsController.cs`) | `contractsApi.ts` gọi BE khi bật `VITE_CONTRACTS_USE_BACKEND` |
| Trình duyệt SYS-CTR-04 | Đã có (`ContractsController.cs`, `ContractService.cs`, `ContractRepository.cs`; `POST submit` yêu cầu CSRF) | `contractsApi.ts` gọi BE khi bật `VITE_CONTRACTS_USE_BACKEND` |
| Tiến độ SYS-CTR-11 | Chưa nối hoàn chỉnh | Giữ ranh giới mock/API theo từng route |

> Bảng "Hồ sơ hợp đồng" bên dưới vẫn là đề xuất từ chữ ký hàm FE, chưa được nhóm BE chốt.

## Hồ sơ hợp đồng (SYS-CTR-01 → 06, 11) – đề xuất

| Method | Endpoint | SYS UC | Hàm FE | Ghi chú |
|---|---|---|---|---|
| GET | `/contracts/form-options` | CTR-01/03 | `contractsApi.getFormOptions` | Khách hàng Active, khu vực Active, mẫu, dịch vụ, loại hợp đồng |
| POST | `/contracts` | CTR-01 | `contractsApi.create` | Idempotency-Key; `{draft}`; chỉ lưu Nháp, chưa khởi tạo quy trình; `areaCode` để trống vì Trưởng phòng Khai thác gán khu vực, gửi khu vực trả 422 `VALIDATION` (`serviceAreas`); lỗi `CUSTOMER_INACTIVE` |
| PUT | `/contracts/{code}/attachments` | CTR-01/03 | `contractsApi.setAttachments` | FE đang gửi cả danh sách. Upload thật cần `POST` multipart và `DELETE …/attachments/{id}`; chỗ lưu trữ chưa chốt |
| GET | `/contracts?keyword&status&areaCode&contractType&page&size&view=all\|tracking` | CTR-02 (tracking → CTR-11 A10) | `contractsApi.list` | Trả kèm `scope` = `own \| department \| granted \| assigned` |
| GET | `/contracts/filter-options` | CTR-02 | `contractsApi.getListFilterOptions` | Khu vực, loại hợp đồng, phòng ban phối hợp |
| GET | `/contracts/{code}` | CTR-06 (dùng chung cho 03, 11) | `contractsApi.getDetail` / `getContract` | Ẩn ý kiến nội bộ Pháp chế với người ngoài Pháp chế (CTR-11 A9) |
| PUT | `/contracts/{code}` | CTR-03 | `contractsApi.update` | `{baseVersion, draft}`; chỉ người phụ trách, chỉ khi Nháp hoặc Yêu cầu chỉnh sửa; trạng thái giữ nguyên |
| GET | `/contracts/{code}/submit-check` | CTR-04 b3–5 | `contractsApi.checkSubmit` | → `{salesReviewer, resubmit}`; lỗi `NOT_OWNER` / `STATUS` / `MISSING` (kèm `items`) / `AREA_INACTIVE` (kèm `items`) / `NO_APPROVER` |
| POST | `/contracts/{code}/submit` | CTR-04 | `contractsApi.submit` | Idempotency-Key → `{contract, replayed}`; tạo lượt duyệt 3 bước: Rà soát kinh doanh giao Trưởng phòng KD (`department.manager_id` của phòng sở hữu), Rà soát pháp lý và Phê duyệt chờ phân công; submit lặp không tạo lượt trùng; cần `X-QTKD-CSRF: 1` và `Origin` hợp lệ, sai trả 403 `CSRF_REJECTED` |
| POST | `/contracts/{code}/cancel` | CTR-05 | `contractsApi.cancel` | `{reason}`; chỉ người phụ trách, chỉ hồ sơ Nháp |

### Gán khu vực cho hợp đồng và phụ lục (US-ARE-17)

Quyền `areas.manage`, là Trưởng phòng Khai thác quản lý phòng ban của mình.

| Method | Endpoint | Ghi chú |
|---|---|---|
| GET | `/contract-areas` | `items`: hồ sơ Nháp hoặc Yêu cầu chỉnh sửa có dịch vụ gắn mặt bằng chưa có khu vực hoặc khu vực đã tạm ngưng; `areas`: khu vực Hoạt động có cung cấp từng dịch vụ. Không trả giá trị hợp đồng và đơn giá. |
| PUT | `/contract-areas/{code}` | CSRF; `{baseVersion, assignments: [{itemId, areaCode}]}` → 204, tăng phiên bản hồ sơ, ghi `CONTRACT_AREAS_ASSIGNED` và báo người phụ trách. Lỗi `STATUS` / `CONFLICT` / `CANCELLATION_PENDING` / `AREA_ALREADY_ASSIGNED` / `AREA_INACTIVE` / `AREA_SERVICE_UNAVAILABLE` / `AREA_DUPLICATE` / `SERVICE_CHANGE_CONFLICT`. |

SYS-CTR-11 (tiến độ, lịch sử phê duyệt) hiện dùng chung `GET /contracts/{code}`. Nếu muốn tách quyền xem lịch sử, có thể thêm `GET /contracts/{code}/approval-history`.

## Rà soát, phê duyệt và phân công (SYS-CTR-07 → 10) – đã có ở BE

Tiền tố `/api/v1/approvals`, cần đăng nhập. `{id}` là `contract_id` (UUID), `step` là `sales | legal | board`. Route ghi cần `X-QTKD-CSRF: 1`, Origin hợp lệ và header `Idempotency-Key` (trừ `assignment` và `coordination`). BE kiểm tra vai trò, quyền, phạm vi phòng ban, assignee, thứ tự bước và phiên bản hồ sơ trong transaction.

| Method | Endpoint | SYS UC | Hàm FE (`approvalApi`) | Body / ghi chú |
|---|---|---|---|---|
| GET | `/inbox?step=&done=` | CTR-07/08/09 | `inbox` | Hồ sơ chờ xử lý (`done=false`) hoặc đã xử lý theo bước của người gọi |
| GET | `/contracts/{id}?step=` | CTR-07/08/09 | `read` | Hồ sơ kèm lượt duyệt hiện tại; chỉ người được giao trong phạm vi |
| POST | `/contracts/{id}/accept` | CTR-07 b5–6 | `accept` | `{roundId, stepId, viewedVersion, step}`; Submitted → Under Review |
| POST | `/contracts/{id}/decisions` | CTR-07/08/09 | `decide` | `{roundId, stepId, viewedVersion, step, decision: approve \| revision \| reject, comment}`; `comment` bắt buộc, tối đa 4000 ký tự |
| POST | `/contracts/{id}/handoff` | CTR-08 → 09 | `handoff` | `{roundId, stepId, viewedVersion, step}`; API tương thích cũ; UI mới dùng quyết định approve ở bước legal để lưu kết luận và chuyển bước nguyên tử, không gọi handoff riêng |
| GET | `/assignments` | CTR-10 | `assignments` | Quyền `approvals.assign` (vai trò SalesManager, LegalManager, BoardChair); hồ sơ đang trong lượt duyệt có bước người gọi phụ trách → `[{document, managedSteps}]` |
| GET | `/contracts/{id}/candidates?step=` | CTR-10 b4 | `candidates` | Quyền `approvals.assign`; người còn hoạt động, đúng vai trò và quyền duyệt của bước, không gồm người lập; bước `sales` phải cùng phòng hồ sơ |
| POST | `/contracts/{id}/assignment` | CTR-10, CTR-08 A4 | `assign` | Quyền `approvals.assign`, người gọi là trưởng (`department.manager_id`) phòng phụ trách bước; `{roundId, stepId, viewedVersion, assigneeId}` → `ReviewDocument`. Gán hoặc đổi người khi bước chưa bắt đầu; kích hoạt bước nếu đã tới lượt (trừ bước chờ bàn giao) |
| POST | `/contracts/{id}/pending-task/retry?step=` | CTR-07 → 09 | `retryPendingTask` | Gửi lại thông báo đang chờ; không chạy lại quyết định |
| GET | `/coordination-inbox` | CTR-08 A1 | `coordinationInbox` | Yêu cầu phối hợp gửi tới phòng ban của người gọi |
| GET | `/contracts/{id}/coordination` | CTR-08 A1 | `coordination` | Yêu cầu phối hợp của hồ sơ |
| POST | `/contracts/{id}/coordination` | CTR-08 A1.2 | `requestCoordination` | `{expected: {roundId, stepId, viewedVersion, step}, department, content}` |
| POST | `/contracts/{id}/coordination/{coordinationId}/reply` | CTR-08 A1.3–4 | `replyCoordination` | `{reply}` |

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
