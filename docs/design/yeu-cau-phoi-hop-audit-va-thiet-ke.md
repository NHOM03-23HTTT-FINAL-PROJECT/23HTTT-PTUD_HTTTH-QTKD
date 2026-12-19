# Yêu cầu phối hợp: rà soát hiện trạng và phương án thiết kế

> Trạng thái: **bản đề xuất, chờ xác nhận**. Chưa thay đổi code hay business logic.
> Phạm vi: Giai đoạn 1 (rà soát) và Giai đoạn 2 (thiết kế giải pháp).
> Căn cứ: đọc code trên nhánh `refactor/refine-ui-1812` (backend `backend/src`, frontend `frontend/src`, specs `docs/specs`). Chưa chạy hệ thống để kiểm chứng lúc chạy.
> Mức độ kiểm chứng: các kết luận đều có dẫn chứng file:dòng. Những mục ghi **(suy luận)** là đọc code mà ra, chưa chạy thử.

---

## Cập nhật 18/12/2026: ràng buộc "chỉ dùng endpoint/API có sẵn"

Người dùng yêu cầu chỉ dùng API có sẵn. Vì vậy phương án ở Giai đoạn 2 được điều chỉnh như sau:

**Không làm**
- Không có API `work-items` mới.
- Không có bảng `coordination_request`.
- Không sửa backend.

Các mục 2.1 (bảng mới), 2.7 và bước 4 của 2.9 **không áp dụng**.

**Cách triển khai**
- Hộp việc gộp dữ liệu **ở frontend** (`frontend/src/features/coordination/workInbox.ts`) từ các API hiện có, chọn theo vai trò và quyền của người dùng.
- Backend của từng API vẫn tự kiểm tra quyền và phạm vi như trước.

| Nguồn (API có sẵn) | Vai trò hoặc quyền | Nhóm |
|---|---|---|
| `/dashboard/{sales-staff, sales-manager, accounting, legal, board, operations-staff, operations-manager}`: `tasks` và `waiting` | Theo vai trò chính (backend đã tính sẵn phạm vi) | Cần xử lý / Đang theo dõi |
| `/approvals/coordination-inbox` | Mọi người dùng | Cần xử lý / Đang theo dõi / Đã hoàn tất |
| `/customer-coordination/inbox` | Mọi người dùng (backend lọc theo phòng) | Cần xử lý / Đã hoàn tất |
| `/payments/approvals/inbox` | TP_KTOAN, GD, TGD | Cần xử lý |
| `/payments/assignments` | TP_KTOAN có `approvals.assign` | Cần xử lý |
| `/payment-revision-requests` | `payments.approve-revision` | Cần xử lý |
| `/payment-statements/cancellation-requests?status=Pending` | `payments.cancel-approve` | Cần xử lý |
| `/outputs/unlock-requests?status=Pending` | `outputs.unlock.decide` | Cần xử lý |
| `/payments/volume-reconciliations?tab=pending` | `payments.confirm-volume` | Cần xử lý |
| `/approvals/inbox?step=…&done=true` | TP_KD (sales), NV_PC/TP_PC (legal), GD/TGD (board) | Đã hoàn tất (30 ngày) |

**Giới hạn còn lại do không thêm API**
- Các lỗi của phối hợp (ghi trùng, ghi đè, không đóng, thông báo sai người) **vẫn còn**, vì nằm ở backend.
- Badge số việc trên sidebar đếm tab "Cần tôi xử lý" từ cùng các nguồn trên (bỏ nguồn "Hồ sơ đã xử lý"). Làm mới khi mở trang, khi chuyển trang (cách nhau tối thiểu 15 giây), khi quay lại tab, mỗi 60 giây và ngay sau khi duyệt/phản hồi.
- TP_KTOAN không có dashboard (API trả 403), nên chỉ thấy việc duyệt và phân công thanh toán.
- Việc "suy ra" của chủ hồ sơ (chỉnh sửa, trình lại, gửi ký…) chỉ có khi dashboard của vai trò đó đã trả về.
- "Quá hạn" và "Sắp đến hạn" chỉ có khi nguồn có hạn thật: hạn phản hồi phối hợp, hoặc `dueInDays` của dashboard.

## Tóm tắt

1. **Module hiện tại chỉ bao 2 loại phối hợp và không có bảng riêng.**
   - Hai loại là: Pháp chế hỏi phòng ban khác trong lúc rà soát hợp đồng/phụ lục, và yêu cầu phối hợp tự sinh khi tạm ngưng khách hàng.
   - Cả hai đều lưu dưới dạng bản ghi `AuditLogs`; trạng thái được dựng lại bằng cách lấy dòng mới nhất.
2. **Công việc thực tế nằm rải rác ở hơn 10 màn hình và 7 API "việc của tôi".**
   - Các nơi: hộp duyệt hợp đồng, phân công, chờ ký, duyệt thanh toán, phân công thanh toán, yêu cầu chỉnh sửa, đề nghị hủy, xác nhận sản lượng, mở khóa kỳ, thanh lý/chấm dứt, gia hạn, và các dashboard theo vai trò.
   - Cùng một việc được tính bằng nhiều câu SQL khác nhau, nên có chỗ lệch nhau.
3. **Hệ thống không có SLA hay hạn xử lý chung.** Hạn thật chỉ có ở:
   - hạn phản hồi phối hợp hợp đồng (`ResponseDueDate`), nhưng không có logic quá hạn;
   - hạn liên kết ký (`ExpiresAt`);
   - hạn thanh toán của đề xuất gia hạn (`PaymentDueDate`);
   - ngày hết hiệu lực hợp đồng/bảng giá;
   - ngày kết thúc phân công khu vực.

   Quy tắc "chờ tiếp nhận ≥ 3 ngày" chỉ là ngưỡng cứng trong dashboard.
4. **Đề xuất kiến trúc:** dùng lớp tổng hợp đọc (read-model) từ các workflow hiện có, không tạo workflow song song.
   - Giai đoạn đầu **không thêm bảng mới cho công việc**.
   - Chỉ đề xuất 1 bảng mới cho chính "yêu cầu phối hợp", để thay cách lưu trong audit log. Cần bạn quyết định.
5. **Cần bạn xác nhận 9 điểm** ở mục 2.10 trước khi triển khai.

---

# GIAI ĐOẠN 1 – RÀ SOÁT

## 1.1. Module "Yêu cầu phối hợp" hiện tại

| Hạng mục | Hiện trạng | Dẫn chứng |
|---|---|---|
| Route và menu | `/phe-duyet/phoi-hop`; menu hiện cho **mọi vai trò**, kể cả Quản trị; không có badge số lượng; route không yêu cầu quyền | `MainLayout.tsx:117`, `navigation.ts:61-64`, `AppRouter.tsx:411` |
| Màn hình | 3 khối: "Yêu cầu nhận được", "Yêu cầu đã gửi", "Khách hàng tạm ngưng cần phòng bạn phối hợp"; thẻ không liên kết sang hồ sơ | `LegalCoordinationPanel.tsx:205-306`, `CustomerCoordinationPanels.tsx:14-59` |
| Phối hợp hợp đồng (A) | Chỉ người rà soát pháp lý đang được giao mới tạo được, chỉ khi bước pháp lý đang "Reviewing"; bắt buộc nhập hạn phản hồi | `ContractCoordinationService.cs:41-69` |
| Phối hợp khách hàng (B) | Tự sinh khi Trưởng phòng KD tạm ngưng khách hàng; mỗi phòng ban liên quan (trừ KD) nhận một yêu cầu | `CustomerSuspensionService.cs:116-122` |
| Lưu trữ | `AuditLogs` với EntityType `ContractCoordination` hoặc `CustomerCoordination`, action `COORDINATION_REQUESTED/REPLIED`; trạng thái lấy từ dòng mới nhất | `ContractCoordinationRepository.cs:22-38,64-69`, `CustomerCoordinationWrites.cs:14-41` |
| Ai được phản hồi | Bất kỳ thành viên đang hoạt động của phòng nhận (trừ người gửi); không kiểm tra mã quyền | `ContractCoordinationRepository.cs:47-54`, `CustomerCoordinationService.cs:26-41` |
| Tác động của phản hồi | (A) không đổi trạng thái hồ sơ. (B) dùng làm điều kiện để kích hoạt lại khách hàng | `CustomerStatusSource.cs:71-86` |
| Đóng hoặc hủy | (A) tự "đóng" khi hết lượt rà soát hoặc đổi phiên bản. (B) **không bao giờ đóng** | `ContractCoordinationService.cs:37-39`, `CustomerStatusService.cs:55-90` |

**Lỗi và thiếu sót đã phát hiện ở module hiện tại**
1. Không chống ghi trùng khi tạo hoặc phản hồi phối hợp hợp đồng. Frontend gửi `Idempotency-Key` nhưng backend bỏ qua (`ContractCoordinationController.cs:22-30`).
2. Phản hồi phối hợp khách hàng có thể bị ghi đè: khóa theo người dùng chứ không theo yêu cầu, nên hai người cùng phòng có thể cùng phản hồi (`CustomerRepository.cs:70-71`).
3. Phản hồi phối hợp khách hàng **không gửi thông báo** cho Kinh doanh, và Kinh doanh không có mục "đã gửi" (`CustomerCoordinationService.cs:37-38`).
4. Thông báo phản hồi phối hợp hợp đồng gửi cho **người đang giữ bước pháp lý**, không phải người đã gửi yêu cầu (`ContractCoordinationService.cs:83,87`).
5. API inbox tải **toàn bộ** bản ghi phối hợp của hệ thống rồi mới lọc trong bộ nhớ (`ContractCoordinationService.cs:17`).
6. Hạn phản hồi được thu thập nhưng không dùng; phối hợp khách hàng không có hạn.
7. Danh sách phòng ban được hardcode và khác nhau giữa các nơi (`LegalCoordinationPanel.tsx:19-24`, `customerCoordinationApi.ts:19`, `CustomerSuspensionService.cs:18-22`).

## 1.2. Bảng Workflow – Task Mapping

Quy ước:
- **Nguồn** = entity hoặc bảng chứa dữ liệu.
- **Lưu** = công việc có bản ghi riêng; **Suy** = công việc suy ra từ trạng thái hồ sơ.
- Không quy trình nào có SLA hoặc mức ưu tiên theo nghiệp vụ. Mức ưu tiên 1–5 hiện tại chỉ là hằng số trong dashboard.

### Hợp đồng và phụ lục (cùng bảng `contract`, phân biệt bằng `DocumentType`)

| # | Bước | Trạng thái nguồn | Loại việc | Người xử lý (cách xác định) | Hoàn tất | Hủy hoặc hết hiệu lực | Hạn | Điều hướng | Nguồn |
|---|---|---|---|---|---|---|---|---|---|
| C1 | Tiếp nhận rà soát KD | `Submitted`, bước 1 `Pending` | Tiếp nhận | `approval_step.assignee_id` = TP_KD của phòng sở hữu | accept → `UnderReview` | Rút hồ sơ, hủy hồ sơ | – | `/phe-duyet/ho-so/:id?step=sales` | Lưu: `approval_step` |
| C2 | Rà soát KD | bước 1 `Reviewing` | Rà soát | assignee | approve / revision / reject | như C1 | – | như C1 | Lưu |
| C3 | Phân công pháp chế | bước 2 chưa có assignee | Phân công | Trưởng phòng PC (`approvals.assign`, quản lý phòng PC) | Gán assignee | Lượt duyệt kết thúc | – | `/phe-duyet/phan-cong` | Suy từ `approval_step` |
| C4 | Tiếp nhận và rà soát pháp lý | bước 2 `Pending`/`Reviewing` | Rà soát | assignee (NV_PC/TP_PC, `approvals.review-legal`) | approve (tự chuyển BGĐ) / revision / reject | như C1 | – | `/phe-duyet/cho-ra-soat` | Lưu |
| C5 | Phối hợp xác minh | bước 2 `Reviewing` | Phản hồi | **Cả phòng nhận** | Phản hồi | Hết lượt hoặc đổi phiên bản | `ResponseDueDate` (chưa dùng) | `/phe-duyet/phoi-hop` | Lưu tạm trong `AuditLogs` |
| C6 | Phê duyệt BGĐ | bước BGĐ `Reviewing` | Phê duyệt | Tự gán người BGĐ đầu tiên theo vai trò; ≥ 2 tỷ thêm TGĐ | Bước cuối phải "ký duyệt" → `Signing` | như C1 | – | `/phe-duyet/cho-phe-duyet` | Lưu |
| C7 | Chỉnh sửa và trình lại | `RevisionRequested` / `Draft` | Chỉnh sửa | Chủ hồ sơ | Trình lại → lượt mới (`RoundNo+1`) | Hủy hồ sơ | – | `/hop-dong/can-chinh-sua` | Suy |
| C8 | Ký phía công ty | phiên ký `PendingSend`/`Signing`, công ty chưa ký | Ký | `signing_session.company_signer_id` | Công ty ký | Hủy phiên, hủy hồ sơ | `ExpiresAt` (mặc định 168 giờ) | `/hop-dong/cho-ky` | Lưu: `signing_session` |
| C9 | Khách hàng ký | `Signing`, công ty đã ký | **Theo dõi** (chủ hồ sơ) | Khách hàng ký qua liên kết | `Signed` hoặc từ chối → `Approved` | Hết hạn: **không có tiến trình xử lý** | `ExpiresAt` | `/hop-dong/:code/ky-ket` | Lưu |
| C10 | Gửi ký (lại) | `Approved`, không có phiên ký | Gửi ký | Chủ hồ sơ | Tạo phiên ký | – | – | `/hop-dong/:code/gui-ky` | Suy |
| C11 | Đề nghị hủy: KD quyết định | yêu cầu `pending-sales` | Phê duyệt | `SalesAssigneeId` (TP_KD) | Duyệt hoặc từ chối | – | – | Panel trên trang chi tiết | Lưu: `contract_cancellation_request` |
| C12 | Đề nghị hủy: BGĐ quyết định | `pending-board` | Phê duyệt | `BoardAssigneeId` = trưởng phòng BGĐ | Duyệt → hồ sơ `Cancelled`, dừng lượt duyệt và phiên ký | – | – | như trên | Lưu |
| C13 | Rút hồ sơ | `Submitted`, bước 1 chưa tiếp nhận | Xác nhận | TP_KD (assignee bước 1) | Xác nhận → `Draft` | TP_KD tiếp nhận rà soát (tự từ chối yêu cầu rút) | – | Panel chi tiết | Lưu: `change_request` |
| C14 | Thanh lý: phân công | nhiệm vụ `unassigned` | Phân công | Trưởng phòng PC / KT / KTOAN theo giai đoạn | Gán | – | – | `/hop-dong/huy-ngang-cham-dut` | Lưu: `ContractExitTask` |
| C15 | Thanh lý: xác nhận | `in-progress` | Xác nhận | Người được giao | confirm / supplement / negotiate | Căn cứ thay đổi → mở lại | Hạn trong dữ liệu nghiệp vụ, không phải SLA | `/hop-dong/huy-ngang-cham-dut/:code` | Lưu |
| C16 | Thanh lý: bổ sung hoặc đàm phán | `revision-requested` / `negotiating` | Chỉnh sửa | Chủ hồ sơ | Gửi lại | – | – | như trên | Lưu |
| C17 | Thanh lý: trình duyệt | case `ready` | Trình | Chủ hồ sơ | Tạo văn bản và lượt duyệt chỉ có BGĐ | – | – | như trên | Suy |
| C18 | Gia hạn: TP_KD quyết định | `PendingDecision` | Phê duyệt | TP_KD quản lý phòng | approve / require-payment / return / reject | – | – | `/de-xuat-gia-han/:code` | Lưu: `RenewalProposal` |
| C19 | Gia hạn: chủ hồ sơ theo dõi thanh toán | `AwaitingPayment` | Bổ sung | Chủ hồ sơ | Thanh toán hoặc cập nhật | Hủy | `PaymentDueDate` | như trên | Lưu |
| C20 | Hợp đồng sắp hết hạn | `Active`, hết hạn trong 30 ngày | Theo dõi | Chủ hồ sơ | Tạo phụ lục gia hạn hoặc ghi nhận không gia hạn | – | Ngày hết hạn | dashboard | Suy |

### Bảng giá

| # | Bước | Trạng thái nguồn | Loại việc | Người xử lý | Hoàn tất | Hạn | Nguồn |
|---|---|---|---|---|---|---|---|
| P1 | Gửi khách hàng xác nhận | `Draft`, chưa gửi hoặc KH không đồng ý | Gửi | Chủ bảng giá (NV_KD) | Gửi | – | Suy |
| P2 | Chờ khách hàng phản hồi | `Draft`, đã gửi | **Theo dõi** / ghi nhận | KH qua liên kết; hoặc chủ ghi nhận thay | Phản hồi | `ExpiresAt` của liên kết | Lưu: `price_list_customer_response` |
| P3 | Trình duyệt | `Draft`, KH đã đồng ý | Trình | Chủ | Tạo lượt duyệt | – | Suy |
| P4–P6 | Rà soát KD → Pháp chế (cần phân công) → BGĐ | `Submitted`/`UnderReview` | Rà soát / phân công / phê duyệt | Giống hợp đồng (dùng chung bảng `approval_step`) | Duyệt → `Approved` | – | Lưu |
| P7 | Chỉnh sửa | `RevisionRequested`/`Rejected` | Chỉnh sửa | Chủ | Trình lại → lượt mới | – | Suy |
| P8 | Gửi bảng giá chính thức (KH và Kế toán) | `Approved`, chưa đủ 2 bên nhận | Gửi | Người lập | Chuyển `Effective` | – | Suy |
| P9 | Kế toán nhận thông báo giá | `Approved`/`Effective` | **Chưa rõ** | Chỉ TP_KTOAN nhận thông báo, nhưng danh sách việc lại lọc theo NV_KTOAN | **Không có bước xác nhận đã nhận** | – | Suy |
| P10 | Đề nghị kế toán áp giá cho kỳ đã tính | `Approved`/`Effective` | Yêu cầu | Gửi TP_KTOAN | **Không có bản ghi, không có bước đóng** | – | Chỉ có thông báo và audit |
| P11 | Sắp hết hạn hoặc thiếu phiên bản kế tiếp | `Effective` gần hết hạn / `Expired` | Theo dõi | Chủ | Tạo phiên bản mới | Ngày hết hạn | Suy |

### Bảng thanh toán

| # | Bước | Trạng thái nguồn | Loại việc | Người xử lý | Hoàn tất | Hạn | Nguồn |
|---|---|---|---|---|---|---|---|
| Y1 | Lập bảng từ kỳ đã khóa | kỳ `Locked`, chưa có bảng | Lập | Bất kỳ NV_KTOAN/TP_KTOAN (không gán người) | Tạo `Draft` | – | Suy |
| Y2 | Tính tiền | `Draft` | Xác nhận | Người lập | `Calculated` | – | Suy |
| Y3 | Gửi xác nhận sản lượng | `Calculated` | Gửi | Người lập | Tạo dòng đối soát `Pending` | – | Suy |
| Y4 | Khai thác xác nhận sản lượng | đối soát `Pending` | Xác nhận | NV_KT phụ trách khu vực của bảng; TP_KT xem tất cả; **không có assignee** | Confirmed hoặc Discrepancy | – | Lưu: `reconciliation` (1 dòng/bảng, bị ghi đè) |
| Y5 | Kiểm tra giá, gửi số liệu cho KH | `Calculated` | Xác nhận / theo dõi | Người lập; KH phản hồi qua liên kết | KH phản hồi | `ExpiresAt` | Lưu: `customer_response` |
| Y6 | Hoàn tất đối soát | `Calculated` → `Reconciled` | Xác nhận | Người lập | – | – | Suy |
| Y7 | Trình duyệt | `Reconciled` | Trình | Người lập | Tạo lượt duyệt | – | Suy |
| Y8 | Phân công duyệt kế toán | bước KTOAN chưa có assignee | Phân công | TP_KTOAN quản lý phòng KTOAN | Gán | – | Lưu: `approval_step` |
| Y9 | Duyệt KTOAN → BGĐ (ký duyệt) | `Submitted` | Phê duyệt | `step.AssigneeId`; bước BGĐ tự gán | approve / revision / reject | – | Lưu |
| Y10 | Chỉnh sửa | `Revision` | Chỉnh sửa | Người lập | Về `Draft`, xóa đối soát, lượt mới | – | Suy |
| Y11 | Gửi ký điện tử | `Approved` | Gửi ký | Người lập | `Signing` | – | Suy |
| Y12 | Công ty ký | `Signing`, công ty chưa ký | Ký | `CompanySignerId` | Gửi lời mời KH | `ExpiresAt` | Lưu |
| Y13 | Khách hàng ký | `Signing` | **Theo dõi** | KH | `Signed`; từ chối hoặc hết hạn → `Approved` | `ExpiresAt` | Lưu |
| Y14 | Phát hành | `Signed` | Phát hành | Người lập | `Issued` | – | Suy |
| Y15 | Yêu cầu chỉnh sửa bảng đã khóa | `change_request` Revision `Pending` | Phê duyệt | **Mọi GĐ/TGĐ** (không gán người) | Duyệt / từ chối / rút | – | Lưu: `change_request` |
| Y16 | Đề nghị hủy bảng | `change_request` Cancellation `Pending` | Phê duyệt | **Mọi GĐ/TGĐ** | Duyệt → `Cancelled` | – | Lưu |

### Sản lượng

| # | Bước | Trạng thái nguồn | Loại việc | Người xử lý | Hoàn tất | Nguồn |
|---|---|---|---|---|---|---|
| O1 | Tiếp nhận bàn giao khu vực | phiên bản `area_output_source` chưa nhận | Tiếp nhận | NV_KT phụ trách khu vực (**không có thông báo**) | Nhận hoặc sửa | Lưu |
| O2 | Chuẩn bị và gửi kỳ | `Draft` | Gửi | NV_KT | `Confirmed` | Suy |
| O3 | Xem xét: khóa hoặc trả lại | `Confirmed`, đúng phiên bản đã gửi | Rà soát | TP_KT của phòng | `Locked` hoặc trả về `Draft` | Suy (điều chỉnh làm mất việc mà không báo) |
| O4 | Lệnh giữ đối soát dòng | hold đang mở | Xác nhận | NV_KT mở, TP_KT đóng | Đóng | Lưu |
| O5 | Đề nghị mở khóa kỳ | `output_unlock` `Pending` | Phê duyệt | **Mọi GĐ/TGĐ** có `outputs.unlock.decide` | Duyệt hoặc từ chối | Lưu |
| O6 | Mở kỳ đã được duyệt | unlock `Approved` | Thực hiện | TP_KT (**không có thông báo**) | `Adjusting` | Lưu |
| O7 | Điều chỉnh và khóa lại | `Adjusting` | Chỉnh sửa / phê duyệt | NV_KT điều chỉnh, TP_KT khóa lại | `Completed` | Lưu |

### Khách hàng và khu vực

| # | Bước | Loại việc | Người xử lý | Hoàn tất | Nguồn |
|---|---|---|---|---|---|
| K1 | Phối hợp khi tạm ngưng khách hàng | Phản hồi | Cả phòng nhận (KT / KTOAN / PC) | Phản hồi; **không bao giờ đóng** | `AuditLogs` |
| K2 | Kích hoạt lại khách hàng | Thực hiện | TP_KD (`customers.change-status`) | Điều kiện là phòng phụ trách lý do tạm ngưng đã phản hồi | Lưu: quyết định |
| K3 | Hồ sơ tính phí của KH tạm ngưng: "cần làm rõ" | Bổ sung | **Không có người nhận**; chỉ ghi audit | – | Lưu: dòng hồ sơ |
| K4 | Đổi MST khác pháp nhân | Rà soát | **Chưa triển khai**: chỉ báo lỗi `LEGAL_ACCOUNTING_REVIEW` | – | – |
| A1 | Khu vực chưa có người phụ trách / sắp hết phân công | Phân công | TP_KT | Phân công | Suy (dashboard) |

## 1.3. Phân loại quy trình

| Nhóm | Quy trình |
|---|---|
| **Đã triển khai đầy đủ** (có bản ghi, người xử lý, hoàn tất, hủy) | Duyệt hợp đồng/phụ lục/bảng giá (C1–C6, P4–P6); duyệt bảng thanh toán (Y8–Y9); ký hợp đồng và bảng thanh toán (C8, Y12); đề nghị hủy hợp đồng (C11–C12); rút hồ sơ (C13); thanh lý/chấm dứt (C14–C17); gia hạn (C18–C19); mở khóa kỳ (O5–O7); yêu cầu chỉnh sửa và đề nghị hủy bảng thanh toán (Y15–Y16) |
| **Có nhưng chưa đầy đủ** | Phối hợp hợp đồng (C5): không chống ghi trùng, hạn không dùng, thông báo sai người. Phối hợp tạm ngưng (K1): không đóng, không thông báo, ghi đè. Xác nhận sản lượng (Y4): một dòng bị ghi đè, sót khi bảng bị hủy (**suy luận**). KH ký hết hạn (C9): không có việc cho chủ hồ sơ. Thông báo giá cho kế toán (P9–P10): không có bước xác nhận. Bàn giao khu vực (O1) và mở kỳ đã duyệt (O6): không có thông báo |
| **Chưa triển khai** | Rà soát đổi MST khác pháp nhân (K4); làm rõ hồ sơ tính phí (K3); phân công lại người duyệt (chỉ có đọc `APPROVER_REASSIGNED`); SLA/hạn xử lý chung |
| **Trùng lặp** | Bước duyệt KD có ở hộp duyệt, dashboard TP_KD và danh sách theo dõi. Bước pháp chế có ở không gian pháp chế, dashboard pháp chế và trang phân công. Bước BGĐ có ở hộp duyệt, dashboard BGĐ và hộp chờ ký. Duyệt thanh toán có ở 3 nơi với 3 câu SQL. Việc bảng giá có ở 2 API với tên loại khác nhau. Thanh lý có 3 mục menu |

## 1.4. Ma trận vai trò – trách nhiệm (rút gọn)

Ký hiệu: **X** = xử lý; **T** = theo dõi.

| Vai trò | Xử lý (Action Required) | Theo dõi (Tracking) |
|---|---|---|
| NV_KD | X: chỉnh sửa hoặc trình lại hợp đồng/phụ lục/bảng giá; gửi KH; gửi ký; gửi bảng giá chính thức; bổ sung thanh lý; theo dõi thanh toán gia hạn | T: hồ sơ đang ở bước KD/PC/BGĐ; KH đang ký; đề nghị hủy/rút đang chờ; phối hợp tạm ngưng (nếu là người quản lý KH) |
| TP_KD | X: tiếp nhận và rà soát bước KD; duyệt đề nghị hủy (KD); xác nhận rút; quyết định gia hạn; tạm ngưng/kích hoạt KH | T: hồ sơ của phòng |
| NV_PC | X: rà soát pháp lý được giao; xác nhận nhiệm vụ thanh lý (PC); phản hồi phối hợp KH gửi phòng PC | T: phối hợp mình đã gửi |
| TP_PC | Như NV_PC, thêm: phân công rà soát pháp lý; phân công nhiệm vụ thanh lý | |
| NV_KT | X: xác nhận sản lượng cho bảng thanh toán; tiếp nhận bàn giao khu vực; gửi kỳ; điều chỉnh khi mở khóa; xác nhận nhiệm vụ thanh lý (KT); phản hồi phối hợp | |
| TP_KT | X: khóa/trả lại kỳ; đề nghị mở khóa; mở kỳ đã duyệt; khóa lại; phân công khu vực và thanh lý | T: đề nghị mở khóa đang chờ BGĐ |
| NV_KTOAN | X: lập/tính tiền/đối soát/trình/gửi ký/phát hành bảng mình lập; duyệt bước được giao; nhiệm vụ thanh lý (KTOAN); hồ sơ tính phí; phản hồi phối hợp | T: bảng đang chờ khai thác, KH hoặc BGĐ |
| TP_KTOAN | Như NV_KTOAN, thêm: phân công duyệt kế toán; nhận thông báo giá; phân công thanh lý | |
| GD / TGD | X: phê duyệt và ký duyệt bước được gán; ký phía công ty; duyệt đề nghị hủy (hợp đồng nếu là trưởng phòng BGĐ, thanh toán: mọi GĐ); duyệt yêu cầu chỉnh sửa thanh toán; duyệt mở khóa kỳ | |
| QTHT | Không có việc nghiệp vụ. Hiện vẫn thấy menu "Yêu cầu phối hợp", cần bỏ | |

## 1.5. Các lỗi liên quan phát hiện khi rà soát (ngoài phạm vi module)

Các lỗi dưới đây **chưa sửa**, đề xuất xử lý thành việc riêng.
- Dashboard BGĐ lọc bước duyệt thanh toán theo tên `'Phê duyệt'` (`BoardDashboardRepository.cs:29,40,74`), trong khi tên bước thanh toán hiện tại khác (`PaymentModels.cs:80-85`, theo báo cáo rà soát). Hệ quả có thể là duyệt thanh toán không hiện trên dashboard BGĐ (**suy luận**).
- Dashboard Kế toán chỉ cho `Accountant` (`AccountingDashboardService.cs:13`), nên TP_KTOAN bị chặn 403. Dashboard này cũng không lọc theo người lập.
- Liên kết `ROUTES.paymentChangeRequests` (`/bang-thanh-toan/yeu-cau-chinh-sua`) không có `<Route>` tương ứng, nhưng được dùng ở `PaymentDetailPage.tsx` và `PaymentIssueSection.tsx`. Đã kiểm tra: không có trong `AppRouter.tsx`.
- Dashboard BGĐ cho rằng khách hàng ký trước, trong khi luồng thực tế là công ty ký trước (`BoardDashboardRepository.cs:42-51` so với `SigningService.cs:235`).
- `SigningInboxQuery.Ready` được khai báo nhưng không dùng.
- Thông báo khách hàng có `RecordCode = null`, có thể khiến NV_KD không mở được thông báo từ chuông (**suy luận**, `NotificationRepository.cs:50-51` và `notificationTarget.ts:73-75`).

---

# GIAI ĐOẠN 2 – THIẾT KẾ GIẢI PHÁP

## 2.1. Kiến trúc đề xuất: lớp tổng hợp công việc khi đọc

```
Workflow gốc (giữ nguyên, là nguồn dữ liệu duy nhất)
  approval_round/step · signing_session · change_request · contract_cancellation_request
  ContractExitTask · RenewalProposal · output_unlock · reconciliation · coordination
  + trạng thái hồ sơ (cho việc "suy")
          │  mỗi miền nghiệp vụ một provider, dùng lại repository/scope hiện có
          ▼
IWorkItemProvider × N  ──►  WorkInboxService (gộp, phân loại, lọc, đếm)
          ▼
GET /api/v1/work-items   (Hộp việc phối hợp, badge sidebar, sau này cả Dashboard)
```

**So sánh các phương án**

| Phương án | Ưu điểm | Nhược điểm | Đánh giá |
|---|---|---|---|
| **A. Tổng hợp khi đọc** (đề xuất) | Không thêm trạng thái hay bảng; luôn đồng bộ với hồ sơ gốc; không lo trùng khi reload hoặc retry; xử lý ở trang gốc thì danh sách tự cập nhật | Mỗi lần mở phải truy vấn nhiều nguồn; tab "Đã hoàn tất" phải dựng từ dữ liệu đã quyết định | **Chọn.** Dữ liệu ở quy mô hiện tại đủ nhỏ |
| B. Bảng projection (`work_item`) cập nhật theo event | Truy vấn nhanh, có sẵn lịch sử | Phải sửa mọi điểm ghi (hơn 20 nơi) để phát event; dễ lệch với hồ sơ gốc | Để dành khi cần hiệu năng |
| C. Bảng task dùng chung, thay các bảng hiện có | Mô hình gọn | Viết lại workflow, rủi ro hồi quy cao, trái nguyên tắc "không nhân đôi workflow" | Không chọn |

**Định danh ổn định** cho mỗi công việc: `{nguồn}:{id bản ghi}:{id lượt/bước/yêu cầu}`.
- Ví dụ `approval-step:{stepId}`, `payment-revision:{requestId}`, `exit-task:{caseId}:{stage}`, `owner-revise:{contractId}:{roundId}`.
- Mỗi lượt duyệt mới có `stepId` mới, nên các lượt khác nhau không bị gộp.

**Một bảng mới duy nhất (cần xác nhận):** `coordination_request` thay cho cách lưu trong `AuditLogs`. Lý do:
- sửa các lỗi chống ghi trùng, ghi đè và không đóng;
- truy vấn theo phòng ban không phải quét toàn bộ audit;
- có trường hạn phản hồi thật.

Audit log vẫn được ghi như hiện nay. Đề xuất chuyển dữ liệu cũ sang bảng mới bằng script migration.

## 2.2. Mô hình `WorkItem` (DTO, không lưu)

| Trường | Ý nghĩa | Nguồn |
|---|---|---|
| `id` | Định danh ổn định (2.1) | ghép |
| `kind` | review, assign, approve, sign, revise, submit, confirm, reply, track, issue… | provider |
| `title` | Tiêu đề hướng hành động, tiếng Việt ("Rà soát pháp lý hợp đồng", "Xác nhận sản lượng tháng 12/2026") | provider (bảng nhãn, không dùng enum) |
| `record` | `{ type, code, name, customer, version, status }` | hồ sơ gốc |
| `from` | Người hoặc phòng gửi, hoặc "Hệ thống" | người trình, người yêu cầu |
| `holder` | Người hoặc phòng đang giữ trách nhiệm | assignee hoặc phòng |
| `responsibility` | `action` / `tracking` / `done` | quy tắc 2.3 |
| `since` | Thời điểm phát sinh | `assigned_at`, `submitted_at`, `requested_at` |
| `dueAt`, `dueKind` | Chỉ điền khi có hạn thật: hạn phản hồi phối hợp, `ExpiresAt` của liên kết ký, `PaymentDueDate`, ngày hết hiệu lực | hồ sơ gốc |
| `attention` | `overdue` (quá hạn thật) / `due-soon` (≤ N ngày) / `waiting-long` (chờ ≥ 3 ngày, dùng lại ngưỡng hiện có) / none | tính toán |
| `steps` | Tiến trình thực tế của loại hồ sơ đó (2.6) | snapshot `workflow.stages` |
| `primaryAction` | `{ label, route }`, ví dụ "Mở hồ sơ để rà soát" → `/phe-duyet/ho-so/:id?step=legal` | provider, kiểm tra quyền như trang gốc |
| `content` | Nội dung phối hợp, ý kiến trả lại, lý do hủy | bước hoặc yêu cầu |

## 2.3. Quy tắc phát sinh, phân loại và kết thúc

**Action Required: Cần tôi xử lý.** Công việc thuộc nhóm này khi:
- tôi là `assignee` của một bước hoặc yêu cầu đang mở; hoặc
- tôi là chủ hồ sơ hoặc người lập và trạng thái hồ sơ đòi tôi hành động (C7, C10, C16, C17, P1, P3, P7, P8, Y2–Y7, Y10, Y11, Y14); hoặc
- việc giao cho **phòng** (phân công, phối hợp, mở khóa, yêu cầu chỉnh sửa hoặc hủy chờ BGĐ) và tôi có đúng quyền mà backend kiểm tra khi thực hiện.

**Tracking: Đang theo dõi.** Công việc thuộc nhóm này khi:
- tôi là người trình hoặc chủ hồ sơ, và lượt đang ở người hoặc phòng khác (bao gồm khách hàng đang ký hoặc phản hồi); hoặc
- tôi đã gửi một phối hợp hay đề nghị (hủy, chỉnh sửa, mở khóa, rút) đang chờ người khác.

**Completed: Đã hoàn tất.**
- Gồm các bước hoặc yêu cầu tôi đã quyết định, hoặc tôi đã gửi và đã có kết quả.
- Lấy trong **N ngày gần nhất** (đề xuất 30 ngày, cần xác nhận).

**Không đưa vào danh sách**
- Cập nhật hồ sơ không phát sinh trách nhiệm.
- Thông báo đơn thuần.
- Lượt duyệt đã `Withdrawn` / `Skipped` vì hồ sơ bị hủy hoặc rút: rời danh sách "cần xử lý", lịch sử vẫn giữ trong lượt duyệt.

**Đồng bộ trạng thái**
- Vì tổng hợp khi đọc, xử lý ở trang gốc thì lần tải sau phản ánh ngay.
- Frontend làm mới khi quay lại tab (dùng lại `useAutoRefresh`) và khi nhận sự kiện `APPROVALS_CHANGED`.

## 2.4. Quy tắc phân quyền

- Mỗi provider **dùng lại đúng hàm scope hoặc assignee mà API gốc đang dùng**, ví dụ `ContractReads` scope, `AssignmentRules`, `PaymentEligibility`, `ScopedPeriods`. Không viết điều kiện mới theo tên vai trò ở lớp tổng hợp.
- Inbox chỉ đọc. Mọi hành động điều hướng về trang gốc, nên dùng chung business logic và kiểm tra quyền phía backend.
  - Ngoại lệ duy nhất: **phản hồi phối hợp** ngay trong panel, vì hiện đã làm như vậy.
- Không mặc định GĐ hay Trưởng phòng thấy mọi việc. Chế độ "Việc của phòng" chỉ mở cho người là `ManagedDepartmentId`, và chỉ trong các nguồn mà backend hiện đã cấp phạm vi phòng.
- QTHT không thấy menu này.

## 2.5. Information Architecture và giao diện

Bám theo ảnh định hướng, điều chỉnh cho đúng dữ liệu:

```
Yêu cầu phối hợp                                            [Tải lại]
┌──────────────┬──────────────┬──────────────┬──────────────┐
│ Cần xử lý  12│ Sắp đến hạn 4│ Quá hạn     2│ Đang theo dõi 8│   ← bấm để lọc nhanh
└──────────────┴──────────────┴──────────────┴──────────────┘
┌ Cần tôi xử lý (12) │ Đang theo dõi │ Đã hoàn tất │ Tất cả ─────────────────┐
│ [🔍 Tìm mã hồ sơ, khách hàng, nội dung…........] [Loại hồ sơ ▾] [Bộ lọc]  │
├───────────── 38% ─────────────┬────────────────── 62% ──────────────────┤
│ CẦN CHÚ Ý                     │ Loại việc                  ● Quá hạn     │
│ ▣ HD-000125        Quá hạn    │ Tiêu đề hành động                        │
│   Rà soát pháp lý hợp đồng    │ Yêu cầu từ · Trách nhiệm xử lý           │
│   Kinh doanh → Pháp chế       │ ┌ Hồ sơ liên quan: mã, KH, phiên bản ─┐  │
│   Công ty …                   │ └ trạng thái hiện tại, [Mở hồ sơ ↗] ──┘  │
│ CÔNG VIỆC KHÁC                │ Tiến trình hồ sơ (theo loại hồ sơ)       │
│ ▣ BTT-…   …                   │ Nội dung cần xử lý                       │
│                               │ Lịch sử phối hợp (timeline)              │
│                               │              [Hành động chính →]         │
└───────────────────────────────┴──────────────────────────────────────────┘
```

**Thẻ tổng quan**
- 4 thẻ, mỗi thẻ là bộ lọc nhanh.
- Không hiện "Sắp đến hạn" hay "Quá hạn" cho loại việc không có hạn thật.
- Nếu tổng số việc có hạn bằng 0, hai thẻ này hiện 0, không giả lập.

**Tab:** Cần tôi xử lý (mặc định), Đang theo dõi, Đã hoàn tất, Tất cả. Thêm tab "Việc của phòng" cho Trưởng phòng nếu bạn đồng ý (câu hỏi Q6).

**Bộ lọc**
- Hàng chính: ô tìm kiếm và Loại hồ sơ.
- Nút Bộ lọc mở thêm: Loại việc, Phòng liên quan, Cần chú ý, Thời gian phát sinh.
- Bộ lọc giữ trên URL, nên quay lại vẫn còn.

**Danh sách bên trái**
- Chia 2 nhóm: "Cần chú ý" (quá hạn, sắp đến hạn, chờ lâu) và "Công việc khác".
- Mỗi dòng gồm: icon loại hồ sơ, mã, tiêu đề hành động, phòng gửi → phòng nhận, khách hàng, nhãn hạn.
- Màu chỉ đặt ở icon và nhãn, không tô cả thẻ.

**Panel chi tiết bên phải**
- Thông tin việc, hồ sơ liên quan có liên kết mở, tiến trình thực tế, nội dung, lịch sử phối hợp.
- Nút hành động lấy từ `primaryAction`.
- Với việc "Phản hồi phối hợp" thì có ô trả lời ngay trong panel.

**Responsive**
- Desktop: chia 2 cột.
- Dưới 1080px: danh sách chiếm toàn bộ, bấm một việc thì mở chi tiết dạng trang riêng `/phe-duyet/phoi-hop/:id`.

**Trạng thái giao diện**
- Skeleton khi tải.
- Empty theo tab, ví dụ "Bạn đã xử lý hết công việc…".
- "Không có kết quả" khi lọc.
- "Việc đã được người khác xử lý" khi `id` không còn: hiện thông báo và tải lại.
- Lỗi tải có nút "Thử lại".

## 2.6. Tiến trình theo loại hồ sơ (không dùng stepper cố định)

| Loại | Các bước (lấy từ snapshot `workflow.stages` nếu có) |
|---|---|
| Hợp đồng / phụ lục | Rà soát KD → Rà soát pháp lý → Phê duyệt PGĐ (→ TGĐ nếu ≥ 2 tỷ) → Ký công ty → KH ký |
| Bảng giá | KH xác nhận → Rà soát KD → Rà soát pháp lý → Phê duyệt → Gửi chính thức |
| Bảng thanh toán | Đối soát → Duyệt kế toán → Duyệt/ký BGĐ → Ký → Phát hành (đã dùng ở trang chi tiết) |
| Thanh lý / chấm dứt | Pháp chế + Khai thác → Kế toán → Phê duyệt BGĐ → Ký |
| Kỳ sản lượng | Chuẩn bị → Gửi xem xét → Khóa (→ Mở khóa → Khóa lại) |
| Phối hợp, đề nghị hủy, yêu cầu chỉnh sửa | Không có stepper; chỉ có timeline yêu cầu → phản hồi hoặc quyết định |

> Lưu ý: stepper trong ảnh định hướng ("Soạn thảo → Rà soát → Chỉnh sửa → Phê duyệt") **không khớp** quy trình thật. Chỉnh sửa là một nhánh quay lại tạo lượt mới, không phải một bước. Đề xuất dùng bảng trên.

## 2.7. API đề xuất

- `GET /api/v1/work-items?view=action|tracking|done|all&type=&kind=&department=&attention=&q=&page=&pageSize=20`
  - Trả về `{ items: WorkItem[], counts: { action, dueSoon, overdue, tracking }, total }`.
- `GET /api/v1/work-items/{id}`: chi tiết, gồm lịch sử phối hợp và tiến trình.
- `GET /api/v1/work-items/count`: dùng cho badge sidebar.
- Phối hợp, nếu dùng bảng mới: giữ nguyên các route hiện có (`/approvals/contracts/{id}/coordination…`, `/customer-coordination/…`) nhưng đọc và ghi bảng mới, có `Idempotency-Key` và khóa theo yêu cầu.

## 2.8. User flow chính

1. Người dùng nhận thông báo, hoặc thấy badge trên sidebar, rồi mở **Yêu cầu phối hợp**. Tab mặc định là Cần tôi xử lý.
2. Chọn một việc, panel phải hiện "cần làm gì" mà chưa cần mở hồ sơ.
3. Bấm hành động chính để sang đúng trang hoặc section gốc và xử lý bằng logic hiện có.
4. Quay lại thì danh sách tự tải lại: việc đã xong rời tab, số đếm giảm.
5. Với việc chỉ cần phản hồi (phối hợp): trả lời ngay trong panel, việc chuyển sang "Đã hoàn tất".

## 2.9. Kế hoạch triển khai đề xuất (sau khi bạn xác nhận)

| Bước | Nội dung | Kiểm chứng |
|---|---|---|
| 1 | Backend: `WorkInboxService` và provider cho **duyệt hợp đồng/bảng giá/thanh toán, ký, phối hợp hiện có** (dữ liệu đã đầy đủ nhất) | Test tích hợp theo từng vai trò: đúng việc, đúng phạm vi, không lộ việc ngoài quyền |
| 2 | Frontend: màn master-detail mới thay `CoordinationInboxPage`; badge sidebar; bỏ menu với QTHT | Build, test, kiểm tra trên trình duyệt từng vai trò |
| 3 | Thêm provider: đề nghị hủy/rút, thanh lý, gia hạn, yêu cầu chỉnh sửa/hủy thanh toán, sản lượng, mở khóa, việc suy ra của chủ hồ sơ | Như bước 1 |
| 4 | (Nếu duyệt) Bảng `coordination_request` và migrate dữ liệu cũ, sửa lỗi ghi trùng/ghi đè/không đóng/thông báo sai người | Test hồi quy kích hoạt lại khách hàng và rà soát pháp lý |
| 5 | (Tùy chọn) Dashboard dùng chung provider để bỏ các SQL trùng lặp | So sánh kết quả trước và sau |

## 2.10. Các điểm cần bạn xác nhận

| # | Câu hỏi | Đề xuất mặc định |
|---|---|---|
| Q1 | Chấp nhận kiến trúc "tổng hợp khi đọc", không tạo bảng task? | Có |
| Q2 | Tạo bảng `coordination_request` để thay lưu trong audit log (có migration dữ liệu)? | Có, làm ở bước 4 |
| Q3 | Việc giao cho **cả phòng** (phối hợp, mọi GĐ duyệt đề nghị hủy/chỉnh sửa/mở khóa) hiện ở "Cần tôi xử lý" của **mọi thành viên có quyền**? | Có, ghi rõ "Giao cho phòng …" |
| Q4 | "Sắp đến hạn" lấy ngưỡng bao nhiêu ngày? "Chờ lâu" giữ ngưỡng 3 ngày như dashboard? | 3 ngày cho cả hai |
| Q5 | Tab "Đã hoàn tất" lấy bao nhiêu ngày gần nhất? | 30 ngày |
| Q6 | Có thêm chế độ "Việc của phòng" cho Trưởng phòng không? | Có, chỉ trong phạm vi backend đã cấp |
| Q7 | Các việc chưa có cơ chế đóng (thông báo giá cho kế toán P9–P10, làm rõ hồ sơ tính phí K3): đưa vào dạng "theo dõi" hay **không đưa** cho đến khi có quy trình? | Không đưa; ghi nhận làm việc riêng |
| Q8 | Có giữ chức năng tạo phối hợp thủ công không? Hiện chỉ Pháp chế tạo được trong lúc rà soát. | Giữ như hiện tại, không mở rộng |
| Q9 | Các lỗi ở 1.1 và 1.5 có xử lý trong cùng đợt không? | Tách thành việc riêng, ưu tiên lỗi link `paymentChangeRequests` và dashboard BGĐ/TP_KTOAN |

**Người có thẩm quyền quyết định:** các câu Q2, Q3, Q7 và Q8 liên quan đến nghiệp vụ hoặc schema, cần người phụ trách nghiệp vụ hoặc kiến trúc phê duyệt, không chỉ quyết định về UI.

## Cập nhật 18/12/2026 (2): tab theo lĩnh vực

- Tab chính của màn Yêu cầu phối hợp chuyển thành lĩnh vực: Tất cả, Hợp đồng, Bảng giá, Bảng thanh toán, Sản lượng, Khu vực, Khách hàng. Chỉ hiện lĩnh vực có việc của người dùng (dữ liệu đã được backend lọc theo quyền).
- Trạng thái xử lý (Cần tôi xử lý / Đang theo dõi / Đã hoàn tất / Tất cả) chuyển thành bộ lọc, vẫn dùng tham số `tab`.
- Thêm nguồn `GET /contract-exits`: nhiệm vụ rà soát hủy ngang / chấm dứt của Pháp chế, Khai thác (xác nhận sản lượng và chi phí), Kế toán (xác nhận nghĩa vụ tài chính). Trang riêng và mục sidebar truy cập nhanh giữ nguyên.
