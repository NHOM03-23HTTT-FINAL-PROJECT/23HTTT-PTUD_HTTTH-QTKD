# Trang làm việc Trưởng phòng Khai thác: các điểm chưa có hoặc khác Figma

Ghi ngày 24/11/2026, sau khi dựng trang theo Figma (frame `UC07 · 04`). Khi đã chốt, nêu mã mục (M1, M2…) để yêu cầu bổ sung.

## Chưa có hoặc khác Figma

| Mã | Điểm | Hiện trạng | Việc cần làm sau này |
|---|---|---|---|
| M1 | Đề nghị mở khóa kỳ sản lượng | DB chưa có bảng hay trạng thái cho đề nghị mở khóa; thiếu thẻ "Đề nghị mở khóa", chip "Đề nghị mở khóa", dòng "Mở khóa" và "Khóa lại", dòng chờ Ban Giám đốc duyệt, mục "Đề nghị mở khóa" ở truy cập nhanh | Thêm nguồn dữ liệu rồi bổ sung vào `OperationsDashboardRepository` |
| M2 | Yêu cầu chốt sản lượng khi hủy ngang hoặc chấm dứt | Chưa có dữ liệu (trùng K1 của Nhân viên Khai thác); thiếu thẻ "Yêu cầu chốt", chip "Hợp đồng (yêu cầu chốt)", dòng giao nhân viên chốt và cột "Yêu cầu chốt" trong bảng khối lượng việc | Thêm nguồn dữ liệu chốt sản lượng |
| M3 | Bảng thanh toán sai lệch sản lượng | Chưa có luồng xác nhận sản lượng (trùng K2); thiếu chip "Bảng thanh toán", dòng chờ Kế toán xử lý và cột "Chờ xác nhận TT" trong bảng khối lượng việc | Thêm trạng thái xác nhận sản lượng cho bảng thanh toán |
| M4 | Thẻ chỉ số | Chỉ có 3 thẻ (Chờ phân công, Chờ khóa kỳ, Khu vực tạm ngưng); thẻ "Chờ phân công" chỉ đếm khu vực chưa có nhân sự, chưa gồm yêu cầu chốt | Thêm 2 thẻ còn lại khi có M1 và M2 |
| M5 | "Chờ từ" của khu vực | Khu vực chưa có nhân sự dùng ngày kết thúc phân công gần nhất, hoặc hôm nay nếu chưa từng được phân công; khu vực tạm ngưng luôn hiện "Hôm nay" vì khu vực không có mốc thời gian đổi trạng thái | Lấy thời điểm chuyển trạng thái từ lịch sử khu vực |
| M6 | Khu vực tạm ngưng | Hàng đợi liệt kê mọi khu vực tạm ngưng; chưa có "quyết định đang chờ" riêng | Chốt khi có luồng quyết định tạm ngưng cascade hoặc chặn |
| M7 | Phân công của dòng kỳ sản lượng | Dòng "Khóa kỳ" hiển thị "Giao cho tôi" và ghi người đã trình ở dòng trạng thái; chưa có khái niệm giao riêng cho Trưởng phòng | Chốt cách hiển thị |
| M8 | Dòng "Đang chờ người khác" | Chỉ có kỳ bị trả về chờ nhân viên hoàn thiện; người xử lý là nhân viên đã trình kỳ đó, chưa phải người được giao hoàn thiện | Xác định người hoàn thiện khi kỳ có người phụ trách riêng |
| M9 | Bảng "Khu vực tạm ngưng" | Dùng dữ liệu của API `areas/dashboard` (cột Khu vực, Lý do, Người chuyển, Thời điểm), khác bố cục cột của Figma (Mã, Tên, Lý do, Người · thời điểm) | Chỉnh cột nếu cần khớp Figma |
| M10 | Thanh bên | Chưa có huy hiệu số cho "Phân công nhân sự khu vực", "Khóa kỳ sản lượng", "Đề nghị mở khóa"; banner "Đăng nhập thành công" vẫn là toast (trùng K9) | Làm banner và huy hiệu |

## Chưa kiểm chứng trên màn hình

- Giao diện chưa được mở để so với ảnh Figma; mới kiểm tra bằng kiểu TypeScript, test đơn vị và chạy trực tiếp các câu SQL trên DB thật (tài khoản `demo.operations.manager`).
- Dữ liệu seed hiện có 14 khu vực chưa có nhân sự và 2 khu vực tạm ngưng, nhưng chưa có kỳ ở trạng thái Chờ xem xét, kỳ bị trả về hay phân công sắp hết hiệu lực; các dòng đó chỉ được test bằng dữ liệu giả.

## Đã làm, để đối chiếu

- API: `GET /api/v1/dashboard/operations-manager` (`DashboardController`, `OperationsManagerDashboardService`, `OperationsDashboardRepository`), quyền `areas.view`. Không đổi schema DB.
- FE: `frontend/src/features/dashboard/components/OperationsManagerWorkspace.tsx`; hàng đợi dùng chung ở `WorkQueue.tsx`.
- Bỏ trang cũ của Trưởng phòng Khai thác trong `OperationsWorkspaces.tsx` và biến tải khu vực `opsLoading` không còn dùng ở `DashboardPage.tsx`.
- Test: `backend/tests/QTKD.UnitTests/Dashboard/OperationsManagerDashboardServiceTests.cs`; lớp giả dùng chung `FakeOperationsRepository.cs` với test của Nhân viên Khai thác.
