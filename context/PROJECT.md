# Context dự án

Cập nhật ngày 28/12/2026.

## Bối cảnh

Công ty ABC cung cấp dịch vụ logistics, khai thác cảng, vận chuyển, lưu kho, bốc xếp và vận hành thiết bị. Hệ thống quản lý vòng đời khách hàng, khu vực, hợp đồng, bảng giá, sản lượng, thanh toán, phê duyệt và ký điện tử.

Sáu phòng ban trong đề: Kinh doanh, Khai thác, Kế toán, Pháp chế, Ban Giám đốc, Quản trị hệ thống.

## Cách dùng nguồn

| Nguồn | Dùng để |
| --- | --- |
| [docs/specs/](../docs/specs/README.md) | Căn cứ nghiệp vụ hiện hành, 116 use case |
| [Đề bài PDF](../docs/sources/QTKD_DATH%20%281%29.pdf) | Trang 2-3: nghiệp vụ; trang 4-5: quy tắc CTR/PRC/PAY/APR; trang 5-6: ràng buộc kỹ thuật; trang 6: công nghệ |
| [Kế hoạch Excel](../docs/sources/SprintPlan_QTKD.xlsx) | Phân kỳ, phân công, US/AC. Cột trạng thái không phản ánh tiến độ code |
| [STRUCTURE.md](../docs/architecture/STRUCTURE.md) | Kiến trúc và mẫu module |

Yêu cầu trực tiếp của người dùng xác định việc được làm. Hai nguồn khác nhau thì ghi rõ khác biệt, không âm thầm chọn một bên.

## Công nghệ

| Phần | Công nghệ |
| --- | --- |
| Frontend | React, TypeScript, Vite, Tailwind CSS; gọi API bằng `fetch` |
| Backend | .NET 10, ASP.NET Core; bốn tầng Api / Application / Domain / Infrastructure |
| Database | PostgreSQL trên Supabase; EF Core (`QtkdDbContext`) là nguồn migration duy nhất |
| Xác thực | Identity Core, JWT và phiên lưu trong DB; không dùng Supabase Auth |

Mỗi tài khoản có một vai trò; quyền gắn với vai trò và có thể bị thu hồi riêng. Quyết định chi tiết: [docs/decisions/](../docs/decisions/README.md). Cài đặt: [README gốc](../README.md).

## Điểm chưa chốt

- **Git hosting và CI:** PDF trang 6 yêu cầu GitLab; nhóm đang dùng GitHub. Repo chưa có workflow CI.
- **AI Agent sản phẩm (PB-74, TASK-192..194):** cần xác nhận với giảng viên. Bộ agent trong repo là công cụ hỗ trợ phát triển, không phải chức năng của sản phẩm.
- **AC bị rút gọn:** nhiều ô trong Product Backlog dẫn sang file user story. Tra bản lưu ở `docs/archive/user-story/` và đặc tả hiện hành, không tự điền phần thiếu.
