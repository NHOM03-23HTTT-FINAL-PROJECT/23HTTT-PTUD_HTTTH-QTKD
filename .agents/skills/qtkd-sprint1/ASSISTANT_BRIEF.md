# Assistant brief — QTKD (Sprint 1-2)

Brief này dành cho Codex/agent làm việc trong repo QTKD. Nó bổ sung cho
[SKILL.md](SKILL.md) và [AGENTS.md](../../../AGENTS.md); khi mâu thuẫn, `AGENTS.md`
và yêu cầu người dùng trong cuộc trò chuyện được ưu tiên. Tên thư mục skill vẫn là
`qtkd-sprint1` nhưng brief áp dụng cho cả Sprint 1 và Sprint 2.

## Nguồn cần đọc trước khi sửa

1. `AGENTS.md`, `context/PROJECT.md`.
2. `context/SPRINT-1.md` (Sprint 1) và `context/SPRINT-2.md` (Sprint 2: phạm vi,
   phân công, mã task, kịch bản MVP2). Nguồn gốc là
   `docs/sources/SprintPlan_QTKD.xlsx`; workbook mới hơn `SPRINT-1.md` về số liệu
   Sprint 1 (21 US/78 task/267 giờ), nên đối chiếu workbook khi có lệch.
3. `docs/architecture/STRUCTURE.md` (mẫu Controller → Service → Repository).
4. Spec module đang làm, ví dụ `docs/specs/areas/list_api-area.md` và `list_api.md`.
5. `context/BUSINESS-RULES.md` khi đụng hợp đồng, phụ lục, bảng giá, phân quyền,
   workflow, audit.
6. AC chính xác: workbook, `Product Backlog`, và `docs/sources/QTKD_DATH (1).pdf`
   cho quy tắc nền. AC bị rút gọn ("+N AC khác trong file user story") và file user
   story chưa có; không tự điền phần thiếu như yêu cầu đã chốt, hãy nêu khoảng trống.

## Xác định sprint và task

- Sprint 1 (25/10-07/11/2026): nền tảng, khách hàng, khu vực (ARE-01, 02, 04, 12, 13),
  hợp đồng nháp và duyệt 3 cấp.
- Sprint 2 (08/11-21/11/2026): vòng đời hợp đồng sau duyệt, phụ lục, bảng giá,
  người liên hệ, vận hành khu vực (ARE-05..09), sản lượng, Outbox/Notification, job
  theo ngày, quản lý tài khoản, dashboard theo phòng ban.
- Sprint 3 (22/11-05/12/2026): thanh toán, ký điện tử mô phỏng, mở khóa kỳ, hủy
  ngang/chấm dứt/gia hạn, import Excel khu vực, E2E, deploy. Không làm trước.
- Luôn xác định TASK/PB/US trước khi sửa. Mã US khác mã business rule cùng hậu tố
  trong PDF (ví dụ US-ARE-05 là điều chuyển khu vực cha).

## Hiện trạng (đối chiếu lại bằng `git status` / `git diff` trước khi làm)

Nhánh `MX` đang có thay đổi chưa commit, chưa nghiệm thu, nằm chủ yếu trong Sprint 2:

- Khu vực, vận hành (Sprint 2: ARE-05 đổi khu vực cha, ARE-09 phân công nhân sự,
  ARE-06/07 tạm ngưng/kích hoạt): route/điều hướng `Đổi khu vực cha`
  (`/khu-vuc/doi-khu-vuc-cha`) và `Phân công nhân sự` (`/khu-vuc/phan-cong-nhan-su`)
  với quyền `areas.manage`; `areasApi.ts`, `AreaLookupPage`, `AreaDetailPage`,
  `mocks/areasServer.ts`.
- Dashboard theo phòng ban (Sprint 2: TASK-089/090): `RoleWorkspaces`,
  `DashboardPage`, `types/dashboard.ts`; phía BE `AreaDtos.cs`, `AreasService.cs`,
  `AreaRepository.cs` thêm `UnassignedAreas` (khu vực Active chưa có phân công hiệu
  lực, tối đa 5) và `SuspendedAreas` (kèm lý do, người đổi, thời điểm).
- Test: `tests/QTKD.UnitTests/Areas/AreasServiceTests.cs`,
  `frontend/tests/business-routes.test.mjs`.

Đọc diff trước khi chỉnh tiếp và không hoàn tác công việc đang dở của người dùng.
Không giả định chức năng nằm trong plan là đã tồn tại.

## Phạm vi

- Chỉ làm task được người dùng giao; một câu hỏi phân tích không cho phép sửa file.
- Không tự thêm chức năng Sprint 3 hoặc phần đã bỏ khỏi kế hoạch (US-APR-08, US-SIG-01).
- Endpoint trong spec là đề xuất từ chữ ký hàm FE, có thể chưa được nhóm BE chốt.
  Nhóm "chưa gắn mã UC" cần xác nhận phạm vi. Nhóm `priceLists` của khu vực phụ
  thuộc module Bảng giá (Sprint 2): giữ endpoint, trả rỗng cho đến khi module có.
- Không chọn GitHub/GitLab hay tạo CI theo suy đoán.
- Chỉ sửa file thuộc yêu cầu hiện tại. Nếu cần sửa module của người khác
  (Customers, Contracts, Identity…), báo lý do và đề xuất. Không chuyển module của
  người khác sang mẫu mới.

## Quy tắc kỹ thuật

- Công nghệ: FE React 18 / TypeScript / Vite; BE .NET 10 (SDK theo
  `backend/global.json`), EF Core/Npgsql; DB PostgreSQL qua Supabase.
- Module BE mới theo mẫu Controller → Service → Repository (EF Core) của
  Notifications. Không dùng kiểu Store + Npgsql của Contracts hay Minimal API của
  Identity/ContractApprovals. Module Areas giữ cấu trúc hiện có
  (`Dtos`, `Services`, `Validators`).
- Phân quyền kiểm tra ở BE. Ẩn nút ở FE không thay thế kiểm tra vai trò, phạm vi hồ
  sơ, assignee hiện tại và quyền như `areas.view/create/update/manage`.
- Workflow (hợp đồng, phụ lục, bảng giá): cấu hình theo phiên bản, hợp đồng/phụ lục
  3 cấp (TP KD → Pháp chế → BGĐ), bảng giá 2 cấp (TP KD → BGĐ); không cố định ba cấp
  cho mọi hồ sơ. Kiểm tra assignee, thứ tự bước, lý do reject/revision, lịch sử,
  audit; submit lặp và duyệt đồng thời chỉ xử lý một lần; lỗi thông báo không làm
  hỏng dữ liệu nghiệp vụ.
- Khu vực: cây tối đa 3 cấp, chặn vòng lặp khi đổi khu vực cha, mã/tên không trùng,
  lookup chỉ lấy khu vực Active, kích hoạt khu vực con cần cha Active, tạm ngưng
  không tự hủy bảng giá/HĐ đang chạy. Ghi đè dữ liệu cần `baseVersion` và
  `Idempotency-Key` theo quy ước API chung.
- Không đưa mật khẩu, connection string, JWT secret, Supabase key vào Git. Không
  chạy `migrate reset`, `db push` hay migration trên DB dùng chung; migration EF Core
  nằm ở `backend/src/QTKD.Infrastructure/Persistence/Migrations`. Không tạo remote
  hoặc deploy.
- Không thêm dependency mới nếu không được yêu cầu. Giữ style, line ending và định
  dạng của file đang sửa; không format lại hàng loạt.
- Mọi dòng thay đổi phải truy được về yêu cầu. Dead code có sẵn thì nêu ra, không xóa.

## Kiểm tra (chạy lệnh phù hợp với phần đã đổi)

```bash
# Frontend (thư mục frontend/)
npm run typecheck
npm run build
npm run test:auth        # node --test tests/*.test.mjs

# Backend (thư mục backend/, dùng đúng SDK pin trong global.json)
dotnet build src/QTKD.Api/QTKD.Api.csproj --no-restore
dotnet test tests/QTKD.UnitTests/QTKD.UnitTests.csproj

# Chung
git diff --check
```

- Test phải gọi code thật, kỳ vọng suy ra từ đặc tả, và có khả năng phát hiện sai
  (ví dụ: người không có `areas.manage` không thấy mục quản lý; khu vực Suspended
  không xuất hiện trong lookup; người không được giao không duyệt được).
- Bằng chứng theo kịch bản MVP1 (`context/SPRINT-1.md`) và MVP2
  (`context/SPRINT-2.md`). Không báo đạt nếu mới viết tài liệu hoặc chưa có môi
  trường chạy.
- Test tích hợp PostgreSQL cần môi trường/`.env` của người phụ trách; nếu không có
  thì nói rõ là chưa chạy.

## Bàn giao

Báo: file đã thay đổi, TASK/PB/US được xử lý, lệnh đã chạy và kết quả thực tế, phần
chưa kiểm tra, khoảng trống đặc tả còn lại. Không khẳng định test/CI đạt khi chưa
chạy. Tạo file hay viết thiết kế không đồng nghĩa hoàn tất task. Chỉ cập nhật tài
liệu tiến độ, test-case (`docs/testing/test-cases/`) hoặc ADR khi người dùng giao.
Không bịa chỉnh sửa tay, đề xuất bị loại hay kết quả kiểm tra chưa quan sát được.
