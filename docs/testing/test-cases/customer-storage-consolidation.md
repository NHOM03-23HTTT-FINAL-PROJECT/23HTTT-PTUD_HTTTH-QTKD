# Customer: gộp storage và bỏ ủy quyền cá nhân — cập nhật 09/11/2026

Phạm vi theo yêu cầu: SYS-CUS-01…06 và các điểm tích hợp cần thiết của Audit/Notifications. Đã ghép main `c53b92c` vào `cus-flow` không xung đột, chạy lại kiểm tra, áp hai migration còn chờ lên Supabase theo yêu cầu ngày 09/11 và khởi động API mới. Hiện Supabase có 16 applied / 0 pending, 32 bảng ứng dụng. Chi tiết lượt triển khai thật ở cuối báo cáo; các đoạn môi trường ngày 08/11 bên dưới được giữ làm lịch sử kiểm thử.

## Thay đổi cuối cùng

| Trước | Sau |
|---|---|
| customer_profile_data | Gộp service_groups, created_at, created_by, updated_at vào customer; updated_at cũ đặt tên profile_updated_at |
| customer_operation | Dùng idempotency_request chung; namespace customer:create/update/suspend/reactivate; envelope nội bộ giữ customerId và kết quả cũ |
| customer_status_delegation | Bỏ UI, route, API, DTO/service, repository và model cấp/thu hồi cá nhân; lịch sử cũ lưu trong audit |
| customer_status_outbox | Dùng notification.Pending cùng transaction; bỏ bảng/interface/repository/DI outbox, không tạo outbox thay tên |
| notification | Thêm source_event_key nullable và unique(source_event_key,recipient_id) khi key khác NULL; các phân hệ cũ vẫn được để NULL |

Chỉ Trưởng phòng Kinh doanh có customers.view và customers.change-status được đổi trạng thái trong phạm vi phòng. Nhân viên không có quyền trực tiếp, kể cả khách họ phụ trách; cấp permission vai trò cho vai trò khác không vượt qua kiểm tra SalesManager. Kiểm tra lại quyền sau xác minh và trước replay/ghi. Tạo/sửa/xem khách của nhân viên giữ quy tắc hiện có.

Backend giữ Controller → Application service → Repository EF Core; dùng BusinessException chung. UI giữ bố cục main, bỏ quản lý ủy quyền; bổ sung thông báo rõ cho lịch sử thông tin cũ chưa được ghi nhận, không dựng lịch sử tạo giả.

## Migration EF Core

`20261108152946_CustomerStorageConsolidation`, gồm Designer/snapshot và SQL embedded. Đây là migration mới, không sửa các migration đã áp trước đó.

1. Thêm cột profile vào customer; copy dữ liệu cũ mà không tăng version hay đổi mã/MST/trạng thái/người phụ trách. Giữ mô tả dịch vụ cũ; metadata tạo chưa biết vẫn NULL.
2. Copy receipt sang idempotency_request, giữ fingerprint, customerId, response và ngày ghi; không đụng receipt hợp đồng. Xung đột namespace có nội dung khác làm rollback toàn bộ nâng cấp.
3. Chuyển queue Pending/Failed cũ có người nhận hợp lệ thành notification.Pending, chống trùng người nhận. Queue Sent đã chuyển trước đó không gửi lại; thông báo cũ giữ nguyên trạng thái/đã đọc và source_event_key NULL.
4. Lưu nguyên bản queue/quyền cá nhân cũ trong audit bằng sự kiện migration có actor NULL, phân biệt PreviouslyTransferred/Queued/NoApplicableRouting. Không sửa audit cũ hoặc tạo quyết định nghiệp vụ giả.
5. Chỉ sau khi chuyển dữ liệu thành công mới drop 4 bảng phụ. Queue cũ bị lỗi định tuyến/chưa có người nhận làm migration dừng để đối chiếu, không bị bỏ qua. Down bị chặn để bảo vệ lịch sử; thay đổi tiếp bằng migration tiến đã review.

Schema sau gộp có **32 bảng ứng dụng**; riêng customer chỉ còn customer và customer_status_decision. Model ↔ SQL parity: 307 cột, 103 khóa/FK, 130 index, 3 sequence, 20 enum. EF kiểm tra không còn pending model changes.

## Thông báo và nguyên tử dữ liệu

Ghi hồ sơ/trạng thái, quyết định, audit, notification.Pending và receipt trong một transaction. Không ghi được dữ liệu bắt buộc thì rollback; sau commit, lỗi công bố thông báo giữ nguyên trạng thái khách và chính bản ghi Pending/Failed để worker chung thử lại (SYS-CUS-03/04 A9).

Người nhận được xác định ngay từ tài khoản Active của bộ phận; mặc định Kinh doanh và bộ phận liên quan từ rà soát/lý do, có thể cấu hình server. Không dùng A9 để bỏ qua thông báo khi không cấu hình bổ sung.

Định tuyến sai/thiếu người nhận hợp lệ là lỗi chưa ghi được yêu cầu trước commit: trả 503, không lưu một phần quyết định, FE giữ lý do/kết quả rà soát và cho thử lại sau khi thiết lập được sửa. Không tạo bản ghi notification vô chủ hoặc cơ chế chờ người nhận xuất hiện về sau. Đây là cách xử lý lỗi cấu hình/lưu dữ liệu, không phải một điều kiện công nợ/vận hành mới.

Thông báo chỉ chứa mã khách/hành động; không đưa công nợ/căn cứ/lý do vào hộp thư của cả phòng. Khi mở, FE/API kiểm tra lại quyền hiện tại; người khác không đọc/đánh dấu thông báo của người nhận.

## Các lượt kiểm tra thực chạy

| Bộ kiểm tra | Kết quả |
|---|---|
| Build backend và frontend | PASS; còn cảnh báo có sẵn/bundle lớn |
| Toàn bộ unit backend | **111/111 PASS**, gồm **27 customer** |
| Customer/API/DB + middleware + Audit/Notifications | **47/47 PASS**, không skip |
| Toàn bộ frontend tests | **39/39 PASS** |
| HTTP business script, đối chiếu SQL | PASS |
| UI với API và nguồn rà soát hiện có | **23/23 PASS** |
| UI hai chiều với test-only source qua WebApplicationFactory/Kestrel | **7/7 kiểm tra PASS**, nằm trong 1 test wrapper ở bộ 47 |
| DB catalog/schema parity/DbTool | PASS: DB mới, seed lặp, nâng cấp baseline, nâng cấp customer có dữ liệu, rollback và adopt |
| Hồi quy hợp đồng dùng chung storage | **28 kiểm tra PASS**, không sửa nghiệp vụ hợp đồng |
| Computer use | Mở danh sách và lịch sử KH-000091; không còn nút ủy quyền, có hai quyết định và trạng thái Hoạt động |

Không cộng toàn bảng thành tổng vì có trùng bộ và wrapper. Bộ 47 gồm 14 test PostgreSQL/API (bao gồm wrapper UI), 6 customer SQLite, 4 middleware lỗi, 15 tooling/model, 5 notification delivery và 3 audit repository.

## Ca quan trọng đã chạy

- Tạo/sửa/validation/MST duy nhất kể cả Suspended; liên kết hồ sơ trùng chỉ xuất hiện trong phạm vi; trường hệ thống không sửa được.
- Quyền xem trong phòng, quyền sửa theo người phụ trách, ngoài phòng 404; nhân viên bị chặn cả hai thao tác trạng thái; API cấp quyền cũ bị gỡ.
- Rà soát đủ và không có hợp đồng/khu vực vẫn tạm ngưng được; nguồn chưa đầy đủ bị chặn; phương án/căn cứ và token thay đổi được kiểm tra lại.
- Hai yêu cầu đồng thời, retry cùng key, khác payload/hồ sơ, phiên bản cũ; nguồn xác minh chậm và quyền bị thu hồi; replay không bỏ qua quyền.
- Lỗi ghi notification làm rollback cả trạng thái/quyết định/audit/receipt; sửa thiết lập rồi gửi lại thành công. Lỗi công bố sau commit không rollback khách, retry không tạo thông báo mới.
- Migration giữ profile/version/receipt cũ; namespace không đụng hợp đồng; xung đột hoặc queue cũ lỗi làm rollback cả DDL; trigger version vẫn bật sau rollback. Notification Sent/đã đọc không bị gửi lại/reset.
- UI giữ form khi rời trang/lỗi/mất phản hồi, đối chiếu xung đột nhiều phiên, bố cục hẹp, khách Active được chọn cho hợp đồng; không fallback mock khi API lỗi.
- UI hai chiều trên hồ sơ **KH-000112** trong lượt kiểm tra cuối (bộ 47 trước đó dùng KH-000091): nhân viên bị chặn; lỗi ghi thông báo không đổi khách hoặc mất form; Trưởng phòng retry tạm ngưng rồi kích hoạt lại; SQL có hai quyết định, hai receipt, audit và thông báo không trùng; nhân viên mở thông báo và xem khách theo quyền.

## Những vấn đề tìm được khi kiểm thử

- Test Prisma chọn nhầm SQL EF có tên 12 chữ số: lấy danh sách baseline từ migration Prisma khai báo, giữ guard adopt đúng.
- Test hợp đồng chỉ dựng DDL cũ nên thiếu source_event_key: cập nhật bootstrap test dùng đầy đủ SQL schema; 28 ca đạt. Không sửa controller/service hợp đồng.
- Test CORS của host kiểm soát cần nạp origin test lúc bootstrap; chỉnh riêng harness, không đổi CORS ứng dụng thật.
- Font Google bên ngoài làm một lần chụp ảnh timeout: chặn font ngoài trong harness UI có nguồn kiểm soát để dùng font dự phòng, không thay phản hồi API hoặc dữ liệu nghiệp vụ.
- Import IS_MOCK_AUTH không còn dùng sau khi bỏ nút cấp quyền: đã bỏ; frontend build đạt.
- Hồ sơ legacy chưa có lịch sử tạo/sửa từng hiển thị thẻ trống: thêm thông báo rõ, vẫn giữ lịch sử trạng thái riêng.

## Giới hạn và môi trường kiểm thử ngày 08/11

Nguồn công việc Khai thác/dịch vụ chưa tính phí và xác nhận kích hoạt lại thật còn thiếu; REVIEW_INCOMPLETE vẫn chặn ở runtime đúng spec. Các ca thành công kiểm chứng bằng test-only source, không đăng ký nguồn này trong ứng dụng, không có cờ production bỏ xác minh. Tệp căn cứ và một số nhóm hồ sơ liên quan giữ phụ thuộc hiện có. Chưa tuyên bố hai UC trạng thái đã nghiệm thu với nguồn thật trên Supabase.

Dashboard đầu vào vẫn có số liệu prototype của main (quan sát số 48); ngoài phạm vi các UC customer, không dùng số đó để đối chiếu DB và không sửa dashboard trong lượt này.

Chỉ DB qtkdtest dùng một lần tại loopback 55441 được migrate/seed. API/UI thử 7157/5174; host UI nguồn kiểm soát 7158/5175. Computer use dùng 127.0.0.1 để tách cookie với localhost của ứng dụng chính. Không nạp env Supabase vào script thử. API chính được giữ bằng binary trước migration vì schema Supabase chưa nâng cấp; binary mới phải triển khai sau khi người phụ trách áp migration.

Bằng chứng ngoài Git: workspace cha `.qtkd-tools/customer-consolidation-20261108/`: TRX unit/customer-verified, test-db-final.log, test-business.log, test-ui-real.log, ui-real/api-ui-report.json, ui-controlled-final/status-success-report.json, test-shared-contracts.log, model-consistency.log, ảnh computer use và log build. Các log lần thử trước được giữ để truy nguyên, kết quả cuối là các file đã chỉ định. Trạng thái dọn môi trường được ghi trong cleanup.json.

Đã dọn xong: container DB thử bị xóa; cổng 5174/7157/5175/7158/55441 đều dừng. Còn UI chính 5173 và API 7156, cả UI và health qua proxy trả 200. API chính dùng binary trước migration với env Supabase đã có; worker thông báo tắt riêng ở tiến trình này để không công bố dữ liệu chung trong lượt test. Không thay env trong Git, không commit/push thay đổi mới và không migrate Supabase. Ảnh manual-customer-list.png/manual-status-history.png chứng minh lượt computer use; ảnh status-history-no-fabricated-profile.png trong ui-controlled-final thể hiện thông báo trống đã bổ sung sau đó.

## Triển khai theo yêu cầu ngày 09/11/2026

Đã cập nhật `origin/main` đến `c53b92c` (PR #252 sửa thông báo đăng nhập/lockout), fast-forward vào cus-flow không xung đột. Không sửa phần Identity của main. Build backend/frontend đạt; còn cảnh báo có sẵn. Chạy lại **111/111 unit backend**, **47/47 integration không skip** và **40/40 frontend**. Bộ 47 gồm wrapper thực chạy **7 kiểm tra UI** qua trình duyệt, HTTP, EF và worker trên PostgreSQL dùng một lần cổng 55442. Lần đầu wrapper thiếu đường dẫn package Playwright; đã cấu hình đủ biến môi trường rồi chạy lại toàn bộ bộ 47 đạt, không thay nghiệp vụ để làm test xanh.

Supabase trước nâng cấp có 36 bảng ứng dụng, 14 migration applied / 2 pending. Đọc preflight trong transaction READ ONLY: 11 khách hàng, 2 quyết định, 2 profile, 2 customer_operation, không có delegation/outbox; không có receipt xung đột hoặc định tuyến lỗi. Không seed/reset DB chung.

Đã xác minh đúng PID/binary API cũ trên 7156 và dừng tiến trình đó; chụp lại hash ngay trước nâng cấp, chạy `QTKD.DbTool migrate` áp đúng:

- `20261107074126_CustomerAreaEnumAlignment` (không có DDL/DML).
- `20261108152946_CustomerStorageConsolidation`.

Sau nâng cấp: **16 applied / 0 pending, 32 bảng ứng dụng**. Bốn bảng phụ không còn; đủ 4 cột mới của customer và source_event_key của notification; index chống trùng tồn tại, customer_guard vẫn bật. Đối chiếu hash đạt cho cả 7 nhóm: thông tin/phiên bản khách, quyết định, hợp đồng, profile đã gộp, receipt đã chuyển, notification cũ và audit cũ. Vì Supabase thực không có queue/delegation, lượt này không tạo thông báo hoặc bản ghi archive giả; tình huống chuyển dữ liệu có queue/quyền đã được kiểm thử trên DB riêng trước đó.

Đã khởi động **API binary mới**, không còn dùng bản sao trước migration, với env Supabase có sẵn; không sửa env và không bật nguồn xác minh giả trong runtime. UI chính vẫn 5173, API HTTPS 7156. Smoke qua Vite proxy: UI/health 200; demo.sales.manager và demo.sales đăng nhập 200, danh sách 11 khách/chi tiết/quyền trạng thái 200, đăng xuất 204. Trưởng phòng nhận canSuspend/canReactivate=true; nhân viên nhận cả hai false; GET suspension-review của Trưởng phòng trả 200. Không thực hiện mutation customer trên Supabase trong smoke test. Giới hạn nguồn xác minh thật ở mục trên vẫn còn.

Sơ đồ Drive cùng file ID `1qElS0Va7EAjW06n5Uj8iDx9fy93S9yAk`, trang Physical schema `naIQjI1Utelf0HV46JYw`, đã cập nhật CUSTOMER (21 cột), CUSTOMER_STATUS_DECISION (9), NOTIFICATION (9), thêm bảng dùng chung IDEMPOTENCY_REQUEST (6), đồng bộ kiểu AUDIT_LOG phục vụ lịch sử. Sửa kiểu UUID tại đầu tham chiếu USER_ACCOUNT.user_id và CONTRACT.customer_id, thêm FK created_by và ghi chú storage/khóa chống trùng. Không tạo FK giả từ source_event_key hay idempotency.actor_id. Đọc lại bytes từ Drive khớp SHA256 bản chỉnh; **11 trang khác giữ nguyên từng byte**, các bảng không chồng lấn. Trình xem diagrams.net trong IAB yêu cầu cấp quyền Google Drive riêng; không cấp thêm quyền, cập nhật và xác minh file bằng connector Drive.

DB thử `qtkd-customer-release-20261109` đã xóa sau khi kiểm tra đúng ID/nhãn; cổng 55442/7158/5175 không còn lắng nghe, chỉ giữ app chính 5173/7156. Không tạo DB local làm cấu hình chạy mặc định. Bằng chứng ngoài Git ở workspace cha `.qtkd-tools/customer-release-20261109/`: build-backend.log, build-frontend.log, test-unit.log, test-integration-final.log/TRX, test-frontend.log, ui-controlled/status-success-report.json, supabase-before.json/supabase-after.json, migrate-supabase.log, migration-status-after.log, api-supabase-smoke.json và schema-validation.json. Không commit env, token, mật khẩu hay file dữ liệu DB.
