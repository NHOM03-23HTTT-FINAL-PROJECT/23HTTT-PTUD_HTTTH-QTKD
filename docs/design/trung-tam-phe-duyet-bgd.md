# Không gian làm việc Ban Giám đốc: rà soát và phương án

Ngày: 18/12/2026. Trạng thái: **đã xác nhận cả 6 câu ở mục 3 (18/12/2026), đã triển khai frontend**; chưa kiểm tra trên trình duyệt. Các lỗi backend ở 1.4 tách thành việc riêng.
Ràng buộc: chỉ dùng API có sẵn; không đổi business logic, schema, luồng duyệt và luồng ký.

## 1. Hiện trạng (AS-IS)

### 1.1 Vai trò và quyền (theo migration backend)

| Vai trò | Quyền liên quan |
|---|---|
| GD (Phó Giám đốc, `BoardMember`) | `approvals.approve`, `payments.cancel-approve`, `payments.approve-revision`, `outputs.unlock.decide`, `contracts.view`, `payments.view`, `approvals.track`, `areas.view` |
| TGD (Tổng Giám đốc, `BoardChair`) | Như GD, thêm `approvals.assign` (phân công người duyệt thanh toán) |

Lưu ý: `constants/roles.ts` (adapter mock) thiếu `payments.approve-revision` và `outputs.unlock.decide`; chế độ API lấy quyền từ backend nên không ảnh hưởng.

### 1.2 Sidebar `bgd` hiện tại

- Tổng quan · Yêu cầu phối hợp (badge việc cần xử lý)
- **PHÊ DUYỆT**: Chờ phê duyệt (badge) · Duyệt thanh toán · Chờ ký · Đề nghị hủy · Yêu cầu chỉnh sửa · Đề nghị mở khóa kỳ
- **TRA CỨU**: Hợp đồng · Bảng giá · Bảng thanh toán · Khu vực

### 1.3 Các nhóm việc và nguồn dữ liệu

| Nhóm | Route hiện tại | Trang | API | Có "Đã xử lý"? | Phạm vi |
|---|---|---|---|---|---|
| Duyệt hồ sơ (HĐ, phụ lục, văn bản chấm dứt, bảng giá) | `/phe-duyet/cho-phe-duyet` (+ `/da-phe-duyet`) | `ApprovalInboxPage step="board"`, `BoardResultsPage` | `GET /approvals/inbox?step=board&done=` | Có | Bước được giao cho tôi |
| Duyệt thanh toán (gồm ký duyệt) | `/bang-thanh-toan/cho-duyet` | `PaymentApprovalInboxPage` | `GET /payments/approvals/inbox?done=` | Có (`?tab=done`) | Bước được giao cho tôi |
| Chờ ký | `/hop-dong/cho-ky` | `SigningInboxPage` | `GET /signing-inbox` (phân trang, tối đa 100/trang) | **Không** | Phiên ký có tôi là người ký phía công ty, chưa ký |
| Đề nghị hủy bảng thanh toán | `/bang-thanh-toan/de-nghi-huy` | `PaymentCancellationRequestsPage` | `GET /payment-statements/cancellation-requests?status=Pending` (backend chỉ nhận `Pending`) | **Không** | Mọi thành viên BGĐ |
| Yêu cầu chỉnh sửa bảng thanh toán | `/bang-thanh-toan/yeu-cau-chinh-sua-cho-duyet` | `PaymentRevisionRequestsPage` | `GET /payment-revision-requests` (chỉ đang chờ) | **Không** | Mọi thành viên BGĐ |
| Mở khóa kỳ sản lượng | `/san-luong/de-nghi-mo-khoa` | `OutputUnlockRequestsPage` (đã có tab trạng thái) | `GET /outputs/unlock-requests[?status=Pending]` | Có (lọc theo trạng thái) | Mọi người có quyền quyết định |
| **Hủy hợp đồng** (phát hiện thêm) | Không có trang danh sách; quyết định ở khung "Đề nghị hủy" trong Chi tiết hợp đồng | `CancellationPanel` | Chỉ thấy qua `GET /dashboard/board` (task `Cancel`) | **Không** | `pending-board`, giao cho tôi |
| Đang theo dõi (phát hiện thêm) | Dashboard | — | `GET /dashboard/board` → `waiting` (bước chưa phân công / người khác giữ; hồ sơ tôi đã duyệt đang chờ ký) | — | — |

### 1.4 Vấn đề phát hiện (chưa sửa, cần backend)

1. **Bộ lọc "Chờ tôi ký" không có tác dụng**: frontend gửi `ready=true`, DTO có `Ready`, nhưng `SigningRepository.InboxAsync` không dùng tham số này.
2. **Thứ tự ký không thống nhất**: Dashboard BGĐ ghi "khách hàng ký trước, công ty ký sau" và chỉ tính phiên HĐ đã có chữ ký khách; trang Chờ ký coi mọi phiên `PendingSend/Signing` là "Chờ bạn ký".
3. **Hủy hợp đồng chờ BGĐ không có danh sách riêng**, chỉ lộ ra trên Dashboard.
4. **Không có lịch sử đã xử lý** cho: Chờ ký, Đề nghị hủy bảng thanh toán, Yêu cầu chỉnh sửa, Hủy hợp đồng.
5. Dashboard BGĐ lọc bước theo `step_name = 'Phê duyệt'` (đã nêu ở tài liệu Yêu cầu phối hợp).

## 2. Phương án (TO-BE)

### 2.1 Sidebar

```
KHÔNG GIAN LÀM VIỆC
  Tổng quan
  Trung tâm phê duyệt        [badge: số việc chờ tôi quyết định/ký]
  Công việc & Phối hợp       [badge: số việc cần xử lý KHÔNG thuộc Trung tâm phê duyệt]
TRA CỨU NGHIỆP VỤ
  Hợp đồng · Bảng giá · Bảng thanh toán · Khu vực
```

- Chỉ áp dụng cho workspace `bgd`. Các phòng khác giữ nguyên.
- "Công việc & Phối hợp" là tên mới của mục Yêu cầu phối hợp **chỉ trong sidebar BGĐ** (route giữ nguyên).
- Không xóa route cũ nào. Mọi route cũ vẫn mở được; link từ thông báo vẫn đúng.

### 2.2 Trung tâm phê duyệt

Route mới `/phe-duyet/trung-tam`, query: `nhom` (nhóm việc), `tab` (`cho-xu-ly` | `theo-doi` | `da-xu-ly`), cùng bộ lọc của từng nhóm. Mọi trạng thái nằm trên URL nên quay lại từ trang chi tiết giữ nguyên bộ lọc.

```
Trung tâm phê duyệt                                          [↻]
┌ Duyệt hồ sơ 3 ┬ Duyệt thanh toán 2 · 1,2 tỷ ┬ Chờ ký 1 ┬ Đề nghị hủy 0 ┬ Chỉnh sửa 1 ┬ Mở khóa kỳ 0 ┬ Hủy HĐ 1 ┐  ← summary strip, bấm để chọn nhóm
[Tất cả] [Duyệt hồ sơ] [Duyệt thanh toán] [Chờ ký] [Đề nghị hủy] [Yêu cầu chỉnh sửa] [Mở khóa kỳ] [Hủy hợp đồng]
Chờ tôi xử lý · Đang theo dõi · Đã xử lý              Tìm…   Bộ lọc của nhóm
<nội dung của nhóm>
```

| Nhóm | Hiển thị | Cách làm |
|---|---|---|
| Tất cả | Danh sách request row gom mọi nhóm, sắp theo thời gian chờ | Dùng lại lớp tổng hợp `workInbox.ts` (cùng nguồn với Công việc & Phối hợp), chỉ lấy các loại việc quyết định/ký |
| Duyệt hồ sơ | Bảng: mã (link), khách hàng, loại, giá trị, người trình, thời điểm trình, trạng thái, lượt duyệt; giữ bộ lọc hiện có | Nhúng `ApprovalInboxPage` (đã có `embedded`, `done`) |
| Duyệt thanh toán | Bảng: mã, tổng tiền (nổi bật), kỳ, hợp đồng, khách hàng, bước, cần ký duyệt; dòng tổng "đang chờ duyệt" | Nhúng `PaymentApprovalInboxPage` (đã có `embedded`); tổng tiền cộng theo `statementId` duy nhất |
| Chờ ký | Hai nhóm: **Chờ tôi ký** / **Chờ khách hàng ký** | Nhúng `SigningInboxPage` thêm chế độ nhúng; tách theo `customerSignedAt` (xem câu hỏi 2) |
| Đề nghị hủy | Request row: bảng thanh toán bị hủy, lý do (nổi bật), người đề nghị, thời điểm, trạng thái bảng | Viết lại hiển thị từ `PaymentCancellationRequestsPage` |
| Yêu cầu chỉnh sửa | Request row: nguồn chỉnh sửa, lý do, người yêu cầu; trạng thái yêu cầu tách khỏi trạng thái bảng | Viết lại từ `PaymentRevisionRequestsPage`; so sánh trước/sau giữ ở trang xem xét (đã có) |
| Mở khóa kỳ | Request row: kỳ, hợp đồng, khách hàng, phạm vi, số dòng, bảng thanh toán bị ảnh hưởng, người đề nghị | Nhúng danh sách của `OutputUnlockRequestsPage` |
| Hủy hợp đồng | Request row: hợp đồng, khách hàng, giá trị, thời điểm chuyển BGĐ; nút mở chi tiết hợp đồng | Lấy từ `GET /dashboard/board` (task `Cancel`) |

Tab theo trách nhiệm:

- **Chờ tôi xử lý**: mọi nhóm.
- **Đang theo dõi**: chỉ nhóm Duyệt hồ sơ và Chờ ký (từ `waiting` của Dashboard BGĐ, và phiên chờ khách hàng ký). Nhóm khác ẩn tab này.
- **Đã xử lý**: chỉ Duyệt hồ sơ, Duyệt thanh toán, Mở khóa kỳ. Nhóm không có API lịch sử thì ẩn tab, không hiện danh sách rỗng giả.

Không thêm duyệt hàng loạt, duyệt nhanh, SLA hay mức khẩn cấp. Mọi thao tác quyết định/ký vẫn thực hiện ở trang chi tiết hiện có.

### 2.3 Số đếm, không cộng trùng

- Badge Trung tâm phê duyệt = số việc **chờ tôi xử lý** sau khi gộp theo khóa việc (vd. bảng thanh toán vừa ở Dashboard vừa ở hộp duyệt thanh toán chỉ tính một lần). Phiên chờ khách hàng ký **không** tính.
- Badge Công việc & Phối hợp (BGĐ) = việc cần xử lý còn lại (phản hồi phối hợp…), không gồm việc đã tính ở Trung tâm phê duyệt.
- Badge "Chờ phê duyệt" cũ bỏ cùng mục sidebar.

### 2.4 File dự kiến thay đổi

- Mới: `features/approvals-center/ApprovalCenterPage.tsx`, `approvalCenter.ts` (định nghĩa nhóm, dùng lại `workInbox.ts`), `ApprovalCenter.css`, `useApprovalCenterCount.ts`.
- Sửa: `constants/navigation.ts` (nhóm `bgd`), `constants/routes.ts`, `app/router/AppRouter.tsx`, `layouts/MainLayout.tsx` (badge), `features/coordination/workInbox.ts` (thêm thuộc tính phân loại "quyết định"), `SigningInboxPage.tsx` (chế độ nhúng, tách chờ tôi/chờ khách), `PaymentCancellationRequestsPage.tsx`, `PaymentRevisionRequestsPage.tsx`, `OutputUnlockRequestsPage.tsx` (chế độ nhúng).
- Test: `tests/*` liên quan sidebar/route BGĐ; `DB/tests/*-browser.mjs` có dùng menu BGĐ.

## 3. Cần xác nhận

1. Đồng ý cấu trúc sidebar ở 2.1, và đổi tên "Yêu cầu phối hợp" thành "Công việc & Phối hợp" chỉ trong sidebar BGĐ?
2. **Chờ ký**: lấy quy tắc của Dashboard (hợp đồng/phụ lục: khách hàng ký trước; chưa có chữ ký khách = "Chờ khách hàng ký", không tính vào số cần xử lý)? Hay giữ quy tắc trang Chờ ký hiện tại (mọi phiên đều là chờ tôi ký)? Cần người phụ trách nghiệp vụ xác nhận thứ tự ký.
3. Thêm nhóm **Hủy hợp đồng** (dữ liệu từ Dashboard) vào Trung tâm phê duyệt?
4. Nhóm không có API lịch sử thì ẩn tab "Đã xử lý" (không thêm API) — chấp nhận?
5. Badge Công việc & Phối hợp của BGĐ chỉ đếm việc không thuộc Trung tâm phê duyệt (2.3)?
6. Có tạo việc riêng để sửa backend cho các lỗi ở 1.4 (bộ lọc `ready`, thứ tự ký, danh sách hủy hợp đồng, lịch sử)?

## 4. Đã triển khai

- Route `/phe-duyet/trung-tam` (`features/approval-center/`), sidebar BGĐ theo 2.1, badge theo 2.3.
- Quy tắc Chờ ký: hợp đồng/phụ lục/văn bản chấm dứt chỉ "Chờ tôi ký" khi khách hàng đã ký; bảng thanh toán luôn "Chờ tôi ký".
- Nhóm theo dõi lấy từ `waiting` của Dashboard BGĐ và phiên chờ khách hàng ký.
- Khác wireframe: hàng tóm tắt (summary strip) đồng thời là bộ chọn nhóm, không có thêm một hàng tab nhóm trùng lặp.
