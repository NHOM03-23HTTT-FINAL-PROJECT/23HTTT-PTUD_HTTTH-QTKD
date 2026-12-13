# Thay đổi database QTKD

Tài liệu bàn giao các thay đổi schema cho thành viên tích hợp API, báo cáo và dữ liệu. Nguồn chuẩn là migration EF Core trong `backend/src/QTKD.Infrastructure/Persistence/Migrations`; tài liệu này không thay thế migration.

## 12/12/2026 — Một vai trò và một tài khoản Giám đốc

Migration [`20261212000500_SingleDirector`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261212000500_SingleDirector.cs) chạy sau `20261212000400_ContractItemEstimatedQuantity`. [SQL migration](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261212000500_SingleDirector.sql)

- Giữ một tài khoản `BoardMember` (ưu tiên trưởng phòng BGD, sau đó `BoardChair`); các tài khoản giám đốc khác chuyển `Disabled` và bị thu hồi phiên đăng nhập. Nhãn enum `BoardChair` còn trong PostgreSQL nhưng không dữ liệu nào dùng.
- Bước duyệt chưa quyết định và yêu cầu hủy đang chờ của các tài khoản đó chuyển cho Giám đốc; bước cấp Giám đốc đã tới lượt mà chưa có người được giao luôn cho Giám đốc.
- Index duy nhất `user_account_single_director_key` chặn tài khoản Giám đốc thứ hai chưa `Disabled`.
- Phiên ký đang mở giữ nguyên người ký; nếu người ký bị vô hiệu hóa thì hủy phiên và gửi ký lại. Liệt kê: `SELECT s.* FROM qtkd.signing_session s JOIN qtkd.user_account u ON u.user_account_id = s.company_signer_id WHERE u.status = 'Disabled' AND s.status IN ('PendingSend', 'Signing');`

- Cấp bổ sung quyền `approvals.track`, `approvals.approve` cho `Accountant` và `payments.view` cho `BoardMember`, `BoardChair` để xem và xử lý bước duyệt được giao.

## 09/12/2026 — Đề xuất gia hạn, không gia hạn và thông báo kết thúc hợp đồng

Migration [`20261211000100_PaymentIssuedFileIntegrity`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261211000100_PaymentIssuedFileIntegrity.cs) chạy sau [`20261209000200_PaymentApprovalAndIssue`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261209000200_PaymentApprovalAndIssue.cs). [SQL migration](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261211000100_PaymentIssuedFileIntegrity.sql)

- Nâng cấp an toàn, idempotent cho các DB đã áp `20261209000200` bản cũ (chưa có `issued_file_id`, `issued_file_sha256`) lẫn DB mới theo trình tự trong 1 transaction: gỡ trigger → `ADD COLUMN IF NOT EXISTS` → backfill chỉ khi cả 2 cột đều `NULL` từ bằng chứng khớp `qtkd.mail_outbox` (`PaymentIssued`) / `qtkd.audit_log` (`PAYMENT_ISSUED`) (không ghi đè, không ghép chéo khi mâu thuẫn) → hoàn thiện index/FK/CHECK → khôi phục trigger `payment_statement_guard` và `payment_issued_attachment_guard`.

## 09/12/2026 — Phê duyệt & phát hành bảng thanh toán (SYS-PAY-04, SYS-PAY-05, SYS-PAY-09)

Migration [`20261209000200_PaymentApprovalAndIssue`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261209000200_PaymentApprovalAndIssue.cs) chạy sau [`20261209000100_PaymentStatementCreate`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261209000100_PaymentStatementCreate.cs). [SQL migration](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261209000200_PaymentApprovalAndIssue.sql)

| Bảng | Cột mới | Ý nghĩa & ràng buộc |
| --- | --- | --- |
| `qtkd.payment_statement` | `version integer NOT NULL DEFAULT 1` | Phiên bản nội dung bảng thanh toán (`payment_version_positive: version > 0`), gắn với `approval_round.record_version` và `signing_evidence.document_version`. |
| `qtkd.payment_statement` | `submission_note text NULL` | Ghi chú trình duyệt của lượt trình hiện hành (`SYS-PAY-04`). |
| `qtkd.payment_statement` | `issued_by uuid NULL` | FK → `qtkd.user_account(user_account_id)` (`ON DELETE RESTRICT`). Bắt buộc khác `NULL` với mọi lần phát hành mới; giữ `NULL` với dữ liệu lịch sử không có căn cứ `audit_log` (`PAYMENT_ISSUED`). |
| `qtkd.payment_statement` | `issued_file_id uuid NULL` | FK → `qtkd.attachment(attachment_id)` (`ON DELETE RESTRICT`), ghim bất biến tệp chứng từ đã phát hành để tải và gửi lại luôn trỏ đúng tệp. |
| `qtkd.payment_statement` | `issued_file_sha256 varchar(64) NULL` | Mã băm SHA-256 hex (64 ký tự) của tệp bản đã ký tại thời điểm phát hành để đối chiếu toàn vẹn nội dung tệp. |

- Bổ sung trigger `payment_statement_guard`, `payment_statement_line_guard` và `payment_issued_attachment_guard`: chặn thay đổi số liệu và dòng dịch vụ khi bảng không ở `Draft / Calculated / Reconciled / Revision`; bắt buộc `issued_by`, `issued_at`, `issued_file_id`, `issued_file_sha256` khi chuyển sang `Issued`; khóa hoàn toàn `UPDATE`/`DELETE` trên bảng `Issued` (`is_locked = true`, `PAY-05`) cũng như `attachment` của bảng đã phát hành; chặn bảng `Rejected` quay lại luồng trình duyệt (`APR-04`).
- Cấp bổ sung quyền `approvals.track`, `approvals.approve` cho `Accountant` và `payments.view` cho `BoardMember`, `BoardChair` để xem và xử lý bước duyệt được giao.
## 09/12/2026 — Đề xuất gia hạn, không gia hạn và thông báo kết thúc hợp đồng

| Thứ tự | Migration | Thay đổi chính |
| --- | --- | --- |
| 1 | [`20261209000050_RenewalAttachmentType`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261209000050_RenewalAttachmentType.cs) · [SQL](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261209000050_RenewalAttachmentType.sql) | Thêm giá trị `RenewalProposal` vào enum `document_record_type`. |
| 2 | [`20261209000100_ContractRenewal`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261209000100_ContractRenewal.cs) · [SQL](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261209000100_ContractRenewal.sql) | Thêm hai bảng `renewal_proposal`, `contract_non_renewal`; thêm cột `attachment.renewal_proposal_id`. |

- `qtkd.renewal_proposal`: mã `GH-yyyy-NNN` (unique), `contract_id`, `proposed_by`, `status` (`Draft`, `PendingDecision`, `AwaitingPayment`, `Approved`, `Rejected`, `Cancelled`, `Closed`, `Renewed`), ngày kết thúc mới, nội dung điều chỉnh, kết quả trao đổi, công nợ quá hạn, hạn thanh toán, quyết định của Trưởng phòng, `appendix_id` của phụ lục gia hạn và `version`. Mỗi hợp đồng có tối đa một đề xuất ở `Draft`, `PendingDecision`, `AwaitingPayment` hoặc `Approved` (index `renewal_proposal_open_key`).
- `qtkd.attachment.renewal_proposal_id`: tài liệu đính kèm của đề xuất lưu trong `attachment` với `record_type = 'RenewalProposal'`; ràng buộc `attachment_one_target` cập nhật cho loại này.
- `qtkd.contract_non_renewal`: lý do `CustomerDeclined`, `Other` hoặc `ManagerRejected`, ngày khách hàng thông báo, ghi chú, người và thời điểm ghi nhận. `superseded_at` được đặt khi gửi đề xuất gia hạn mới; mỗi hợp đồng có tối đa một bản ghi chưa bị thay thế.

Lịch sử đề xuất ghi trong `audit_log` với `entity_type = 'RenewalProposal'`; ghi nhận không gia hạn và thông báo kết thúc ghi với `entity_type = 'Contract'` (`CONTRACT_NOT_RENEWED`, `CONTRACT_END_NOTICE_SENT`). Mỗi lần gửi thông báo kết thúc là một dòng `CONTRACT_END_NOTICE_SENT` với `value_after` gồm `delivered` và `recipients`; người nhận nhận thông báo qua bảng `notification`.

## 08/12/2026 — Mã nghiệp vụ ngắn cho OUT Sprint 3

Migration [`20261208000200_OutputPublicCodes`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261208000200_OutputPublicCodes.cs) chạy sau [`20261208000100_OutputUnlock`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261208000100_OutputUnlock.cs). [SQL migration](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261208000200_OutputPublicCodes.sql)

| Bảng | Cột mới | Quy tắc cấp mã |
| --- | --- | --- |
| `qtkd.volume_line` | `public_code varchar(27) NOT NULL` | `SL-2027-000036`. Sequence `qtkd.output_line_code_seq`, lấy năm từ kỳ sản lượng. Cấp khi tạo dòng nhập tay hoặc tiếp nhận dòng mới từ ARE. |
| `qtkd.output_unlock` | `public_code varchar(27) NOT NULL` | `MK-2026-000006`. Sequence `qtkd.output_unlock_code_seq`, lấy năm trình theo giờ Việt Nam. Cấp khi trình thành công. |

- Mỗi bảng có unique index trên `public_code`. Trigger PostgreSQL cấp mã khi tạo và khóa mã sau khi cấp. Sequence chạy liên tục qua các năm. Phần số có tối thiểu 6 chữ số và có thể nhảy số khi giao dịch rollback.
- Migration cấp mã cho cả dữ liệu cũ, kể cả dòng lịch sử chưa xác nhận. UUID, `volume_line.record_code` cũ và snapshot đã chốt được bảo toàn.
- Tích hợp báo cáo dùng `public_code` làm nhãn hiển thị và dùng UUID để liên kết dữ liệu. API trả mã ngắn ở trường `code` và nhận cả mã cũ khi tra cứu. [Hướng dẫn API OUT](../docs/specs/outputs/list_api-output.md#tra-cứu-bằng-mã-nghiệp-vụ-out-sprint-3)

Đã kiểm tra build .NET và frontend, `npm run test:ef-parity --prefix DB`, DbTool migrate và seed lại trên DB tách biệt, cùng `npm run test:outputs --prefix DB` trên PostgreSQL local với Edge. Các ca backfill, giữ snapshot, tra cứu mã cũ và cấp mã đồng thời đều đạt.

Migration đã được kiểm chứng trên DB test local. DB dùng chung chưa được áp migration trong lượt này. Khi bàn giao môi trường, kiểm tra đúng kết nối bằng `npm run migrate:status --prefix DB` và áp migration trước khi chạy bản API mới. [Hướng dẫn migration](README.md#chạy-với-supabase)

## 08/12/2026 — Lượt nhập khu vực từ bảng tính

| Thứ tự | Migration | Thay đổi chính |
| --- | --- | --- |
| 1 | [`20261208000200_AreaImport`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261208000200_AreaImport.cs) · [SQL](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261208000200_AreaImport.sql) | Thêm bảng `qtkd.area_import` lưu mỗi lượt nhập khu vực đã ghi nhận. |

Bảng `qtkd.area_import`: `import_code` dạng `NK-yyyy-NNN` (unique), tập tin nguồn (`file_name`, `file_key`, `file_size` tối đa 5 MB), báo cáo kết quả (`report_key`, `report_size`), `imported_by` → `user_account`, `imported_at`, `created_count` (> 0) và `error_count`. Lượt kiểm tra hoặc hủy không ghi dòng nào; mỗi khu vực được tạo có nhật ký `AREA_CREATED` ghi mã lượt nhập trong `note`.

## 28/11/2026 — Tiếp nhận sản lượng từ khu vực và bỏ ngoại lệ OUT

Phạm vi: bàn giao ARE-05 → tiếp nhận OUT → xác nhận lại nguồn → trình và khóa kỳ; kèm thay đổi từ commit `7570540` về từ chối ghi nhận không hợp lệ. Hai migration bên dưới mang mốc ngày 27/11/2026; ngày trên là ngày ghi chú bàn giao.

| Thứ tự | Migration | Thay đổi chính |
| --- | --- | --- |
| 1 | [`20261127100200_OutputRejectExceptions`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261127100200_OutputRejectExceptions.cs) · [SQL](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261127100200_OutputRejectExceptions.sql) | Bỏ `volume_line.exception_code`, ngừng lưu trạng thái xác nhận `Exception`, bổ sung ràng buộc xác nhận và khóa kỳ. |
| 2 | [`20261127103000_OutputAreaSources`](../backend/src/QTKD.Infrastructure/Persistence/Migrations/20261127103000_OutputAreaSources.cs) · [SQL](../backend/src/QTKD.Infrastructure/Persistence/Migrations/Sql/20261127103000_OutputAreaSources.sql) | Thêm bảng nguồn bàn giao có phiên bản và liên kết từ dòng OUT; chặn khóa khi chưa nhận bản nguồn mới. |

Đây là thay đổi schema trong source. Ghi chú này **không xác nhận hai migration đã được áp trên DB dùng chung**; kiểm tra lịch sử của đúng môi trường trước khi tích hợp.

### 1. Bảng mới `qtkd.area_output_source`

Mỗi hàng là **một phiên bản xác nhận của một dòng nguồn khu vực**. Khóa chính ghép `(source_id, revision)`; cùng `source_id` có thể có nhiều hàng lịch sử. Các cột không có giá trị mặc định trong DDL này.

| Cột | Kiểu PostgreSQL | Cho NULL | Ý nghĩa |
| --- | --- | --- | --- |
| `source_id` | `uuid` | Không | ID ổn định của dòng nguồn, dùng lại khi xác nhận lại. |
| `revision` | `integer` | Không | Phiên bản nguồn, bắt đầu từ 1; bản sau phải có bản liền trước. |
| `reference` | `varchar(120)` | Không | Mã dòng chứng từ; API chuẩn hóa trim và chữ hoa. |
| `contract_id` | `uuid` | Không | FK → `qtkd.contract.contract_id`. |
| `billing_period` | `varchar(7)` | Không | Kỳ `YYYY-MM`, khớp tháng thực hiện dịch vụ theo giờ Việt Nam. |
| `area_id` | `uuid` | Không | FK → `qtkd.area.area_id`. |
| `area_code` | `varchar(50)` | Không | Mã khu vực tại lúc phát sinh theo chứng từ, lưu cùng phiên bản nguồn. |
| `area_name` | `varchar(200)` | Không | Tên khu vực tại lúc phát sinh theo chứng từ. |
| `service_id` | `uuid` | Không | FK → `qtkd.service.service_id`. |
| `quantity` | `numeric(19,4)` | Không | Sản lượng, không âm; tối đa 4 chữ số thập phân. |
| `unit` | `varchar(50)` | Không | Đơn vị tính của số liệu xác nhận. |
| `performed_at` | `timestamptz` | Không | Thời điểm thực hiện dịch vụ; không phải thời điểm nhập dữ liệu. |
| `confirmed_by` | `uuid` | Không | FK → `qtkd.user_account.user_account_id`; người xác nhận nguồn. |
| `confirmed_at` | `timestamptz` | Không | Thời điểm xác nhận phiên bản nguồn. |
| `evidence_name` | `varchar(255)` | Không | Tên tệp chứng từ có chữ ký. |
| `evidence_key` | `varchar(32)` | Không | Khóa lưu tệp gồm đúng 32 ký tự hex thường; không phải nội dung tệp hoặc URL công khai. |
| `evidence_size` | `bigint` | Không | Kích thước tệp theo byte, từ 1 đến 20.971.520 (20 MiB). |
| `reason` | `varchar(1000)` | Có điều kiện | Bản v1 bắt buộc NULL; từ v2 bắt buộc có lý do không rỗng. |

Ràng buộc, index và bảo vệ dữ liệu:

- `area_output_source_reference_key`: unique `(area_id, contract_id, reference)` **chỉ với `revision = 1`**. Không tạo hai nguồn độc lập cùng mã chứng từ trong cùng khu vực/hợp đồng; bản xác nhận lại dùng cùng nguồn. Kỳ không nằm trong khóa unique này.
- `area_output_source_valid`: kiểm tra phiên bản/lý do, chuỗi bắt buộc không rỗng, sản lượng không âm, kỳ khớp `performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh'`, định dạng khóa tệp và giới hạn kích thước tệp.
- `area_output_source_append_only`: chặn `UPDATE`, `DELETE`, `TRUNCATE`. Xác nhận lại bằng cách **INSERT phiên bản mới**, không sửa hàng cũ.
- `guard_area_output_handover`: khi thêm bản sau, phải có bản liền trước giữ nguyên `source_id`, `contract_id`, `area_id`, `billing_period`, `reference`. Chặn bàn giao nếu kỳ hợp đồng tương ứng đã `Locked`.
- Bốn FK trên bảng dùng `ON DELETE RESTRICT` để giữ tham chiếu lịch sử.
- Bật RLS; thu hồi toàn bộ quyền trực tiếp của `anon` và `authenticated` nếu các role này tồn tại. Luồng ứng dụng đi qua API kiểm tra quyền và phạm vi khu vực.

### 2. Hai cột mới trên `qtkd.volume_line`

| Cột | Kiểu | Cho NULL | Ý nghĩa |
| --- | --- | --- | --- |
| `area_source_id` | `uuid` | Có | Dòng nguồn khu vực đã được tiếp nhận. |
| `area_source_revision` | `integer` | Có | Phiên bản nguồn mà dòng OUT hiện đang sử dụng. |

- `volume_line_area_source_fkey`: FK ghép `(area_source_id, area_source_revision)` → `area_output_source(source_id, revision)`, `ON DELETE RESTRICT`.
- `volume_line_area_source_key`: unique `area_source_id`, bảo đảm **một nguồn chỉ gắn với một dòng OUT**. Nhiều dòng có giá trị NULL vẫn được phép.
- `volume_line_area_source_match`: hai cột phải cùng NULL hoặc cùng có giá trị. Nếu có liên kết thì `source_kind = 'Area'` và `source_key = upper(area_source_id::text)`.
- Hai cột không có default; migration không backfill liên kết cho dòng cũ. Các dòng nhập tay và nguồn `Area` cũ chưa có liên kết vẫn giữ hai giá trị NULL; không suy ra mọi dòng `source_kind = 'Area'` đều đã liên kết bảng mới.

### 3. Cách đọc dữ liệu và các trường hiện có chịu tác động

| Dữ liệu | Cách hiểu sau thay đổi |
| --- | --- |
| `area_output_source.revision` | Phiên bản nguồn ARE-05. Chọn bản lớn nhất theo **từng `source_id`** khi cần danh sách nguồn hiện hành; không cộng tất cả phiên bản lịch sử. |
| `volume_line.area_source_revision` | Bản nguồn đã nhận. Join bằng **cả hai cột FK** để lấy đúng chứng từ và số liệu nguồn của dòng OUT. |
| `volume_line.version` | Phiên bản của dòng OUT, độc lập với phiên bản nguồn. Tiếp nhận lần đầu tạo v1; cập nhật bản nguồn mới tăng version trên chính dòng OUT cũ. |
| `volume_period.revision` | Phiên bản tổng hợp của kỳ, độc lập với hai giá trị trên. Đây là cột đã có, không phải cột mới. |
| `volume_line.confirmed_by`, `confirmed_at` | Khi tiếp nhận nguồn, dùng người/thời điểm xác nhận tại ARE-05; `recorded_by`, `recorded_at` lưu người/thời điểm ghi nhận vào OUT. |
| `volume_line.area_code_snapshot`, `area_name_snapshot` | Khi tiếp nhận, dùng mã/tên lưu trên phiên bản nguồn; không thay bằng tên hiện tại trong danh mục khu vực. |
| `attachment`, `volume_line_version` | Dùng lại các bảng hiện có để liên kết chứng từ, lưu trước/sau, lý do và người cập nhật OUT. Không có bảng chứng từ hoặc bảng lịch sử OUT mới trong migration này. |
| `volume_period_version` | Tiếp tục lưu snapshot khi khóa kỳ. Không thay schema trong hai migration này. |

Không có cột trạng thái “Chờ tiếp nhận/Đã tiếp nhận” trên `area_output_source`. Trạng thái được suy ra từ dòng OUT liên kết và phiên bản đã nhận:

- Chưa có dòng OUT liên kết: nguồn chưa được tiếp nhận.
- Phiên bản nguồn mới nhất lớn hơn `volume_line.area_source_revision`: còn bản xác nhận lại cần nhận.
- Phiên bản đã nhận bằng bản nguồn mới nhất: đã tiếp nhận bản hiện hành.

Ví dụ: nguồn v1 = 15 TEU đã nhận vào OUT v1. Trưởng phòng thêm nguồn v2 = 12 TEU thì OUT vẫn giữ 15 TEU cho đến khi nhân viên tiếp nhận v2. Sau đó **cùng ID dòng OUT** thành 12 TEU, OUT v2; bản nguồn v1 và lịch sử 15 → 12 vẫn được giữ.

Khi bàn giao bản mới cho nguồn đã tiếp nhận, application tăng revision kỳ, đưa kỳ về `Draft` và xóa thông tin lần trình (`submitted_revision`, `submitted_by`, `submitted_at`). Dòng còn chờ bản nguồn mới bị loại khỏi tổng hợp đủ điều kiện và chặn trình/khóa toàn kỳ. Đây là hành vi application trên các cột đã có.

DB bổ sung constraint trigger `require_current_area_output_source` trên `volume_period`: khi chuyển sang `Locked`, kiểm tra ở cuối giao dịch và từ chối nếu dòng OUT đang liên kết bản nguồn cũ. Trigger này không tạo cột mới và không thay thế kiểm tra quyền tại API.

### 4. Thay đổi từ commit trước: bỏ ngoại lệ sản lượng

Migration `OutputRejectExceptions` thay đổi `qtkd.volume_line` như sau:

- **Xóa cột `exception_code`**. Các query, DTO hoặc báo cáo đọc trực tiếp cột này cần cập nhật.
- `confirmation_status` chỉ còn `Confirmed` hoặc NULL theo ràng buộc mới; `Exception` không còn là giá trị được phép. Đây là cột chuỗi, **không phải thay đổi PostgreSQL enum**.
- Trước khi xóa cột, ghi audit `OUTPUT_EXCEPTION_RETIRED` cho dòng có trạng thái `Exception` hoặc có `exception_code`. `value_before` giữ `exceptionCode`, `version`, `periodId`; `status_before` giữ trạng thái cũ.
- Dòng đang `Exception` được đặt `confirmation_status`, `confirmed_by`, `confirmed_at` về NULL. Giữ dòng sản lượng, số lượng, chứng từ và lịch sử; không tự coi dữ liệu này đã được đối soát hợp lệ.
- Thêm CHECK `volume_line_confirmation`: ba trường xác nhận cùng NULL, hoặc trạng thái `Confirmed` có đủ người và thời điểm xác nhận.
- Thêm CHECK `volume_line_confirmed_on_write` với **`NOT VALID`**: giữ được dòng cũ chưa xác nhận, nhưng lần INSERT/UPDATE tiếp theo phải đáp ứng điều kiện xác nhận nếu có `record_code`. Không tự `VALIDATE CONSTRAINT` trước khi xử lý hết dữ liệu cũ liên quan.
- Thay CHECK `volume_line_record_metadata` và hàm `require_output_lock_snapshot()`: khóa kỳ cần đúng revision đã trình, snapshot khóa, có dòng sản lượng, các dòng đã xác nhận và có phiên bản/chứng từ tương ứng.

Không bổ sung bảng yêu cầu đối soát trong hai migration này. [ADR 0005](../docs/decisions/0005-output-reconciliation-hold.md) hiện ghi nhận quyết định thiết kế, không phải schema đã triển khai.

### 5. Hướng dẫn đồng bộ cho nhóm

Chạy từ thư mục `DB/`, dùng cấu hình kết nối riêng đã được nhóm cấp:

```powershell
npm run connection:check
npm run migrate:status
```

Hai lệnh trên chỉ kiểm tra kết nối/trạng thái. Đối chiếu hai migration trong mục đầu với `qtkd.ef_migrations_history`; API không tự migrate khi khởi động.

Người phụ trách DB áp dụng migration đã review bằng công cụ chuẩn:

```powershell
npm run migrate:deploy
npm run migrate:status
```

`migrate:deploy` ghi lên DB cấu hình và áp **toàn bộ migration còn pending**, không chỉ hai migration OUT. Phối hợp dừng API phiên bản cũ trước khi đổi schema, đặc biệt vì cột `exception_code` bị xóa; chạy API tương thích sau khi schema sẵn sàng. Không chạy SQL migration thủ công, không reset/seed lại DB chung chỉ để nhận tính năng này.

Cả hai migration đều **không hỗ trợ `Down`** để bảo toàn lịch sử. Nếu cần sửa schema hoặc dữ liệu sau nâng cấp, dùng migration tiến đã được review; không rollback bằng cách drop bảng/cột lịch sử.

Sau nâng cấp, kiểm tra bảng mới, hai cột liên kết, FK/index/trigger và trạng thái migration; kiểm tra dữ liệu cũ chưa xác nhận trước khi trình kỳ. Kiểm thử hồi quy ở môi trường riêng theo [đặc tả API OUT](../docs/specs/outputs/list_api-output.md), gồm `npm run test:outputs` sau khi build API. Xem thêm [hướng dẫn DB](README.md) và [ADR 0004](../docs/decisions/0004-output-recording-and-filtering.md).
