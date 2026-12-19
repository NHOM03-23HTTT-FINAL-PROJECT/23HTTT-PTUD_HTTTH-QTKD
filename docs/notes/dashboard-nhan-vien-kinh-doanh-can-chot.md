# Trang làm việc Nhân viên Kinh doanh: các điểm cần chốt

Ghi ngày 23/11/2026, sau khi dựng lại trang theo Figma (frame `UC07 · 01`). Khi đã chốt, nêu mã mục (C1, C2…) để yêu cầu sửa.

## Cần chốt

| Mã | Điểm cần chốt | Hiện trạng | Lựa chọn |
|---|---|---|---|
| C1 | Ngưỡng "sắp hết hạn" | Cố định 30 ngày: `ExpiryHorizonDays` trong `SalesDashboardService.cs` và bộ lọc `expiring` trong `ContractManagementQueries.cs` | Giữ nguyên, hoặc thêm bảng cấu hình công ty để đổi không cần sửa code |
| C2 | Thanh bên của Nhân viên Kinh doanh | Chưa có mục "Hợp đồng sắp hết hạn" và các huy hiệu số như Figma. Liên kết này chỉ nằm ở khối truy cập nhanh | Thêm mục và huy hiệu (cần API đếm hoặc tái dùng số của API dashboard), hoặc giữ nguyên |
| C3 | Các vai trò còn lại | Chỉ Nhân viên Kinh doanh nối dữ liệu thật theo Figma mới | Làm tiếp theo thứ tự nào: Trưởng phòng Kinh doanh, Khai thác, Kế toán, Pháp chế, Ban Giám đốc, Quản trị |
| C4 | Loại hồ sơ chưa có dữ liệu | Chưa có "Đề xuất gia hạn" (US-CTR-26, sprint 3), "Thỏa thuận hủy", "Biên bản chấm dứt". Nút ở hợp đồng sắp hết hạn là "Lập phụ lục gia hạn" | Chờ các module này, hoặc chốt tạm hành vi nút |
| C5 | Banner "Đăng nhập thành công" | Vẫn là toast hiện có (`LoginPage.tsx`), chưa làm banner kèm "Lần đăng nhập trước" như Figma | Giữ toast, hoặc làm banner trên trang làm việc |
| C6 | Thứ tự ưu tiên khi nhiều hồ sơ "Đã duyệt chờ ghi nhận ký kết" | Bậc 3 nên hàng đợi (tối đa 8 dòng) bị các dòng này chiếm hết vì seed có nhiều | Giữ thứ tự theo đặc tả, hoặc hạ bậc, hoặc nhóm các dòng ký kết lại |
| C7 | Dữ liệu seed | Không có hợp đồng nào sắp hết hạn trong 30 ngày, nên thẻ "Sắp hết hạn" đang bằng 0 | Có thêm hồ sơ mẫu sắp hết hạn vào seed không (cần bạn đồng ý vì DB dùng chung) |

## Chưa kiểm chứng

- Danh sách mở từ thẻ "Sắp hết hạn" (`/hop-dong?status=expiring`) mới thử khi chưa có hồ sơ nào sắp hết hạn. Logic của API dashboard đã thử bằng cách nới ngưỡng, nhưng bộ lọc `expiring` của danh sách hợp đồng thì chưa thử với dữ liệu thực.
- Chưa chụp lại màn hình sau lần chỉnh nhãn gợi ý của các thẻ KPI.

## Đã làm, để đối chiếu

- API: `GET /api/v1/dashboard/sales-staff` (Controller `DashboardController`, service `SalesDashboardService`, repository `SalesDashboardRepository`). Không đổi schema DB.
- FE: `frontend/src/features/dashboard/components/SalesStaffWorkspace.tsx`, `api/salesDashboardApi.ts`, CSS thêm ở `DashboardCards.css`.
- Test: `backend/tests/QTKD.UnitTests/Dashboard/SalesDashboardServiceTests.cs`.
- Thêm bộ lọc `expiring` cho danh sách hợp đồng (BE và FE).
