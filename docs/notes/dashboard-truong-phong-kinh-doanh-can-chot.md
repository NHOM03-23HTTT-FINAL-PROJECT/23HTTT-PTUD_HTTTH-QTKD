# Trang làm việc Trưởng phòng Kinh doanh: các điểm chưa có hoặc khác Figma

Ghi ngày 24/11/2026, sau khi dựng trang theo Figma (frame `UC07 · 02`). Khi đã chốt, nêu mã mục (T1, T2…) để yêu cầu bổ sung.

## Chưa có hoặc khác Figma

| Mã | Điểm | Hiện trạng | Việc cần làm sau này |
|---|---|---|---|
| T1 | Thỏa thuận hủy, Biên bản chấm dứt | DB chưa có bảng; hàng đợi, chip lọc và khối "Đang chờ người khác" chưa có loại này | Thêm nguồn dữ liệu và một loại hồ sơ mới trong `SalesManagerDashboardRepository`, chip trong `SalesManagerWorkspace.tsx` |
| T2 | Đề xuất gia hạn | Chưa có module (US-CTR-26, sprint 3); hợp đồng sắp hết hạn chỉ hiện dòng "Theo dõi và nhắc nhân viên phụ trách" với nút Xem | Thêm dòng "Đề xuất gia hạn · Chờ quyết định" (nút Xem xét) khi module có dữ liệu |
| T3 | Nhãn "Đề nghị hủy" | Cột Loại hồ sơ và chip dùng hai nhãn khác nhau: "Đề nghị hủy" và "Đề nghị hủy hồ sơ" (Figma dùng "Đề nghị hủy" ở dòng, "Đề nghị hủy hồ sơ" ở chip) | Chốt một nhãn, hoặc cho phép hai nhãn như Figma |
| T4 | Hợp đồng sắp hết hạn "chưa có xử lý kế tiếp" | Spec A2 chỉ liệt kê hợp đồng sắp hết hạn chưa có xử lý kế tiếp; hiện lấy mọi hợp đồng Có hiệu lực sắp hết hạn trong 30 ngày của phòng, kể cả đã có phụ lục gia hạn đang soạn | Loại các hợp đồng đã có phụ lục gia hạn đang xử lý |
| T5 | Bảng giá của phòng sắp hết hạn | Spec A2 có "Hợp đồng, Bảng giá của phòng sắp hết hạn"; hiện chỉ có hợp đồng | Thêm dòng bảng giá Đang áp dụng sắp hết hạn của phòng |
| T6 | Banner "Đăng nhập thành công" kèm "Lần đăng nhập trước" | Vẫn là toast hiện có (trùng mục C5 của dashboard Nhân viên Kinh doanh) | Làm banner trên trang làm việc |
| T7 | Huy hiệu số trên thanh bên (Hồ sơ chờ rà soát, Bảng giá chờ duyệt) | Chưa có | Dùng lại số đếm của API dashboard hoặc thêm API đếm riêng |
| T8 | Hồ sơ Nháp chờ nhân viên hoàn thiện | Spec A2 nêu cả Nháp và Yêu cầu chỉnh sửa; Figma và hiện thực chỉ có Yêu cầu chỉnh sửa của hợp đồng và phụ lục, chưa có bảng giá Yêu cầu chỉnh sửa | Chốt có đưa Nháp và bảng giá bị trả về vào "Đang chờ người khác" không |
| T9 | Hồ sơ "Đã trình" chưa có người rà soát được giao | Seed có `HD-000005` ở trạng thái Đã trình nhưng bước Rà soát kinh doanh chưa gán người, nên không vào hàng đợi của Trưởng phòng nào | Kiểm tra seed hoặc gán người cho bước này khi trình hồ sơ |

## Chưa kiểm chứng trên màn hình

- Giao diện chưa được mở để so với ảnh Figma; mới kiểm tra bằng kiểu TypeScript, test đơn vị và chạy trực tiếp các câu SQL trên DB thật.
- Dữ liệu seed hiện chưa có hợp đồng sắp hết hạn, đề nghị hủy chờ Trưởng phòng hay yêu cầu rút hồ sơ nào, nên các dòng này chỉ được test bằng dữ liệu giả (`SalesManagerDashboardServiceTests`).
- Bộ lọc `later-step` và `expiring` của danh sách hợp đồng (mở từ thẻ và khối trạng thái) chưa thử với dữ liệu thật.

## Đã làm, để đối chiếu

- API: `GET /api/v1/dashboard/sales-manager` (`DashboardController`, `SalesManagerDashboardService`, `SalesManagerDashboardRepository`). Không đổi schema DB.
- FE: `frontend/src/features/dashboard/components/SalesManagerWorkspace.tsx`; phần dùng chung với Nhân viên Kinh doanh ở `WorkQueue.tsx`.
- Test: `backend/tests/QTKD.UnitTests/Dashboard/SalesManagerDashboardServiceTests.cs`.
