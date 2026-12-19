# Khách hàng – đặc tả và thành phần để vẽ sequence diagram

## Use case

| Mã | Tên | Sơ đồ đã có |
| --- | --- | --- |
| [SYS-CUS-01](SYS-CUS-01.md) | Tạo hồ sơ khách hàng | — |
| [SYS-CUS-02](SYS-CUS-02.md) | Cập nhật thông tin khách hàng | — |
| [SYS-CUS-03](SYS-CUS-03.md) | Tạm ngưng giao dịch với khách hàng | [SYS-CUS-03-tam-ngung-kh.puml](../../diagrams/sequence/customers/SYS-CUS-03-tam-ngung-kh.puml) |
| [SYS-CUS-04](SYS-CUS-04.md) | Kích hoạt lại khách hàng để tiếp tục giao dịch | [SYS-CUS-04-kich-hoat-kh.puml](../../diagrams/sequence/customers/SYS-CUS-04-kich-hoat-kh.puml) |
| [SYS-CUS-05](SYS-CUS-05.md) | Tìm khách hàng phục vụ công việc Kinh doanh | — |
| [SYS-CUS-06](SYS-CUS-06.md) | Xem thông tin và hồ sơ khách hàng để chuẩn bị giao dịch | — |
| [SYS-CUS-07](SYS-CUS-07.md) | Thay đổi mã số thuế có kiểm soát | — |
| [SYS-CUS-08](SYS-CUS-08.md) | Bổ sung người liên hệ của khách hàng | — |
| [SYS-CUS-09](SYS-CUS-09.md) | Cập nhật người liên hệ | — |
| [SYS-CUS-10](SYS-CUS-10.md) | Xóa người liên hệ | — |
| [SYS-CUS-11](SYS-CUS-11.md) | Đặt người liên hệ chính | — |
| [SYS-CUS-14](SYS-CUS-14.md) | Tra cứu hợp đồng và phụ lục của khách hàng | — |
| [SYS-CUS-15](SYS-CUS-15.md) | Truy vết thay đổi hồ sơ khách hàng | — |
| [SYS-CUS-16](SYS-CUS-16.md) | Hoàn thiện hồ sơ tính phí cho khách hàng tạm ngưng | — |
| [SYS-CUS-17](SYS-CUS-17.md) | Phản hồi yêu cầu phối hợp khi khách hàng tạm ngưng | — |

## Thành phần trong code

### Giao diện (`frontend/src/features`)

- `customers`: BillingDossierListPage, BillingDossierPage, ContractCustomerDetailPage, ContractCustomerListPage, CustomerDetailPage, CustomerEditPage, CustomerListPage, CustomerReactivatePage, CustomerSummaryPage, CustomerSuspendPage

### Service (`backend/src/QTKD.Application/Features`)

- `Customers`: BillingDossierService, CustomerContractLookupService, CustomerCoordinationService, CustomerDirectoryService, CustomerHistoryService, CustomerService, CustomerStatusPermissionsService, CustomerStatusService, CustomerSuspensionService

### Controller và API

**BillingDossierController**

- `GET /api/v1/billing-dossiers`
- `GET /api/v1/customers/{code}/billing-dossier`
- `PUT /api/v1/customers/{code}/billing-dossier/lines/{lineId:guid}`

**ContractCustomersController**

- `GET /api/v1/contract-customers`
- `GET /api/v1/contract-customers/{code}`
- `GET /api/v1/contract-customers/{code}/contracts`
- `GET /api/v1/contract-customers/{code}/contracts/{contractCode}/appendices`
- `POST /api/v1/contract-customers/{code}/supplement-requests`

**CustomerCoordinationController**

- `GET /api/v1/customer-coordination/inbox`
- `POST /api/v1/customer-coordination/{id:guid}/reply`

**CustomerHistoryController**

- `GET /api/v1/customers/{code}/history`
- `GET /api/v1/customers/{code}/history/{id:guid}`

**CustomersController**

- `GET /api/v1/customers/{code}/summary`
- `GET /api/v1/customers`
- `GET /api/v1/customers/status-decisions`
- `GET /api/v1/customers/form-options`
- `GET /api/v1/customers/tax-code-check`
- `GET /api/v1/customers/{code}`
- `POST /api/v1/customers`
- `PATCH /api/v1/customers/{code}`
- `GET /api/v1/customers/{code}/contacts`
- `GET /api/v1/customers/{code}/edit-context`
- `GET /api/v1/customers/{code}/receipts/{operation}`
- `POST /api/v1/customers/{code}/tax-code`
- `POST /api/v1/customers/{code}/contacts`
- `PUT /api/v1/customers/{code}/contacts/{id:guid}`
- `POST /api/v1/customers/{code}/contacts/{id:guid}/remove`
- `POST /api/v1/customers/{code}/contacts/primary`
- `GET /api/v1/customers/{code}/coordination`
- `GET /api/v1/customers/{code}/status-permissions`
- `GET /api/v1/customers/{code}/reactivation-context`
- `POST /api/v1/customers/{code}/reactivate`
- `GET /api/v1/customers/suspension-reason-groups`
- `GET /api/v1/customers/{code}/suspension-review`
- `POST /api/v1/customers/{code}/suspend`
- `GET /api/v1/customers/{code}/records/payments`
- `GET /api/v1/customers/{code}/records/{group}`
