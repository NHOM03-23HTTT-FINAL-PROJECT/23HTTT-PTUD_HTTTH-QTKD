# Quyết định chuyển data dictionary thành schema

> Ghi theo thời gian. Mục sau thay mục trước khi khác nhau; schema hiện hành là migration EF Core.

Nguồn là `data-dictionary.md` và `spec nghiệp vụ + hệ thống (8).docx` do người dùng cung cấp. Phạm vi được giao là toàn bộ schema của data dictionary, bao gồm bảng các sprint sau, không triển khai API hoặc chức năng ứng dụng tương ứng.

## Kiểu dữ liệu và cấu trúc

- UUID cho PK; bảng/cột giữ `snake_case`. Chưa thêm mã hiển thị KH-0001/HĐ-0001 vì dictionary không có cột mã riêng.
- `date` cho ngày hiệu lực; `timestamptz` cho thời điểm. `AREA_ASSIGNMENT.from_date/to_date` dùng thời điểm theo comment đã thống nhất.
- Decimal(19,2) cho tiền; Decimal(19,4) cho diện tích, sức chứa, sản lượng. Cần đối chiếu giới hạn thực tế khi nhóm chốt dữ liệu.
- Enum tiếng Anh không có khoảng trắng, ví dụ UnderReview, RevisionRequested, Succeeded. FE cần ánh xạ nhãn tiếng Việt.
- Trường chưa có kết quả là NULL: người/thời điểm quyết định, kết quả đối soát, thông tin ký. `DEPARTMENT.manager_id` nullable để khởi tạo quan hệ vòng với USER_ACCOUNT.
- Foreign key RESTRICT, không xóa dây chuyền hồ sơ và lịch sử. Quan hệ AREA_SERVICE dùng PK kép.
- Tên đăng nhập, email công ty, mã khu vực được kiểm tra unique không phân biệt hoa/thường ở SQL. Tên khu vực không trùng trong cùng cha, kể cả cấp gốc.
- Cột `version` của Customer và `row_version` của Area tự tăng khi có thay đổi thực. Contract version tăng khi nội dung đổi. Backend phải dùng điều kiện phiên bản đã đọc và xử lý cập nhật 0 dòng để phát hiện xung đột.

## Comment và khác biệt giữa các nguồn

- Loại cột bị gạch bỏ: CONTRACT.department_id, CONTRACT_ITEM.scope, CHANGE_REQUEST.detail và hai cột replacement_*. Thêm CONTRACT.updated_at theo comment đã thống nhất. Không tự triển khai các đề nghị trong comment còn mở.
- Giữ một role bắt buộc mỗi tài khoản theo dictionary, đã được người dùng chốt Phase 0 TASK-022/023 ngày 02/11/2026. Không triển khai nhiều role; thiếu grants khác với thiếu role. Các bổ sung Identity theo ADR 0001–0003 và migration 0003, không sửa dữ liệu dictionary nguồn.
- Giữ coordinates dạng text; chưa tách lat/long hay thêm PostGIS.
- ATTACHMENT/CHANGE_REQUEST/APPROVAL_ROUND/SIGNING_SESSION dùng record_type Contract hoặc PaymentStatement, với CHECK đúng một FK tương ứng. Phụ lục nằm trong CONTRACT, phân biệt bằng document_type.
- Giữ assignee_id NOT NULL và bất biến sau khi tạo bước theo dictionary. Spec có tình huống chờ phân công; muốn hỗ trợ phải thiết kế trạng thái và nullability bổ sung.
- Giữ CHANGE_REQUEST.contract_id vì cột chưa bị xóa trong dictionary, nhưng không suy ra quyền rút/chỉnh sửa hợp đồng bằng luồng generic này. Comment trong tài liệu cho biết luồng hợp đồng còn khác biệt.
- Bộ trạng thái bám dictionary. PRICE_LIST chưa có Submitted/Rejected/Superseded; APPROVAL_ROUND chưa có FK bảng giá. Chưa tự bổ sung các trạng thái/quan hệ này từ những phần spec còn khác nhau.

## Ràng buộc đã chuẩn bị

Migration có CHECK về MST, liên hệ khách hàng, kích thước/cấp khu vực, ngày hiệu lực, số tiền và dữ liệu quyết định. Index chặn hai lượt duyệt đang chạy trên cùng hồ sơ, hai bước hiện hành trong cùng lượt và hai phiên ký đang chạy cho cùng hồ sơ. Trigger cấm sửa/xóa/truncate audit log, giữ snapshot/lịch sử duyệt, bảo vệ nội dung hợp đồng ngoài Draft/RevisionRequested và tính đường dẫn cây khu vực.

RLS bật cho cả 26 bảng (và các bảng Identity thêm sau), thu hồi quyền của anon/authenticated; chưa tạo policy mở dữ liệu. Backend cần kết nối server được cấp quyền riêng. Không giả định dùng Supabase Auth hay nối USER_ACCOUNT với auth.users; không đưa thông tin kết nối DB hoặc PostgreSQL password vào frontend.

## Công việc vẫn cần có ở backend hoặc migration tiếp theo

Quyền theo vai trò/phạm vi hồ sơ, danh tính người thực hiện và assignee hiện tại phải kiểm tra ở API. CHECK decided_by = assignee_id không xác thực người gửi request. Transaction phải cập nhật nhất quán hồ sơ, lượt, bước và audit; hiện chưa có API/interceptor tự ghi audit. Kiểm tra khu vực/dịch vụ/khách hàng Active và các trạng thái chuyển tiếp không được thay thế bằng nút ẩn ở FE.

Dictionary chưa có Outbox, Idempotency-Key, dedup sự kiện callback ký, lịch sử phiên bản sản lượng hoặc đề nghị mở khóa. Không tự thêm các bảng này ngoài phạm vi 26 bảng. Snapshot demo chứa đối tượng workflow để minh họa bảo toàn cấu hình.

SYS-CTR-10 (chốt 03/11/2026): trưởng bộ phận phân công người duyệt cho từng hồ sơ, lưu thẳng vào `approval_step.assignee_id`; không có bảng cấu hình. Bảng `workflow_config` tạo ở migration `202611030002` đã bị bỏ ở `202611030003_approval_assignment`. Trigger `guard_approval_history` cho đổi người khi bước `NotStarted` hoặc `Pending` chưa tiếp nhận; quyết định và thứ tự vẫn không sửa được. Trưởng bộ phận xác định qua `department.manager_id`; người phân công còn phải có quyền `approvals.assign`, chỉ cấp cho vai trò trưởng: SalesManager, LegalManager (Trưởng phòng Pháp chế), BoardChair (Tổng Giám đốc). Seed đặt trưởng Pháp chế là `demo.legal.manager`, trưởng BGĐ là `demo.board.chair`.

Seed nhập lịch sử giả lập bằng INSERT; trigger bảo vệ cập nhật lịch sử không biến dữ liệu nhập sẵn thành bằng chứng quy trình đã thực thi. Các kiểm tra race condition, trigger, RLS, rollback và seed hai lần vẫn cần môi trường Supabase thực tế. Test offline chỉ xác nhận hình dạng và tính nhất quán của dữ liệu.

## Chuyển nguồn migration từ Prisma sang EF Core (04/11/2026)

Theo yêu cầu người dùng, EF Core sở hữu migration của toàn bộ schema `qtkd` qua `QtkdDbContext`; Prisma bị gỡ khỏi repo. Quyết định này thay cho bước trung gian cùng ngày (chỉ chuyển bảng `notification` sang `NotificationDbContext`), vốn chưa áp lên DB nào.

- 9 migration Prisma được giữ nguyên nội dung thành 9 migration EF đầu tiên (SQL gốc ở `backend/.../Persistence/Migrations/Sql`). DB mới dựng từ EF giống hệt DB cũ do Prisma dựng, kể cả CHECK, trigger, RLS và grants ban đầu.
- DB đã dựng bằng Prisma được "adopt": `QTKD.DbTool adopt` ghi 9 id EF tương ứng vào `__EFMigrationsHistory` sau khi xác nhận `_prisma_migrations` đủ 9 migration hoàn tất, không chạy DDL. `_prisma_migrations` giữ làm lịch sử.
- Model EF mô tả bảng/cột/khóa/index thường/sequence/enum. Test `DB/tests/ef-schema-parity.mjs` so model với DB dựng từ SQL trên PGlite. Lần đối chiếu đầu phát hiện 2 FK `contract_department_fk`, `contract_cancelled_by_fk` và unique `NULLS NOT DISTINCT` của `contract_item`: các phần này được thêm bằng SQL thô ở `202611020004_contracts`, nên `schema.prisma` cũ không có. Model EF nay đã có cả 3. CHECK, trigger, RLS và index biểu thức vẫn chỉ ở SQL.
- EF không biểu diễn được `ON UPDATE` của FK. FK hiện có giữ `ON UPDATE RESTRICT/CASCADE` trong DB; FK do EF tạo về sau là `NO ACTION`.
- Seed chuyển sang .NET (`QTKD.DbTool seed`). Fixture xuất nguyên từ `seed-data.ts` sang `demo-seed.json`, cùng ID, cùng thứ tự chèn, cùng quy tắc không ghi đè. Các kiểm tra của `validate-seed.ts` được port sang `DemoSeedValidator`.
- Code hợp đồng/phê duyệt vẫn dùng SQL thô, không đổi trong lượt này. Chưa áp `adopt`/`migrate` lên Supabase dùng chung.

## Bỏ Prisma, gộp entity, repository chỉ dùng EF Core (18/11/2026)

- Bảng `_prisma_migrations` đã xóa (migration `20261118000100_DropPrismaHistory`); 9 migration đầu đổi tên `*_Baseline*`, lịch sử EF trên Supabase đã đổi tên tương ứng. Lệnh `adopt` bị gỡ.
- Entity và enum của schema nằm ở `QTKD.Domain/Entities`, `QTKD.Domain/Enums`; một enum `ActiveStatus` cho cả khu vực và khách hàng.
- Repository không còn SQL thô. Khóa dòng giữ nguyên ngữ nghĩa qua `RowLocks.ForUpdate/ForShare`; chuỗi khu vực cha (trước là CTE đệ quy) được đọc rồi khóa bằng một câu theo thứ tự `area_id` và đọc lại để bảo đảm không đổi.
- Đổi tên khóa/cột/constraint theo quy ước `<bảng>_id` (migration `20261118063942_RenameKeysToConvention`, xem DB/README.md). `source-columns.json` dùng tên mới; bảng lịch sử EF là `ef_migrations_history`.

## Bảng giá SYS-PRC-01…13 (19/11/2026)

Migration `20261119000100_PriceListStates` (không transaction, thêm giá trị enum) và `20261119000200_PriceListLifecycle`. Bảng giá dùng đúng tên/guard của hợp đồng thay vì dựng cơ chế riêng.

- `price_list` thêm `price_list_code` (`BG-######`), `owner_id`, `created_at/updated_at`, `version` (phiên bản nội dung, như `contract.version`; trigger tăng khi nội dung đổi), `version_no` (số phiên bản trong chuỗi; đổi tên từ `version` cũ), `parent_price_list_id`, `adjustment_reason`, `appendix_contract_id`, `cancelled_*`, `approved_at`, `applied_at/applied_from/applied_to`. Chỉ lưu bản cha; bản thay thế suy ra từ bản con còn sống (unique từng phần `price_list_parent_price_list_id_key`).
- `price_list_status` thêm `Submitted, UnderReview, RevisionRequested, Rejected, Cancelled, Superseded`. Luồng: Draft → Submitted → UnderReview → Approved → Effective → Superseded|Expired; UnderReview → Rejected → Draft (bấm Chỉnh sửa) hoặc → RevisionRequested → Submitted; rút `Submitted → Draft` (không rút được khi đã UnderReview); hủy từ Draft/RevisionRequested. Trigger `guard_price_list_content` chặn chuyển trạng thái sai và sửa nội dung ngoài Draft/RevisionRequested.
- `price_list_line`: `area_id` nullable, `contract_item_id` (dịch vụ/khu vực phải thuộc hợp đồng), `tax_rate`, và `contract_id/is_open/applied_from/applied_to` do trigger đồng bộ từ bảng giá. `price_list_line_open_key` chặn hai bảng giá chưa duyệt trên cùng (hợp đồng, dịch vụ, khu vực); trigger `guard_price_line_overlap` chặn hai khoảng áp dụng chồng nhau (khóa advisory theo hợp đồng; cập nhật bản cũ thu ngắn `applied_to` trước khi kích hoạt bản mới). Không dùng `EXCLUDE` vì cần extension `btree_gist`. Dòng của bảng giá đã quyết định bị khóa; chỉ seed/import đặt `SET LOCAL qtkd.history_import = 'on'` mới chèn được dòng vào bảng giá Effective.
- Duyệt dùng `approval_round/step` như hợp đồng: `approval_round.price_list_id` (`document_record_type` thêm `PriceList`, `round_one_running_price_list`), `approval_round.end_reason` (`RequesterWithdrawal`, `ContractCancelled`…), `approval_step.assigned_by`. Quyền mới `prices.view`, `prices.create`.
- `signing_mail` đổi thành `mail_outbox` dùng chung (`record_type` + `contract_id`/`payment_statement_id`/`price_list_id`, `purpose`, `channel`, `content_version`, `payload`…). Nhật ký gửi chính thức: unique `mail_outbox_price_list_official_key (price_list_id, content_version, party)` khi `state='Sent'`. `SigningRepository.DueMailAsync` chỉ lấy `purpose='SigningInvitation'`; chưa có worker gửi cho `PriceList*`. `contract_delivery` giữ nguyên, chưa gộp.
- `customer_response` (append-only): xác nhận của khách kèm tài liệu bắt buộc; còn hiệu lực khi bản mới nhất là `Agreed` và `version` khớp `price_list.version`.
- `customer_response` dùng chung cho cả số liệu bảng thanh toán: đúng một trong `price_list_id`+`version` hoặc `payment_statement_id` (`customer_response_one_target`). Mỗi lần gửi số liệu là một dòng `mail_outbox` (`purpose='PaymentFigures'`, kênh `Email` hoặc `ExportFile`); phản hồi còn hiệu lực khi xảy ra sau `reconciliation.price_confirmed_at` hiện tại.
- Khác spec cần cập nhật: PRC-01 A1/PRC-07/PRC-08 coi bản Bị từ chối "sửa tại chỗ" — DB buộc về Draft trước; PRC-10 mốc rút là "chưa tiếp nhận rà soát".
