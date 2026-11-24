# Trang làm việc Nhân viên Khai thác: các điểm chưa có hoặc khác Figma

Ghi ngày 24/11/2026, sau khi dựng trang theo Figma (frame `UC07 · 03`). Khi đã chốt, nêu mã mục (K1, K2…) để yêu cầu bổ sung.

## Chưa có hoặc khác Figma

| Mã | Điểm | Hiện trạng | Việc cần làm sau này |
|---|---|---|---|
| K1 | Yêu cầu chốt sản lượng (hợp đồng hủy ngang hoặc chấm dứt) | DB chưa có bảng hay trạng thái cho việc chốt sản lượng; thiếu thẻ "Yêu cầu chốt", chip "Hợp đồng (yêu cầu chốt)" và dòng hợp đồng trong hàng đợi | Thêm nguồn dữ liệu rồi bổ sung loại hồ sơ `Contract` vào `OperationsDashboardRepository` và chip trong `OperationsStaffWorkspace.tsx` |
| K2 | Bảng thanh toán chờ Khai thác xác nhận sản lượng | `payment_statement` chỉ có trạng thái `Issued`, chưa có luồng Khai thác xác nhận hay Kế toán sửa sản lượng; thiếu thẻ "Chờ xác nhận SL", chip "Bảng thanh toán", dòng "Xác nhận sản lượng / Xác nhận lại" và dòng chờ "Sai lệch SL" | Thêm trạng thái và dữ liệu xác nhận sản lượng cho bảng thanh toán, rồi nối vào dashboard |
| K3 | Trạng thái kỳ sản lượng | DB chỉ có `Draft`, `Confirmed`, `Locked`; chưa có "đã đối soát", "đã mở khóa theo đề nghị", "đề nghị mở khóa". Dùng nhãn có sẵn của module sản lượng: Chưa khóa, Chờ xem xét, Đã khóa (Figma: Mở, Đã đối soát, Đã khóa kỳ) | Chốt bộ nhãn khi module đề nghị mở khóa có dữ liệu |
| K4 | Kỳ sản lượng theo khu vực | Kỳ gắn với hợp đồng và tháng, không gắn với khu vực. Dòng hàng đợi hiển thị "T11/2026 · HD-xxxxxx" kèm các khu vực của kỳ; Figma hiển thị "T11/2026 · Bến 1" | Chốt cách đặt tên dòng kỳ |
| K5 | Việc "Ghi nhận sản lượng" | Spec A3 có "kỳ mở chưa có dữ liệu hoặc còn dữ liệu khu vực chờ tiếp nhận"; chưa suy ra được từ DB. Hiện có 3 việc kỳ sản lượng: Xử lý (có bản ghi ngoại lệ), Tổng hợp (kỳ đã qua tháng), Hoàn thiện (Trưởng phòng yêu cầu) | Xác định cách tính khu vực chờ tiếp nhận rồi thêm dòng |
| K6 | "Chờ từ" của khu vực thiếu thông tin | Khu vực không có mốc cập nhật nên dùng ngày bắt đầu phân công | Thêm mốc thời gian nếu cần số ngày chờ thật |
| K7 | Số đếm "Thiếu thông tin" | Đếm theo khu vực được phân công, nhưng thẻ mở danh sách khu vực toàn hệ thống (`?status=all&missing=info`), nên số dòng có thể nhiều hơn | Thêm bộ lọc "khu vực của tôi" cho danh sách khu vực |
| K8 | Kỳ của hợp đồng đã hủy | Kỳ `Draft` của hợp đồng đã hủy (ví dụ `HD-000048`) vẫn hiện trong hàng đợi | Chốt có loại kỳ của hợp đồng đã hủy không |
| K9 | Banner "Đăng nhập thành công" và huy hiệu số trên thanh bên ("Xác nhận sản lượng thanh toán") | Chưa có (trùng C5 của dashboard Nhân viên Kinh doanh) | Làm banner; huy hiệu cần K2 |
| K10 | Trưởng phòng Khai thác | Vẫn dùng trang cũ, chưa dựng theo Figma `UC07 · 04` | Làm tiếp theo ảnh |

## Chưa kiểm chứng trên màn hình

- Giao diện chưa được mở để so với ảnh Figma; mới kiểm tra bằng kiểu TypeScript, test đơn vị và chạy trực tiếp các câu SQL trên DB thật.
- Dữ liệu seed chưa có kỳ ở trạng thái Chờ xem xét, khu vực thiếu thông tin trong phạm vi `demo.operations`, hay khu vực tạm ngưng có hợp đồng đang hiệu lực, nên khối "Đang chờ người khác" đang trống và các dòng đó chỉ được test bằng dữ liệu giả.

## Đã làm, để đối chiếu

- API: `GET /api/v1/dashboard/operations-staff` (`DashboardController`, `OperationsStaffDashboardService`, `OperationsDashboardRepository`), quyền `areas.view`. Không đổi schema DB.
- FE: `frontend/src/features/dashboard/components/OperationsStaffWorkspace.tsx`; hàng đợi dùng chung ở `WorkQueue.tsx`, kiểu dùng chung ở `types/workQueue.ts`.
- Khối "Khu vực cập nhật gần đây" và "Sơ đồ phân cấp mặt bằng" dùng dữ liệu có sẵn của API `areas/dashboard`.
- Test: `backend/tests/QTKD.UnitTests/Dashboard/OperationsStaffDashboardServiceTests.cs`.
- Đổi tên các kiểu dùng chung giữa các vai trò từ `Sales*` sang `Work*` (DTO hàng đợi, hằng và kiểu FE); trường `Customer` của dòng việc thành `Subject` vì khu vực và kỳ sản lượng không có khách hàng.
