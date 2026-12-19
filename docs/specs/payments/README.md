# Bảng thanh toán – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-PAY-01](../../archive/specs-cu/payments/SYS-PAY-01.md) | Lập bảng thanh toán | — |
| [SYS-PAY-02](SYS-PAY-02.md) | Đối soát sản lượng | — |
| [SYS-PAY-03](../../archive/specs-cu/payments/SYS-PAY-03.md) | Đối soát đơn giá và số liệu | — |
| [SYS-PAY-04](../../archive/specs-cu/payments/SYS-PAY-04.md) | Trình duyệt bảng thanh toán | — |
| [SYS-PAY-05](../../archive/specs-cu/payments/SYS-PAY-05.md) | Duyệt bảng thanh toán | — |
| [SYS-PAY-07](../../archive/specs-cu/payments/SYS-PAY-07.md) | Ký bảng thanh toán | — |
| [SYS-PAY-09](../../archive/specs-cu/payments/SYS-PAY-09.md) | Phát hành bảng thanh toán | — |
| [SYS-PAY-12](../../archive/specs-cu/payments/SYS-PAY-12.md) | Hủy bảng thanh toán | — |
| [SYS-PAY-13](../../archive/specs-cu/payments/SYS-PAY-13.md) | Duyệt yêu cầu hủy bảng thanh toán | — |
| [SYS-PAY-14](../../archive/specs-cu/payments/SYS-PAY-14.md) | Chỉnh sửa bảng thanh toán | — |
| [SYS-PAY-16](../../archive/specs-cu/payments/SYS-PAY-16.md) | Phân công phê duyệt bảng thanh toán | — |
| [SYS-PAY-17](../../archive/specs-cu/payments/SYS-PAY-17.md) | Tra cứu bảng thanh toán | — |
| [SYS-PAY-18](../../archive/specs-cu/payments/SYS-PAY-18.md) | Duyệt yêu cầu chỉnh sửa bảng thanh toán | — |
| [SYS-PAY-19](../../archive/specs-cu/payments/SYS-PAY-19.md) | Yêu cầu chỉnh sửa bảng thanh toán | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `payments`: AccountingPaymentsPage, PaymentApprovalInboxPage, PaymentAssignmentQueuePage, PaymentCancellationDetailPage, PaymentCancellationListPage, PaymentCancellationRequestsPage, PaymentCreatePage, PaymentDetailPage, PaymentEditPage, PaymentListPage, PaymentLookupPage, PaymentReconcilePage, PaymentRevisionPage, PaymentRevisionRequestsPage, PaymentRevisionReviewPage, PaymentWorkflowPage, VolumeQueuePage, VolumeReviewPage

### Service (`backend/src/QTKD.Application/Features`)

- `Payments`: PaymentApprovalService, PaymentCancellationService, PaymentIssueService, PaymentRevisionService, PaymentService, PaymentSigningService, PaymentWorkflowService

### Controller và API

**PaymentApprovalSigningController**

- `POST /api/v1/payments/{code}/sign-approval`
- `GET /`
- `POST /`

**PaymentReconciliationsController**

- `GET /api/v1/payments/{code}/reconciliation`
- `POST /api/v1/payments/{code}/reconciliation/price-confirm`
- `POST /api/v1/payments/{code}/reconciliation/price-mismatch`
- `POST /api/v1/payments/{code}/reconciliation/send`
- `GET /api/v1/payments/{code}/reconciliation/export`
- `POST /api/v1/payments/{code}/reconciliation/customer-response`
- `GET /api/v1/payments/{code}/reconciliation/customer-response/{id:guid}/document`
- `POST /api/v1/payments/{code}/reconciliation/complete`

**PaymentRevisionDecisionsController**

- `GET /api/v1/payment-revision-requests`
- `GET /api/v1/payment-revision-requests/{code}`
- `POST /api/v1/payment-revision-requests/{code}/{id:guid}/decision`
- `GET /api/v1/payment-revision-requests/{code}/{id:guid}/file`

**PaymentRevisionRequestsController**

- `GET /api/v1/payments/{code}/revision-requests`
- `POST /api/v1/payments/{code}/revision-requests`
- `POST /api/v1/payments/{code}/revision-requests/{id:guid}/withdraw`
- `POST /api/v1/payments/{code}/revision-requests/adjustment`
- `GET /api/v1/payments/{code}/revision-requests/{id:guid}/file`

**PaymentStatementsController**

- `GET /api/v1/payment-statements`
- `GET /api/v1/payment-statements/cancellation-requests`
- `GET /api/v1/payment-statements/{id:guid}`
- `POST /api/v1/payment-statements/{id:guid}/cancellation-requests`
- `POST /api/v1/payment-statements/{id:guid}/cancellation-requests/{requestId:guid}/decision`

**PaymentWorkflowController**

- `GET /api/v1/payments/lookup`
- `GET /api/v1/payments/lookup/{id:guid}`
- `GET /api/v1/payments/{id:guid}/approval-rounds/{round:guid}`
- `GET /api/v1/payments/{id:guid}/files/{file:guid}`
- `GET /api/v1/payments/assignments`
- `GET /api/v1/payments/{id:guid}/assignments`
- `POST /api/v1/payments/{id:guid}/assignments`
- `GET /api/v1/payments/{id:guid}/signing/options`
- `POST /api/v1/payments/{id:guid}/signing`
- `GET /api/v1/payments/{id:guid}/signing/{session:guid}/company-preview`
- `POST /api/v1/payments/{id:guid}/signing/{session:guid}/company-link`
- `POST /api/v1/payments/{id:guid}/signing/{session:guid}/company-sign`
- `POST /api/v1/payments/{id:guid}/signing/{session:guid}/retry-invitation`

**PaymentsController**

- `GET /api/v1/payments`
- `GET /api/v1/payments/options`
- `POST /api/v1/payments/check`
- `POST /api/v1/payments`
- `GET /api/v1/payments/approvals/inbox`
- `GET /api/v1/payments/{code}`
- `POST /api/v1/payments/{code}/calculate`
- `GET /api/v1/payments/{code}/submit-preview`
- `POST /api/v1/payments/{code}/submit`
- `POST /api/v1/payments/{code}/decisions`
- `GET /api/v1/payments/{code}/issue-preview`
- `POST /api/v1/payments/{code}/issue`
- `POST /api/v1/payments/{code}/issue-delivery/retry`
- `GET /api/v1/payments/{code}/signed-file`
- `GET /api/v1/payments/{code}/edit`
- `POST /api/v1/payments/{code}/edit`
- `POST /api/v1/payments/{code}/source-review`
- `POST /api/v1/payments/{code}/volume-reconciliation`

**PublicPaymentResponseController**

- `GET /`
- `POST /`

**PublicPaymentSigningController**

- `GET /ky/bang-thanh-toan/{key}`
- `POST /ky/bang-thanh-toan/{key}/sign`
- `POST /ky/bang-thanh-toan/{key}/decline`
- `GET /public/{session:guid}/{token}`
- `GET /company/{session:guid}/{token}`
- `POST /company/{session:guid}/{token}/sign`
- `POST /public/{session:guid}/{token}/sign`
- `POST /public/{session:guid}/{token}/decline`
- `POST /public/{session:guid}/{token}`
- `POST /{session:guid}/callback`

**VolumeReconciliationsController**

- `GET /api/v1/payments/volume-reconciliations`
- `GET /api/v1/payments/volume-reconciliations/{code}`
- `POST /api/v1/payments/volume-reconciliations/{code}/confirm`
- `POST /api/v1/payments/volume-reconciliations/{code}/discrepancy`
