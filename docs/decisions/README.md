# Quyết định kỹ thuật

Mỗi quyết định ghi một file `NNNN-ten-quyet-dinh.md` gồm: bối cảnh, phương án, quyết định, ngày chốt, người chốt.

## Xác thực và phân quyền (02/11/2026)

- [0001: một role bắt buộc](0001-identity-single-role.md).
- [0002: Identity Core, nguồn schema và phân quyền](0002-identity-storage-and-permissions.md).
- [0003: JWT, refresh và logout](0003-session-jwt-and-logout.md).

ADR giữ nguyên nội dung lúc chốt. Phần đã thay đổi so với ADR 0001 và 0002: EF Core thay Prisma làm nguồn migration từ 04/11/2026 (xem [DECISIONS.md](../../DB/data-dictionary/DECISIONS.md)); hệ thống hiện có 11 vai trò.

## Sản lượng (OUT)

- [0004 — Điều kiện ghi nhận và bộ lọc sản lượng](0004-output-recording-and-filtering.md) ghi quyết định ngày 27/11/2026 về dịch vụ phát sinh trước khi hợp đồng ký đủ, đề xuất nhập bù và kế hoạch triển khai.
- [0005 — Đối soát sai lệch sau xác nhận sản lượng](0005-output-reconciliation-hold.md) ghi quyết định dùng yêu cầu đối soát trên dòng để chặn trình và khóa kỳ.

## Database

[DB/data-dictionary/DECISIONS.md](../../DB/data-dictionary/DECISIONS.md): kiểu dữ liệu, ràng buộc và cách tổ chức schema.

## Cần chốt

Xem mục "Điểm chưa chốt" trong [context/PROJECT.md](../../context/PROJECT.md).
