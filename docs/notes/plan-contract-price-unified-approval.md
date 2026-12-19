# Kế hoạch: Gộp luồng trình duyệt hợp đồng + bảng giá, tự động gửi ký

## Tóm tắt trình tự (đọc phần này trước)

**Luồng mới — một vòng duyệt chung cho hợp đồng + bảng giá:**

```
1. NV KD lập hợp đồng (Draft) + bảng giá nháp
2. Gửi bảng giá cho khách (online/offline)
      ├─ Khách không đồng ý (+ lý do) → NV KD sửa bảng giá → quay lại bước 2
      └─ Khách đồng ý ───────────────┐
3. NV KD trình hợp đồng KÈM bảng giá ◄┘   (chặn nếu còn bảng giá chưa được khách đồng ý)
4. Trưởng phòng KD duyệt
5. Pháp chế rà soát, duyệt
6. Ban Giám đốc duyệt
7. Hệ thống TỰ ĐỘNG mở phiên ký: BGĐ (người vừa duyệt) + khách (liên hệ trên hồ sơ)
8. Hợp đồng và bảng giá cùng có hiệu lực sau khi hai bên ký
```

Ở bất kỳ bước 4–6, nếu trả sửa hoặc từ chối thì cả hợp đồng lẫn bảng giá cùng quay về trạng thái đó.

**So với hiện tại, thay đổi gì:**

| Bước | Hiện tại | Sau thay đổi |
| --- | --- | --- |
| Điều kiện trình hợp đồng | Chỉ cần _có_ một bảng giá chưa huỷ | Mọi bảng giá còn hiệu lực phải được khách đồng ý |
| Duyệt bảng giá | Vòng riêng KD → BGĐ, chỉ trình được **sau** khi hợp đồng đã duyệt | Bỏ vòng riêng; đi chung vòng duyệt hợp đồng |
| Người duyệt thấy gì | Hợp đồng và bảng giá tách rời | Cùng một hồ sơ, có tab bảng giá |
| Sau khi BGĐ duyệt | Hợp đồng `Approved`, BGĐ phải bấm ký | Hệ thống tự gửi ký; nút tay chỉ là đường lùi khi lỗi |
| Bảng giá phiên bản sau | Vòng riêng KD → BGĐ | Trình riêng qua chuỗi KD → Pháp chế → BGĐ, duyệt xong chỉ `Approved` (không gửi ký) |

## Tiến độ (2026-12-13)

- [x] Phase 1 – chặn trình khi khách chưa đồng ý; cho lập/sửa bảng giá khi hợp đồng bị trả sửa.
- [x] Phase 2 (hợp đồng) – trình là chuyển bảng giá mở sang `Submitted`, chốt vào snapshot vòng duyệt (`ContractPriceBundle`); trạng thái bảng giá đi theo kết quả duyệt và khi rút hồ sơ; người duyệt thấy "Bảng giá trình kèm".
- [x] Phase 4 – BGĐ duyệt xong thì `SigningService.AutoStart` mở ký (BGĐ vừa duyệt + liên hệ khách); lỗi thì giữ `Approved` và báo người phụ trách.
- [x] Phase 3 – ẩn "Trình duyệt" riêng cho bảng giá của hợp đồng chưa duyệt; xoá `PriceApprovalService.Decide/Assign`, endpoint `decisions`/`assign` và giao diện duyệt/phân công cũ trên trang bảng giá.
- [x] Phase 2 (phiên bản sau) – bảng giá đi qua bộ máy duyệt chung (KD → Pháp chế → BGĐ); xem bên dưới. `PriceTasks` được giữ lại cho việc của Kinh doanh và Kế toán (trình, sửa, gửi chính thức, thông báo); việc duyệt/phân công lấy từ hộp thư chung và các dashboard.

Đã kiểm chứng: unit test, toàn bộ integration test trên PostgreSQL riêng (gồm `PriceReviewPostgresRollbackTests`), build API, `tsc` và `vite build`.

Việc phụ đã làm cùng đợt: dashboard Pháp chế hiển thị việc duyệt bảng giá; sửa seed demo cho constraint `change_request_payment_revision_details`; bổ sung `contract_item.estimated_quantity` vào test từ điển dữ liệu.

Chưa làm: lịch sử kết luận pháp lý (`ConclusionsAsync`) vẫn chỉ gồm hợp đồng/phụ lục, chưa gồm bảng giá.

### Phase 2b – bảng giá phiên bản sau đi qua bộ máy duyệt chung

Chia sẻ: duyệt (accept/handoff/approve/revision/reject), phân công BGĐ/Pháp chế, hộp thư duyệt, thông báo. Giữ riêng ở bảng giá: **trình** (kiểm tra luật giá) và **rút** (không qua yêu cầu rút của hợp đồng).

Điểm chạm đã khảo sát:

| # | Chỗ | Việc |
|---|-----|------|
| 1 | `ContractApprovalRepository.LoadManyAsync` | Nạp thêm tài liệu từ `price_list` (DocumentType `price`, `PriceLists` = chính bảng giá đó). Round cũ chỉ có 2 bước (không có `LegalStaff`) thì bỏ qua, không đưa vào hộp thư |
| 2 | `Locked` / `LockContractAsync` / `InLockedContractAsync` | Khoá theo loại: hợp đồng hoặc `price_list` (kèm khoá advisory `price-draft:`/`price-applied:` như `PriceApprovalRepository.LockedAsync`) |
| 3 | `ApprovalTransaction.Save` | Nhánh `price`: cập nhật `price_list.status` theo version, đặt `approved_at` khi Approved, đi qua `Submitted → UnderReview` trước kết quả cuối (trigger `guard_price_list_content`), thông báo `RecordType.PriceList` |
| 4 | `Inbox`, `ApprovalAssignmentRepository.RunningContractIdsAsync`, `NotifyAsync`, `InLockedContractAsync` | Gồm round `RecordType.PriceList` và đúng `RecordType` khi thông báo |
| 5 | Luật giá khi duyệt | Hook kiểm tra trước khi `approve` (khách hàng còn hoạt động, hiệu lực nằm trong hợp đồng, dòng giá hợp lệ, không chồng lấn, kỳ đã lập hóa đơn) — chuyển từ `PriceApprovalService.Validate` |
| 6 | `PriceApprovalService.Submit` | Round 3 bước `SalesManager → LegalStaff → BoardMember`; snapshot thêm `priceLists` đúng dạng `ReviewPriceList` (đang có `priceList/confirmation/basis`) |
| 7 | Xoá | `PriceApprovalService.Decide/Assign`, endpoint tương ứng, `PriceApprovalPanel` (thay bằng `ContractApprovalPanel`), `PriceTasksController`/`PriceTasksCard` (việc cần làm lấy từ hộp thư chung); đường dẫn hộp thư `documentDetailPath` thêm loại `price` |
| 8 | Dữ liệu | Round Submitted/UnderReview 2 bước đang chạy: không có migration tự xử lý; phải duyệt xong hoặc rút trước khi triển khai, nếu không bộ nạp mới bỏ qua và vòng đó kẹt |

Điều kiện để làm: phần 1–4 chỉ kiểm chứng được trên PostgreSQL thật (khoá dòng, trigger chuyển trạng thái, ràng buộc round/step). Cần một DB riêng để chạy `SubmissionApprovalPostgresRollbackTests` (biến `QTKD_APPROVAL_ROLLBACK_CONNECTION`) — không chạy trên DB dùng chung.

## Bối cảnh

Luồng hiện tại tách đôi và đảo thứ tự so với yêu cầu mới:

- **Hợp đồng**: `ContractService.Submit` chỉ cần _tồn tại_ một bảng giá không bị huỷ (`HasPriceListAsync`, `ContractSubmissionWrites.cs:26`), chưa kiểm tra khách đã đồng ý. Vòng duyệt Trưởng phòng KD → Pháp chế → BGĐ (`ContractApprovalEngine` + `ContractApprovalService.Validate`, dựa trên `WorkflowEngine`). BGĐ duyệt xong → `Approved`, BGĐ bấm ký (`SigningService.Start`): hệ thống mở phiên ký cho BGĐ và gửi hợp đồng cùng bảng giá qua mail cho khách ký.
- **Bảng giá**: lập được khi hợp đồng Draft (`PriceListService.AllowedContract`), gửi khách và ghi nhận phản hồi (`PriceConfirmationService`), nhưng **chỉ được trình duyệt sau khi hợp đồng đã Approved/Signed/Active** (`PriceApprovalService.Validate`, mã lỗi `CONTRACT_STATUS`), qua vòng riêng KD → BGĐ.

### Luồng mong muốn

Xem sơ đồ ở phần "Tóm tắt trình tự". Riêng các điểm cần nhớ:

- Bảng giá phải được khách đồng ý **trước** khi trình; không đồng ý thì sửa và gửi lại.
- Bỏ vòng duyệt riêng KD → BGĐ của bảng giá; luồng mới áp dụng cả phiên bản bảng giá sau.

### Quyết định đã chốt

- Một vòng duyệt chung cho gói hợp đồng + bảng giá.
- Luồng mới áp dụng cả phiên bản bảng giá sau.
- Người ký công ty = thành viên BGĐ vừa duyệt; người ký khách = liên hệ trên hồ sơ khách hàng.
- Tái sử dụng component gửi bảng giá nháp cho khách (online + offline) và luồng trình KD → Pháp chế → BGĐ hiện có.

## Giả định (đã chốt)

1. Bảng giá phiên bản sau (hợp đồng đã Approved/Active) được trình **một mình** qua cùng chuỗi KD → Pháp chế → BGĐ; duyệt xong chỉ chuyển `Approved`, không gửi ký vì không có hợp đồng mới để ký.
2. Thiếu email/đại diện khách hoặc không có BGĐ hợp lệ lúc tự gửi ký: giữ hợp đồng `Approved`, ghi nhận trạng thái "chờ gửi ký" và báo nhân viên KD; nút gửi ký thủ công hiện có giữ làm đường lùi.

## Các phase

### Phase 1 – Chặn trình duyệt khi khách chưa đồng ý

- `ContractService.CheckSubmit` (`backend/src/QTKD.Application/Features/Contracts/Services/ContractService.cs`): thay `HasPriceListAsync` bằng điều kiện mọi bảng giá còn hiệu lực của hợp đồng phải ở trạng thái xác nhận `Agreed`. Tái dùng `PriceConfirmation.Compute` và `IPriceListRepository.ActivityAsync` (như `PriceApprovalService.CheckSubmit`). Thêm repo method mới, ví dụ `IContractRepository.UnconfirmedPriceListsAsync`, trả danh sách bảng giá chưa đồng ý để báo lỗi `MISSING`.
- `PriceListService.AllowedContract` giữ `Draft`; cho phép sửa/gửi lại bảng giá khi hợp đồng ở `RevisionRequested`.
- Gửi nháp online/offline và ghi nhận "không đồng ý + lý do": giữ nguyên `PriceConfirmationService`, `SendPriceListDialog`, `RecordResponseDialog`, `PublicPriceResponseController`.

### Phase 2 – Trình hợp đồng kèm bảng giá trong một vòng duyệt

- `ContractSubmissionWrites.StartRoundAsync`: khi tạo vòng, chuyển các bảng giá kèm sang `Submitted`, chốt snapshot (version + nội dung) vào `ApprovalRound.RecordSnapshot`, khoá sửa bảng giá trong lúc duyệt.
- `ReviewDocument` (`ContractApprovals/Contracts.cs`): thêm `PriceLists` (mã, version, dòng giá, thời hạn, bằng chứng khách đồng ý) để TP KD, Pháp chế và BGĐ thấy cùng hồ sơ. `ContractApprovalRepository` nạp thêm; `ContractReviewPage` và `LegalReviewWorkspace` hiển thị tab bảng giá.
- `ContractApprovalRepository.Save` (khoảng dòng 350): khi `approved` / `revision-requested` / `rejected`, cập nhật **cùng giao dịch** trạng thái các bảng giá kèm (`Approved` / `RevisionRequested` / `Rejected`) và `ApprovedAt`. Lưu ý ràng buộc DB: `Submitted → UnderReview` trước kết quả cuối (xem `PriceApprovalService.Decide`).
- Thông báo: bổ sung nội dung bảng giá vào `NotificationKinds.Decision`.
- Phiên bản sau (giả định 1): thêm `DocumentType = "price"` cho engine duyệt, host là `PriceList` (`ApprovalRound.RecordType = PriceList` đã tồn tại). Đây là phần rủi ro nhất vì `ContractApprovalRepository` gắn chặt vào bảng `Contracts`; làm sau cùng, có thể tách PR riêng. Mẫu tham chiếu: nhánh `appendix` / `exit` trong `ContractApprovalService.Validate`.

### Phase 3 – Bỏ vòng duyệt riêng của bảng giá

- Xoá `PriceApprovalService.Submit/Decide/Assign/Withdraw` và endpoint tương ứng trong `PriceApprovalsController`; xoá `PriceApprovalPanel.tsx`, `PriceApprovalProgress.css`, `PriceTasksController` / `PriceTasksCard` (việc cần làm KD → BGĐ). Giữ `BasisAsync` / `BasisFile` (căn cứ phụ lục) nếu `Validate` còn dùng; chuyển `Validate` thành bước kiểm tra dùng chung khi trình.
- `PriceListDetailPage`: nút "Trình duyệt" độc lập chỉ còn cho phiên bản sau (đi vào `DocumentType = "price"`); bảng giá của hợp đồng mới ẩn nút này và hiện thông tin "đã đính kèm hợp đồng".
- Cập nhật tài liệu: `docs/archive/specs-cu/prices/sys-spec-PRC.md` (tiền điều kiện lập bảng giá, bỏ use case trình duyệt KD → BGĐ) và `docs/archive/specs-cu/contracts/sys-spec-CTR.md` (điều kiện trình hợp đồng).

### Phase 4 – Tự động gửi ký sau khi BGĐ duyệt

- Khi kết quả vòng là `completed` và `DocumentType == "contract"` (trong `ContractApprovalRepository.Save` hoặc ngay sau `ContractApprovalEngine.Execute`): gọi `SigningService.Start` dưới dạng lệnh hệ thống, không cần actor là chủ hồ sơ. `Start` hiện bắt `RequireOwner` và `RequireApproved`; tách phần lõi thành `StartCore(document, signerId, customer, ...)` dùng chung cho thao tác tay và tự động.
- Dữ liệu: người ký công ty = `AssigneeId` của bước `board` (đã có `SigningRepository.DefaultSignerAsync`); khách lấy theo logic mặc định của `SigningService.FormOptions` (CustomerSnapshot / liên hệ khách). Idempotency key cố định theo `roundId`.
- Lỗi hoặc thiếu dữ liệu (giả định 2): giữ `Approved`, ghi `PendingTask`, thông báo nhân viên KD qua `Notifications`; mở rộng `ContractApprovalEngine.RetryPending` để thử lại gửi ký.
- Frontend: `ContractDetailPage` hiện "Đang tự động gửi ký" / "Gửi ký thất bại – thử lại"; nút gửi ký thủ công chỉ hiện khi tự động thất bại.

## File chính

- Backend: `Contracts/Services/ContractService.cs`, `ContractApprovals/{ContractApprovalEngine,ContractApprovalService,Contracts}.cs`, `Infrastructure/Repositories/{ContractApprovalRepository,Contracts/ContractSubmissionWrites,SigningRepository}.cs`, `Signatures/Services/SigningService.cs`, `Pricing/Services/{PriceApprovalService,PriceConfirmationService,PriceListService}.cs`, controllers `Pricing/PriceApprovalsController.cs`, `Pricing/PriceTasksController.cs`.
- Frontend: `features/contracts/pages/{ContractReviewPage,LegalReviewWorkspace,ContractDetailPage}.tsx`, `features/contracts/components/ContractApprovalPanel.tsx`, `features/pricing/components/{PriceApprovalPanel,SendPriceListDialog,RecordResponseDialog}.tsx`, `features/pricing/pages/PriceListDetailPage.tsx`.
- Tái dùng không đổi: `WorkflowEngine`, `PriceConfirmation.Compute`, `PriceConfirmationService`, `PublicPriceResponseController`.

## Kiểm thử và xác minh

Viết test cho từng hành vi trước, rồi mới sửa code:

1. Test .NET:
   - Trình hợp đồng khi có bảng giá chưa `Agreed` → 409 `MISSING`.
   - Tất cả `Agreed` → tạo vòng, bảng giá chuyển `Submitted`.
   - TP KD → Pháp chế → BGĐ duyệt → hợp đồng và bảng giá cùng `Approved`.
   - Pháp chế trả sửa hoặc từ chối → cả hai về `RevisionRequested` / `Rejected`.
   - BGĐ duyệt → sinh `SigningSession` + `MailOutbox` đúng người ký.
   - Thiếu email khách → không ký, báo KD.
   - Gọi lại không tạo phiên ký trùng (idempotent).
2. Cập nhật script sẵn có: `DB/tests/price-list-lifecycle.mjs`, `DB/tests/contracts-api.mjs`, `DB/tests/contract-signing-status.mjs`.
3. Chạy `dotnet test` (backend) và `npm run build` + test frontend trong `frontend/`.
4. Chạy thủ công end-to-end trên trình duyệt: tạo hợp đồng → lập bảng giá → gửi khách → ghi nhận đồng ý → trình → duyệt ba cấp → phiên ký xuất hiện tự động và khách nhận liên kết ký.

## Thứ tự và rủi ro

Thứ tự: Phase 1 → Phase 2 (phần hợp đồng) → Phase 4 → Phase 3 → phần phiên bản sau của Phase 2.

Rủi ro:

- Dữ liệu bảng giá đang `Submitted` / `UnderReview` ở vòng cũ khi bỏ endpoint: cần migration hoặc dọn trạng thái.
- `ContractApprovalRepository` gắn chặt bảng `Contracts` nên `DocumentType = "price"` tốn công nhất.
