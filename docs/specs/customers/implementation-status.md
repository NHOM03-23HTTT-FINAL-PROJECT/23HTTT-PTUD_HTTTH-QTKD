# Trạng thái triển khai khách hàng

Cập nhật ngày 09/11/2026 theo yêu cầu gộp profile/receipt/outbox và bỏ ủy quyền cá nhân. Đã ghép main `c53b92c` gồm hotfix đăng nhập, không xung đột; phạm vi thay đổi chỉ customer và các điểm tích hợp tối thiểu của Notifications/Audit. Supabase đã áp hai migration customer còn chờ, hiện 16 applied / 0 pending và 32 bảng ứng dụng; API mới đang dùng env Supabase hiện có.

## Quy tắc hiện tại

- Nhân viên Kinh doanh xem khách trong phòng, chỉ sửa khách mình phụ trách. Trưởng phòng cần quyền tương ứng và phạm vi phòng.
- SYS-CUS-03/04 chỉ Trưởng phòng Kinh doanh có `customers.change-status` và `customers.view`; kiểm tra lại quyền khi xác nhận/replay. Đã bỏ trang, nút, API, service và model cấp/thu hồi cá nhân.
- Thiếu dữ liệu bắt buộc khác với xác minh đầy đủ không có hồ sơ. Không yêu cầu khách phải có khu vực/hợp đồng. Không tự hủy/khôi phục hợp đồng hoặc nghĩa vụ cũ khi đổi trạng thái.

## Đã triển khai

- Controller → Application service → Repository EF Core; BusinessException và middleware chung. CRUD, MST duy nhất, tìm kiếm/phân trang, phạm vi, audit/lịch sử, version và retry giữ nguyên nghiệp vụ.
- Dữ liệu profile vào customer: service_groups, created_at, created_by, profile_updated_at; giữ mô tả dịch vụ cũ. Không gán metadata tạo giả cho khách cũ. customer_updated_at tiếp tục dùng cho mọi cập nhật; profile_updated_at cho cập nhật thông tin.
- Receipts dùng idempotency_request chung với namespace customer và envelope nội bộ chứa customerId; không trùng thao tác hợp đồng, không bypass quyền khi replay.
- Quyết định đổi trạng thái, audit, notification.Pending và receipt cùng transaction. Worker chung công bố lại hàng đã lưu khi lỗi, không tạo thêm thông báo. source_event_key + recipient_id chống trùng; không thêm outbox thay thế.
- Migration tiến giữ dữ liệu/phiên bản, chặn nâng cấp nếu dữ liệu cũ xung đột hoặc định tuyến chưa chuyển được, lưu lịch sử quyền/queue thành audit migration có actor NULL. Không sửa các migration đã áp. Ngày 09/11 đã dừng API cũ, áp lên Supabase, đối chiếu hash dữ liệu trước/sau đạt rồi khởi động binary mới.
- UI giữ bố cục main, bỏ quản lý ủy quyền, giữ cảnh báo rời form và xử lý xung đột/mất phản hồi. Các cảnh báo về thông báo phân biệt lỗi ghi trước commit với lỗi công bố sau commit.

## Còn phụ thuộc

Nguồn công việc Khai thác/dịch vụ chưa tính phí, xác nhận kích hoạt lại có thẩm quyền, tệp căn cứ và một số nhóm hồ sơ chưa tích hợp đầy đủ. Không thay bằng prototype hoặc khai báo của trình duyệt. REVIEW_INCOMPLETE trên nguồn thật vẫn là giới hạn hiện có, không phải yêu cầu khách cần có thêm hồ sơ.

Danh mục nhóm khách/dịch vụ là danh mục tạm Sprint 1. Phân hệ tạo giao dịch mới phải tự kiểm tra khách Active; không tự sửa phần của phân hệ khác trong lượt này.

## Kiểm thử

[Báo cáo mới nhất](../../testing/test-cases/customer-storage-consolidation.md) ghi từng lượt backend/API/DB/UI, ca thành công với nguồn kiểm soát và giới hạn nguồn thật. DB test dùng một lần, không fallback hoặc thay env Supabase của ứng dụng. Hai script HTTP/UI chuẩn dùng API 7157, UI 5174, DB qtkdtest loopback và guard QTKD_CUSTOMER_TEST_DISPOSABLE. Lượt UI thành công dùng WebApplicationFactory/Kestrel 7158, Vite 5175 và nguồn test-only; không đăng ký nguồn đó trong runtime.

Sau khi ghép main ngày 09/11: build backend/frontend đạt; 111 unit backend, 47 integration không skip (gồm 7 kiểm tra UI nguồn kiểm soát), 40 frontend đạt. DB dùng một lần cổng 55442. Sau migration, kiểm tra qua Vite 5173 → API 7156 → Supabase bằng demo.sales.manager/demo.sales: đăng nhập, đọc danh sách 11 khách, chi tiết, quyền trạng thái và đăng xuất đạt; nhân viên nhận cả hai quyền false. Không thực hiện mutation khách trên Supabase trong smoke test.

Trang Physical schema trong sơ đồ Drive đã cập nhật customer/decision và các bảng dùng chung liên quan; đọc lại file khớp nội dung đã lưu, giữ nguyên 11 trang khác. Sơ đồ không phải nguồn chạy migration; EF Core vẫn sở hữu schema.
