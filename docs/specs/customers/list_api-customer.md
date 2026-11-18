# API Khách hàng

Thiết kế cập nhật ngày 09/11/2026 theo yêu cầu gộp storage và bỏ cấp quyền cá nhân, đã ghép main `c53b92c`. Tiền tố `/api/v1`. Runtime theo Controller → Application service → Repository EF Core → QtkdDbContext. API không tự migrate.

| Method | Endpoint | UC / hành vi |
|---|---|---|
| GET | `/customers?keyword&status&sort&page&size` | CUS-05: chỉ trả/đếm khách trong phòng; mặc định Active, trang 1, 8 dòng; size 8/20/50 |
| GET | `/customers/form-options` | CUS-01/02: danh mục tạm Sprint 1 |
| GET | `/customers/{code}` | CUS-06: thông tin, lịch sử, quyết định; ngoài phạm vi trả 404 |
| POST | `/customers` | CUS-01: `{draft}`; mã, chủ hồ sơ, trạng thái do server gán; MST duy nhất kể cả Suspended |
| PATCH | `/customers/{code}` | CUS-02: `{baseVersion,draft,reason}`; trường hệ thống/MST chỉ đọc; nhân viên chỉ sửa khách phụ trách |
| GET | `/customers/{code}/status-permissions` | CUS-03/04: quyền theo vai trò hiện tại và phạm vi; nhân viên nhận cả hai false |
| GET | `/customers/suspension-reason-groups` | CUS-03: nhóm lý do hợp lệ |
| GET | `/customers/{code}/suspension-review` | CUS-03: ảnh hưởng, nguồn thiếu, reviewToken và bộ phận nhận thông báo |
| POST | `/customers/{code}/suspend` | CUS-03: `{baseVersion,reasonGroup,reason,evidence,plan,coordinationNote,reviewToken}` |
| GET | `/customers/{code}/reactivation-context` | CUS-04: quyết định tạm ngưng và điều kiện đã xác minh; nguồn thiếu không cho xác nhận |
| POST | `/customers/{code}/reactivate` | CUS-04: `{baseVersion,reason,evidence,exception?}` |
| GET | `/customers/{code}/records/{group}` | CUS-06: quyền nhóm được kiểm tra trước; contracts/priceLists/payments chưa tích hợp đầy đủ trả SOURCE_UNAVAILABLE |

Các API `/customers/delegations...` và trang `/khach-hang/uy-quyen` đã bị bỏ; không giữ endpoint cấp/thu hồi chạy ngầm. SYS-CUS-03/04 chỉ dành cho Trưởng phòng Kinh doanh có `customers.view` và `customers.change-status`, trong phạm vi phòng. Service kiểm tra lại quyền sau xác minh và trước ghi/replay. Quyền vai trò chung không cho nhân viên bỏ qua điều kiện vai trò này.

## Lỗi và chống gửi lặp

Dùng BusinessException/middleware chung, trả `{code,...details}`. Trùng MST trả 409 DUPLICATE_TAX_CODE với `existing` ở cấp ngoài cùng, chỉ chứa tham chiếu tối thiểu nếu thuộc phạm vi. Xung đột sửa trả 409 CONFLICT với `latest`; nguồn thiếu trả REVIEW_INCOMPLETE với `sources`. FE không fallback sang prototype khi API lỗi.

Tạo/sửa/tạm ngưng/kích hoạt lại yêu cầu JWT, CSRF và Idempotency-Key. Dùng chung `idempotency_request`, tên thao tác `customer:create`, `customer:update`, `customer:suspend`, `customer:reactivate`. Response lưu nội bộ `{customerId,result}` để kiểm tra đúng hồ sơ; API vẫn trả DTO hiện có. Replay phải qua kiểm tra phiên/quyền/phạm vi hiện tại. Cùng key khác nội dung/hồ sơ trả IDEMPOTENCY_KEY_REUSED.

## Transaction, audit và Notifications

Trạng thái/hồ sơ, quyết định, audit, notification.Pending và receipt ghi trong cùng transaction. Không ghi được yêu cầu bắt buộc thì rollback. Sau commit, worker chung công bố notification; lỗi công bố giữ hàng Pending/Failed để thử lại, không rollback khách (SYS-CUS-03/04 A9).

Không có outbox riêng hoặc outbox mới thay tên. `notification.source_event_key` nullable dùng khóa `customer:decision:<decision_id>`; unique(source_event_key,recipient_id) với key khác NULL chống trùng. Legacy thông báo giữ NULL, nội dung/trạng thái/đã đọc không đổi.

Mặc định thông báo cho Kinh doanh và bộ phận liên quan xác định từ rà soát/lý do. Có thể cấu hình server `Customers:SuspensionNotifications:Departments` và `Customers:ReactivationNotifications:Departments` bằng Kinh doanh/Khai thác/Kế toán/Pháp chế. Người nhận là tài khoản Active. Không có cấu hình bổ sung vẫn có người nhận Kinh doanh; không dùng A9 để bỏ thông báo.

Định tuyến sai hoặc bộ phận bắt buộc không có người nhận làm chưa ghi được notification: trả 503 NOTIFICATION_CONFIGURATION_INVALID / NOTIFICATION_RECIPIENTS_UNAVAILABLE và rollback trước commit; FE giữ dữ liệu và báo kiểm tra thiết lập. Không tạo notification vô chủ hoặc cơ chế chờ người nhận xuất hiện trong tương lai. Đây khác với lỗi công bố sau commit.

Thông báo chỉ chứa mã khách và hành động; không gửi lý do/công nợ/căn cứ. Inbox vẫn giới hạn người nhận; mở hồ sơ phải kiểm tra lại quyền hiện tại. Audit giữ actor, thời điểm, IP, trạng thái và snapshot trước/sau; đọc tương thích lịch sử cũ, không sửa audit append-only.

## Nguồn thật và migration

Khách không phải có khu vực/hợp đồng mới được tạm ngưng. Rà soát đầy đủ và không có hồ sơ là ca hợp lệ; chưa xác minh được không được coi là 0. Nguồn công việc/dịch vụ và xác nhận kích hoạt lại thật còn thiếu; API thật tiếp tục chặn REVIEW_INCOMPLETE theo spec. Tệp chỉ có tên/kích thước không phải bằng chứng đã lưu (EVIDENCE_UNAVAILABLE). Test source kiểm soát chỉ nằm trong project test, không có cờ bỏ xác minh trong ứng dụng.

Migration EF mới `20261108152946_CustomerStorageConsolidation` gộp profile vào customer, chuyển receipts sang bảng chung, chuyển queue sang notification, lưu lịch sử quyền/queue vào audit rồi bỏ 4 bảng phụ. Giữ version/trạng thái/MST/mã và metadata không rõ; gặp xung đột receipt hoặc queue cũ chưa chuyển được thì rollback, không mất dữ liệu. Phải dừng API cũ khi áp migration; không chạy binary mới lên schema cũ. Theo yêu cầu ngày 09/11/2026, Supabase đã áp migration này cùng `20261107074126_CustomerAreaEnumAlignment`, hiện 16 applied / 0 pending. Đã đối chiếu hash dữ liệu trước/sau và chạy lại API mới với env Supabase hiện có.

Xem [thiết kế và kiểm thử](../../testing/test-cases/customer-storage-consolidation.md).
