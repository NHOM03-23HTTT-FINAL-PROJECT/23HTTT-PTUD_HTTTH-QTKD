# Kiểm thử Customer: BusinessException, audit và thông báo — 08/11/2026

> Báo cáo lịch sử trước yêu cầu gộp storage/bỏ ủy quyền. Thiết kế và kết quả mới nằm ở [Customer storage consolidation](customer-storage-consolidation.md); không dùng nội dung outbox/ủy quyền dưới đây làm mô tả runtime mới.

Phạm vi: SYS-CUS-01…06 hiện có và tích hợp tối thiểu vào Audit/Notifications chung. Nhánh `cus-flow` đã ghép main `0fe35ea` bằng commit `b6524cf`, không conflict. Commit `8a31daf` lưu phần thay CustomerFailure trước khi sửa tiếp. Không push trong lượt này.

## Thay đổi đã kiểm tra

- Bỏ CustomerFailure và bộ bắt lỗi riêng, dùng BusinessException/middleware chung. HTTP status không đổi; `existing`, `latest`, `sources` ở cấp ngoài cùng. FE và test đọc đúng payload, không lộ hồ sơ trùng ngoài phạm vi.
- Audit ghi actor, thời điểm, IP, trạng thái và snapshot trước/sau; giữ transaction với hồ sơ/quyết định/receipt. Đọc tương thích payload lịch sử cũ, không sửa lịch sử append-only. Màn nhật ký của main hiển thị mã khách, nhãn trường và giá trị trước/sau.
- Chuyển outbox customer đã commit vào Notifications chung, khóa hàng PostgreSQL chống chuyển trùng, retry trên cùng thông báo. Không gửi tới tài khoản Disabled; sai bộ phận giữ Failed để xử lý lại. Lỗi công bố sau commit không hoàn tác trạng thái khách.
- Thông báo chỉ có mã khách/hành động. Mở hồ sơ phải kiểm tra lại quyền hiện tại; API không cho người khác đọc/đánh dấu thông báo của người nhận.
- Không thêm migration, dependency hoặc màn hình riêng. Dùng các bảng `audit_log`, `customer_status_outbox`, `notification` đã có; Controller → Application service → EF Core repository được giữ nguyên. Backend thanh toán trên main còn là khung; phần thực thi đối chiếu mẫu dùng chung Audit/Notifications và Contracts, không tuyên bố có mẫu thanh toán hoàn chỉnh.

## Các lượt thực chạy

| Lượt | Kiểm tra | Kết quả cuối |
|---|---|---|
| 1 | Lưu thay đổi, ghép main | Commit trên cus-flow; merge không conflict |
| 2 | Build backend, toàn bộ unit backend | PASS; 107/107 unit, gồm 23 customer |
| 2 | Repository Audit/Notifications, SQLite và lỗi API chung | 16/16 PASS |
| 3 | Customer PostgreSQL 13, customer SQLite 4, lỗi dùng chung 4 | 21/21 PASS, không skip |
| 3 | Chạy riêng unit customer | 23/23 PASS |
| 4 | HTTP business script, đối chiếu trực tiếp SQL | PASS |
| 4 | Build frontend, toàn bộ frontend tests | PASS; 39/39 tests |
| 4 | UI → API thật → PostgreSQL thử riêng | 23/23 PASS, không có lỗi ứng dụng chưa xử lý |
| 4 | Mở trực tiếp nhật ký bằng computer use | Thấy đúng người/IP, tên trước/sau và phiên bản 3 → 4 |

Các bộ có ca trùng nhau, không cộng toàn bảng thành tổng. Riêng customer: 23 unit + 17 integration + 5 frontend + 23 UI = 68 mục tự động; script business/CUA không tính thêm.

DB thử `qtkdtest` ở loopback 55441, API thử 7157, UI thử 5174; cổng khác với ứng dụng Supabase 7156/5173. Chỉ DB dùng một lần được migrate/seed. Không chạy migrate/adopt/seed hoặc ghi dữ liệu test vào Supabase. Nguồn có kiểm soát chỉ thay qua DI trong integration test; ứng dụng chạy UI vẫn dùng nguồn rà soát thật, không bật cờ cho phép bỏ qua.

Kiểm tra Supabase ở chế độ đọc: `connection-check` PASS; EF status có 14 migration đã áp, còn `20261107074126_CustomerAreaEnumAlignment` từ main đang pending. Up/Down của migration này rỗng, chỉ đồng bộ metadata enum. Không tự áp migration đó; lượt sửa BusinessException/audit/notification này không có thay đổi migration so với main.

## Ca nghiệp vụ và API/DB tiêu biểu

| Nhóm | Điều đã xác minh |
|---|---|
| Lỗi nghiệp vụ | Validation 400, thiếu quyền 403, ngoài phạm vi 404, trùng MST/xung đột 409, nguồn thiếu 503; không chuyển thành 200/500 do đổi exception |
| CRUD/phạm vi | MST duy nhất kể cả Suspended; nhân viên xem trong phòng nhưng chỉ sửa khách phụ trách; sửa phiên bản cũ bị chặn; retry tạo không nhân đôi hồ sơ/audit |
| Hai chiều trạng thái | Nguồn kiểm soát: chuyển trạng thái thành công, atomic rollback, đồng thời chỉ một lần, quyền/phiên bản/phiên đăng nhập kiểm tra lại |
| Ủy quyền | Hai hành động độc lập, chỉ khách phụ trách; hết hạn/thu hồi/người nhận không hợp lệ bị chặn; retry không thêm lịch sử thu hồi |
| Audit | Snapshot/trạng thái trước/sau đúng; IP lấy từ request; history DTO đọc được payload cũ và mới; rollback giữ nguyên hồ sơ và lịch sử |
| Thông báo | Hai worker đồng thời/retry không gửi trùng; định tuyến sai không mất hàng; lỗi công bố sau commit giữ Pending, retry công bố đúng các hàng cũ; loại tài khoản Disabled |
| UI hiện có | Tạo/sửa/validation/liên kết MST trùng, giữ form khi lỗi/rời trang, xung đột nhiều phiên, retry mất phản hồi, bảng hẹp, hợp đồng chỉ chọn khách Active |
| UI tích hợp chung | Nhật ký trước/sau; worker đưa thông báo vào hộp thư, mở hồ sơ/đánh dấu đã đọc; đổi chủ hồ sơ sang ngoài phạm vi thì không còn mở được |

Thông báo UI dùng quyết định lịch sử tổng hợp được tạo rõ ràng trong DB thử để chạy worker thực. Ca này kiểm chứng gửi/mở thông báo, không chứng minh nguồn xác minh kích hoạt lại trên Supabase đã hoàn chỉnh.

## Các vấn đề đã phát hiện và xử lý

1. Test API/script business vẫn đọc `detail.existing` sau khi đổi exception: sửa sang root `existing`.
2. Audit customer chỉ có ValueAfter kiểu history: bổ sung trường chuẩn trước/sau và chuyển đổi khi đọc lịch sử cũ.
3. Customer outbox chưa có người tiêu thụ: nối vào worker chung và thêm đường mở Customer từ thông báo.
4. Test SSR bị Leaflet từ route main yêu cầu trình duyệt/CSS: sửa harness test; bản browser vẫn dùng Leaflet thật.
5. Fixture test ủy quyền lấy nhầm quyền của tài khoản từ lượt trước: lọc thêm đúng người nhận và hành động.
6. Ca UI audit chọn nhầm `dialog` trong khi component chung là `alertdialog`; ca thông báo quên đăng nhập tài khoản đối chứng: sửa thiết lập test. Sau đó cả 23 ca UI đạt. Không đổi component chung chỉ để làm test đạt.

Backend build còn 3 cảnh báo có sẵn tại ApiFactory/IdentityApiTests; không có lỗi build. Không chạy lại toàn bộ integration ngoài customer và không kết luận các lỗi lịch sử của phân hệ khác đã được sửa.

## Giới hạn còn lại

Nguồn công việc Khai thác/dịch vụ chưa tính phí và xác nhận kích hoạt lại có thẩm quyền vẫn thiếu. UI/API thật giữ `REVIEW_INCOMPLETE`, không chuyển trạng thái từ kết quả chưa đầy đủ. Thành công hai chiều đã được kiểm thử với nguồn có kiểm soát, chưa đạt nghiệm thu nguồn thật trên Supabase. Tệp căn cứ và các nhóm hồ sơ chưa tích hợp giữ nguyên phụ thuộc.

Không cấu hình bộ phận áp dụng thì không tạo outbox mới. Customer outbox `Sent` là đã chuyển sang hàng đợi chung; chỉ `notification.send_status=Sent` mới công bố trong hộp thư. Gửi thông báo là bước sau commit, không thay điều kiện quyết định nghiệp vụ.

Bằng chứng ngoài Git tại workspace cha: `.qtkd-tools/customer-audit-notification-20261108/`; kết quả cuối gồm `round2-unit_*.trx`, `round2-integration_*.trx`, `round3-verified_*.trx`, `round4-business.log`, `round4-ui-final.log`, `ui-final/api-ui-report.json`, `customer-audit-manual.png`, các ảnh trong `ui-final/` và log build/frontend tests. Log các lần thử trước được giữ để truy nguyên, không phải kết quả cuối.

Sau kiểm thử đã xóa đúng container dùng một lần, dừng cổng 5174/7157/55441 và khôi phục UI/API chính 5173/7156 dùng env Supabase cũ. UI và API qua proxy trả 200; customer không đăng nhập trả 401. Riêng tiến trình API được khôi phục tạm đặt `Notifications:Delivery:Enabled=false` để không công bố thông báo lên DB chung trong lượt này; không sửa env/file cấu hình. Khởi động bình thường vẫn dùng cấu hình của nhóm (mặc định worker bật). `cleanup.json` lưu kết quả xác minh.
