# Hợp đồng và phụ lục – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-CTR-01](SYS-CTR-01.md) | Tạo hợp đồng | — |
| [SYS-CTR-02](SYS-CTR-02.md) | Xem danh sách hợp đồng/phụ lục theo quyền hạn | — |
| [SYS-CTR-03](SYS-CTR-03.md) | Chỉnh sửa hồ sơ hợp đồng/phụ lục hợp đồng | — |
| [SYS-CTR-04](SYS-CTR-04.md) | Trình duyệt hợp đồng / phụ lục hợp đồng | [SYS-CTR-04-trinh-duyet-hd-sprint2.puml](../../diagrams/sequence/contracts/SYS-CTR-04-trinh-duyet-hd-sprint2.puml), [SYS-CTR-04-trinh-duyet-hd.puml](../../diagrams/sequence/contracts/SYS-CTR-04-trinh-duyet-hd.puml) |
| [SYS-CTR-05](SYS-CTR-05.md) | Hủy hồ sơ dự thảo | — |
| [SYS-CTR-06](SYS-CTR-06.md) | Xem chi tiết hợp đồng/phụ lục | — |
| [SYS-CTR-07](SYS-CTR-07.md) | Rà soát hợp đồng/phụ lục | — |
| [SYS-CTR-08](SYS-CTR-08.md) | Rà soát pháp lý hợp đồng/phụ lục | — |
| [SYS-CTR-09](SYS-CTR-09.md) | Phê duyệt hợp đồng/phụ lục | — |
| [SYS-CTR-10](SYS-CTR-10.md) | Phân công người duyệt hồ sơ hợp đồng | [SYS-CTR-10-phan-cong-nguoi-duyet.puml](../../diagrams/sequence/contracts/SYS-CTR-10-phan-cong-nguoi-duyet.puml) |
| [SYS-CTR-11](SYS-CTR-11.md) | Theo dõi tiến độ và lịch sử phê duyệt hợp đồng | [SYS-CTR-11-theo-doi-tien-do-phe-duyet.puml](../../diagrams/sequence/contracts/SYS-CTR-11-theo-doi-tien-do-phe-duyet.puml) |
| [SYS-CTR-12](SYS-CTR-12.md) | Ký điện tử hợp đồng/phụ lục | — |
| [SYS-CTR-13](SYS-CTR-13.md) | Tạo phụ lục hợp đồng | — |
| [SYS-CTR-14](SYS-CTR-14.md) | Thông báo hợp đồng bị ảnh hưởng khi khu vực tạm ngưng | — |
| [SYS-CTR-15](SYS-CTR-15.md) | Rút hợp đồng đã trình nhưng chưa được rà soát | — |
| [SYS-CTR-16](SYS-CTR-16.md) | Đề nghị hủy hợp đồng chưa ký | — |
| [SYS-CTR-17](SYS-CTR-17.md) | Đề xuất hủy ngang hợp đồng | — |
| [SYS-CTR-18](../../archive/specs-cu/contracts/SYS-CTR-18.md) | Lập hồ sơ chấm dứt hợp đồng trước thời hạn | — |
| [SYS-CTR-19](SYS-CTR-19.md) | Rà soát và xác nhận căn cứ, nghĩa vụ pháp lý | — |
| [SYS-CTR-20](SYS-CTR-20.md) | Rà soát và xác nhận sản lượng, chi phí vận hành | — |
| [SYS-CTR-21](SYS-CTR-21.md) | Rà soát và xác nhận nghĩa vụ tài chính | — |
| [SYS-CTR-22](SYS-CTR-22.md) | Theo dõi hợp đồng sắp hết hạn | — |
| [SYS-CTR-23](SYS-CTR-23.md) | Đề xuất gia hạn hợp đồng | — |
| [SYS-CTR-24](SYS-CTR-24.md) | Xử lý hợp đồng không được gia hạn | — |
| [SYS-CTR-25](SYS-CTR-25.md) | Gán khu vực thực hiện cho hợp đồng/phụ lục | — |
| [SYS-CTR-26](SYS-CTR-26.md) | Phân công người xử lý hồ sơ hủy ngang/chấm dứt | — |
| [SYS-CTR-27](SYS-CTR-27.md) | Trình duyệt và ký văn bản hủy ngang/chấm dứt | — |
| [SYS-CTR-28](SYS-CTR-28.md) | Phối hợp phòng ban khi rà soát pháp lý hợp đồng/phụ lục | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `contracts`: AppendixCreatePage, AppendixDetailPage, AppendixEditPage, ApprovalAssignmentPage, ApprovalInboxPage, ContractAreasPage, ContractCreatePage, ContractDetailPage, ContractEditPage, ContractListPage, ContractProgressPage, ContractReviewPage, RenewalProposalFormPage, RenewalProposalPage, SigningCreatePage, SigningInboxPage, SigningProgressPage

### Service (`backend/src/QTKD.Application/Features`)

- `Contracts`: AppendixService, ContractAreaService, ContractCancellationService, ContractFileService, ContractManagementService, ContractRenewalService, ContractService, ContractVolumeService, ContractWithdrawalService, EffectiveContractService
- `ContractApprovals`: ApprovalAssignmentService, ContractApprovalEngine, ContractApprovalService, ContractCoordinationService
- `ContractExits`: ContractExitService
- `Signatures`: SigningService
- `Workflows`: WorkflowEngine

### Controller và API

**ApprovalAssignmentsController**

- `GET /api/v1/approvals/assignments`
- `GET /api/v1/approvals/contracts/{id:guid}/candidates`
- `GET /api/v1/approvals/assignments/workload`
- `POST /api/v1/approvals/contracts/{id:guid}/assignment`

**ContractApprovalsController**

- `GET /api/v1/approvals/inbox`
- `GET /api/v1/approvals/contracts/{id:guid}`
- `POST /api/v1/approvals/contracts/{id:guid}/accept`
- `POST /api/v1/approvals/contracts/{id:guid}/decisions`
- `POST /api/v1/approvals/contracts/{id:guid}/sign-approval`
- `POST /api/v1/approvals/contracts/{id:guid}/handoff`
- `POST /api/v1/approvals/contracts/{id:guid}/pending-task/retry`

**ContractCoordinationController**

- `GET /api/v1/approvals/coordination-inbox`
- `GET /api/v1/approvals/contracts/{id:guid}/coordination`
- `POST /api/v1/approvals/contracts/{id:guid}/coordination`
- `POST /api/v1/approvals/contracts/{id:guid}/coordination/{coordinationId:guid}/reply`

**AppendicesController**

- `GET /api/v1/appendices/{code}/submit-check`
- `POST /api/v1/appendices/{code}/submit`
- `POST /api/v1/appendices/{code}/resubmit-withdrawn`
- `GET /api/v1/appendices`
- `GET /api/v1/appendices/{code}`
- `GET /api/v1/appendices/api/v1/contracts/{parentCode}/appendix-options`
- `POST /api/v1/appendices/api/v1/contracts/{parentCode}/appendices`
- `PUT /api/v1/appendices/{code}`
- `POST /api/v1/appendices/{code}/cancel`
- `POST /api/v1/appendices/{code}/attachments`
- `DELETE /api/v1/appendices/{code}/attachments/{id:guid}`
- `GET /api/v1/appendices/{code}/attachments/{id:guid}`

**ContractAreasController**

- `GET /api/v1/contract-areas`
- `PUT /api/v1/contract-areas/{code}`

**ContractExitsController**

- `GET /api/v1/contract-exits`
- `GET /api/v1/contract-exits/options/{contractCode}`
- `GET /api/v1/contract-exits/{code}`
- `POST /api/v1/contract-exits`
- `PUT /api/v1/contract-exits/{code}`
- `POST /api/v1/contract-exits/{code}/submit`
- `POST /api/v1/contract-exits/{code}/approval`
- `GET /api/v1/contract-exits/{code}/candidates/{stage}`
- `GET /api/v1/contract-exits/{code}/basis/{stage}`
- `POST /api/v1/contract-exits/{code}/tasks/{stage}/actions`
- `POST /api/v1/contract-exits/{code}/negotiations/{id:guid}`
- `POST /api/v1/contract-exits/{code}/attachments`
- `GET /api/v1/contract-exits/{code}/context`
- `GET /api/v1/contract-exits/{code}/contract-files/{id:guid}`
- `GET /api/v1/contract-exits/{code}/attachments/{id:guid}`

**ContractsController**

- `GET /api/v1/contracts/form-options`
- `GET /api/v1/contracts/filter-options`
- `GET /api/v1/contracts`
- `GET /api/v1/contracts/{code}`
- `GET /api/v1/contracts/{code}/locked-volumes`
- `POST /api/v1/contracts`
- `PUT /api/v1/contracts/{code}`
- `GET /api/v1/contracts/{code}/submit-check`
- `POST /api/v1/contracts/{code}/submit`
- `POST /api/v1/contracts/{code}/cancel`
- `POST /api/v1/contracts/{code}/cancellation-requests`
- `POST /api/v1/contracts/{code}/cancellation-requests/{id:guid}/decision`
- `POST /api/v1/contracts/{code}/attachments`
- `DELETE /api/v1/contracts/{code}/attachments/{id:guid}`
- `GET /api/v1/contracts/{code}/attachments/{id:guid}`

**DocumentLifecycleController**

- `GET /api/v1/documents/{code}/lifecycle`
- `GET /api/v1/documents/{code}/withdrawals`
- `POST /api/v1/documents/{code}/withdrawals`
- `POST /api/v1/documents/{code}/withdrawals/{id:guid}/decision`
- `POST /api/v1/documents/{code}/cancellation-requests`
- `POST /api/v1/documents/{code}/cancellation-requests/{id:guid}/decision`

**EffectiveContractsController**

- `GET /api/v1/contracts/{code}/effective`

**RenewalsController**

- `GET /api/v1/contracts/{code}/renewal`
- `POST /api/v1/contracts/{code}/renewal-proposals`
- `POST /api/v1/contracts/{code}/non-renewal`
- `POST /api/v1/contracts/{code}/end-notices`
- `GET /api/v1/renewal-proposals/pending`
- `GET /api/v1/renewal-proposals/{code}`
- `PUT /api/v1/renewal-proposals/{code}`
- `POST /api/v1/renewal-proposals/{code}/cancel`
- `POST /api/v1/renewal-proposals/{code}/decide`
- `POST /api/v1/renewal-proposals/{code}/appendix`
- `GET /api/v1/renewal-proposals/{code}/files/{fileId:guid}`

**SigningController**

- `GET /api/v1/contracts/{code}/signing-sessions`
- `GET /api/v1/contracts/{code}/signing-sessions/progress`
- `GET /api/v1/contracts/{code}/signing-sessions/{id:guid}/signed-file`
- `GET /api/v1/contracts/{code}/signing-sessions/company-signers`
- `GET /api/v1/contracts/{code}/signing-sessions/form-options`
- `POST /api/v1/contracts/{code}/signing-sessions`
- `POST /api/v1/contracts/{code}/signing-sessions/{id:guid}/retry`
- `POST /api/v1/contracts/{code}/signing-sessions/{id:guid}/cancel`
- `GET /api/v1/signing/public/{token}`
- `GET /api/v1/signing/public/{token}/data`
- `POST /api/v1/signing/public/{token}/sign`
- `POST /api/v1/signing/public/{token}/decline`

**SigningInboxController**

- `GET /api/v1/signing-inbox`
- `GET /api/v1/signing-inbox/{id:guid}/link`
