# Sequence diagram — Các use case quản lý hợp đồng đã thực hiện

Tài liệu gồm **6 use case**: SYS-CTR-01, SYS-CTR-02, SYS-CTR-03, SYS-CTR-05, SYS-CTR-06 và US-CTR-19. Mỗi sơ đồ bắt đầu khi tác nhân mở chức năng và thể hiện luồng cơ bản, nhánh thay thế, ngoại lệ và hậu điều kiện. Không tách xác thực, CSRF, transaction, idempotency hoặc quản lý tệp thành use case riêng.

Phạm vi không gồm trình duyệt SYS-CTR-04, rà soát/phê duyệt nội dung hợp đồng SYS-CTR-07..11, phụ lục, đăng nhập/đăng xuất, nghiệp vụ ký hoặc gửi email. Các điểm tích hợp sẵn có chỉ được thể hiện khi cần cho use case hợp đồng.

## Quy ước đọc

- Tiền điều kiện chung: các tác nhân đã đăng nhập, có phiên hợp lệ và quyền tương ứng. `API` gộp pipeline xác thực/policy, filter CSRF và `ContractsController`. `CurrentActor` lấy tài khoản Active, vai trò, phòng ban và phòng quản lý trước khi gọi Service. Adapter này hiện đọc qua `PgDatabase`, tách với Repository hợp đồng.
- `Service` là `ContractService` gồm các phần Management, Cancellation và File. `Repository` là `ContractRepository`, triển khai `IContractRepository` và `IContractManagementRepository`. `DB` là PostgreSQL truy cập qua EF Core `QtkdDbContext`.
- Mọi route có tiền tố `/api/v1`. GET cần `contracts.view`. Tạo/sửa/hủy Nháp/gửi đề nghị/thêm-xóa tệp cần thêm `contracts.create`. Quyết định hủy cần thêm `approvals.approve`.
- Request ghi cần `X-QTKD-CSRF: 1` và `Origin` hợp lệ. `POST` nghiệp vụ và `DELETE` tệp cần `Idempotency-Key`. `PUT` sửa nội dung dùng `baseVersion`, không dùng key.
- Các nhánh `break` kết thúc lần thực hiện tương ứng, không chạy các bước còn lại. `loop` biểu diễn người dùng tiếp tục sau lỗi có thể sửa hoặc thao tác ở cấp quyết định kế tiếp. Người dùng có thể kết thúc ở nhánh lỗi thay vì thử lại.
- Một transaction ghi chỉ thành công khi dữ liệu nghiệp vụ, audit và response idempotency cùng commit. Khi lỗi trước commit, transaction rollback. Transaction thêm/xóa tệp độc lập với transaction lưu nội dung.
- Với key đã lưu: cùng payload trả response `replayed=true`, không chạy lại ghi dữ liệu, và kiểm tra lại phạm vi xem hồ sơ. Khác payload trả `409 IDEMPOTENCY_CONFLICT`. Request ghi mới giữ key trong transaction trước khi ghi nghiệp vụ. Khi key trùng do cạnh tranh, Repository rollback và đọc lại kết quả đã lưu.

## 1. SYS-CTR-01 — Tạo hồ sơ hợp đồng

**Nguồn:** US-CTR-01. **Tác nhân:** Nhân viên Kinh doanh. **Hậu điều kiện thành công:** một hợp đồng `Draft`, người tạo là người phụ trách, có audit tạo. Tệp có thể bổ sung sau khi có mã hồ sơ.

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên Kinh doanh
    participant FE as ContractCreatePage / ContractDetailPage
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core
    participant FS as ContractFileStorage

    NV->>FE: Mở Hợp đồng và chọn Tạo hợp đồng
    FE->>API: GET /contracts/form-options với Bearer token
    API->>API: Kiểm tra phiên, contracts.view và lấy Actor
    break E1 — Không có phiên, quyền hoặc Actor hợp lệ
        API-->>FE: 401 / 403
        FE-->>NV: Từ chối truy cập, không tạo hồ sơ
    end
    API->>S: Options(actor)
    S->>R: CatalogAsync()
    R->>DB: Đọc khách hàng Active, dịch vụ và cây khu vực
    DB-->>R: Danh mục
    R-->>S: ContractCatalog
    S->>S: Lọc khu vực Active và toàn bộ tổ tiên Active<br/>Bổ sung mẫu tham khảo, loại hợp đồng
    S-->>API: Options
    API-->>FE: Danh mục và biểu mẫu
    break E5 — Không tải được danh mục
        API-->>FE: Lỗi tải
        FE-->>NV: Báo lỗi, không cho lưu với danh mục chưa tải được
    end
    NV->>FE: Tìm khách hàng đã có trong danh mục
    alt A1 — Không tìm thấy khách hàng
        FE-->>NV: Không có kết quả, cho đổi từ khóa
        break Người dùng dừng tìm kiếm
            NV->>FE: Rời chức năng tạo
            FE-->>NV: Không tạo hợp đồng
        end
        NV->>FE: Đổi từ khóa và chọn khách hàng hợp lệ
    else Tìm thấy khách hàng
        NV->>FE: Chọn khách hàng
    end
    FE-->>NV: Điền tên, mã số thuế, địa chỉ, liên hệ từ danh mục
    alt Lập từ mẫu
        NV->>FE: Chọn mẫu hợp đồng
        FE-->>NV: Nạp nội dung và điều khoản mẫu để hoàn thiện
    else A2 — Lập dự thảo mới
        NV->>FE: Chọn dự thảo mới
        FE-->>NV: Biểu mẫu cho tự nhập nội dung, không gắn mã mẫu
    end
    loop Nhập và lưu đến khi thành công hoặc người dùng kết thúc
        NV->>FE: Nhập thông tin, hiệu lực, giá trị, nội dung<br/>Thêm dịch vụ và chọn khu vực thực hiện
        NV->>FE: Bấm Lưu nháp
        FE->>FE: Validate và chặn bấm lưu lặp
        alt E3/E4 — Thiếu thông tin, thiếu khu vực hoặc giá trị/ngày sai
            FE-->>NV: Chỉ rõ trường và từng hạng mục lỗi, giữ dữ liệu để sửa
        else Dữ liệu FE hợp lệ
            FE->>API: POST /contracts với draft, key và header CSRF
            API->>API: Kiểm tra contracts.create, phiên, Actor và CSRF
            break E1 — Không đủ quyền ghi hoặc phiên/CSRF không hợp lệ
                API-->>FE: 401 / 403
                FE-->>NV: Không tạo hồ sơ
            end
            API->>S: Create(actor, draft, key)
            S->>S: Kiểm tra SalesStaff, key và ContractValidator
            break E1 — Vai trò không phải SalesStaff
                S-->>API: 403 FORBIDDEN
                API-->>FE: Từ chối tạo, không ghi dữ liệu
            end
            S->>R: IdempotentAsync(actor, create, key, draft, action)
            alt Retry cùng key và payload đã commit
                R-->>S: Response replay sau kiểm tra key
                S->>R: FindAsync(actor, code) kiểm tra lại phạm vi
                R-->>S: Hồ sơ còn được xem hoặc NOT_FOUND
            else E5 — Key cũ nhưng payload khác
                R-->>S: 409 IDEMPOTENCY_CONFLICT
            else Yêu cầu mới
                R->>DB: BEGIN, giữ key, khóa chia sẻ dữ liệu tham chiếu
                DB-->>R: Khách hàng, dịch vụ và chuỗi khu vực
                R-->>S: References
                S->>S: Kiểm tra mẫu, khách hàng Active, dịch vụ tồn tại,<br/>khu vực bắt buộc và trạng thái các khu vực cha
                alt E2/E3/E4 — Tham chiếu hoặc dữ liệu không còn hợp lệ
                    S-->>R: Lỗi, không thực hiện lưu
                    R->>DB: ROLLBACK
                    S-->>API: 422 VALIDATION / 409 CUSTOMER_INACTIVE hoặc AREA_INACTIVE
                    API-->>FE: Lỗi kèm trường hoặc hạng mục cần sửa
                else Hợp lệ
                    S->>R: SaveDraftAsync rồi Changed(CONTRACT_CREATED)
                    R->>DB: INSERT contract Draft, owner = actor, version = 1<br/>INSERT hạng mục và audit, lưu response chống trùng
                    alt E5 — Lỗi ghi trước commit
                        R->>DB: ROLLBACK
                        R-->>S: Lỗi lưu, không có hồ sơ dở dang
                    else Ghi thành công
                        R->>DB: COMMIT
                        R-->>S: contract và replayed = false
                    end
                end
            end
            S-->>API: Kết quả tạo hoặc lỗi
            API-->>FE: Response
            alt Nhận được hồ sơ thành công
                FE->>FE: Cache hồ sơ, chuyển tới chi tiết
                FE-->>NV: Tạo hợp đồng thành công, hiển thị mã và trạng thái Nháp
            else Chưa nhận kết quả thành công
                FE-->>NV: Giữ dữ liệu, hiển thị lỗi hoặc cho thử lại cùng yêu cầu
            end
        end
    end
    opt A3 — Sau khi đã tạo thành công, người dùng bổ sung tệp
        NV->>FE: Chọn tệp tại hồ sơ đã có mã
        FE->>API: POST /contracts/{code}/attachments<br/>file, baseVersion, key, CSRF
        API->>S: Upload(actor, code, version, stream, key)
        S->>S: Kiểm tra tên, đuôi, kích thước lớn hơn 0 và tối đa 20 MiB
        break Tệp không hợp lệ hoặc ghi blob thất bại
            S-->>API: INVALID_FILE hoặc lỗi lưu tệp
            API-->>FE: Thêm tệp thất bại, hồ sơ Draft đã tạo vẫn tồn tại
        end
        S->>FS: StageAsync, tính fingerprint SHA-256
        FS-->>S: Blob theo khóa GUID và fingerprint
        S->>R: Transaction chống trùng, LockAsync và kiểm tra Editable
        R->>DB: Khóa hồ sơ, kiểm tra owner, Draft/RevisionRequested,<br/>baseVersion và không có đề nghị hủy chờ
        alt Được phép thêm tệp
            S->>R: AddFileAsync và Changed(CONTRACT_FILE_ADDED)
            R->>DB: INSERT attachment, version++, audit, response rồi COMMIT
            R-->>S: Hồ sơ có tệp
            S-->>API: contract mới
            API-->>FE: Thành công
            FE-->>NV: Cập nhật tệp và version, hợp đồng vẫn Draft
        else Bị từ chối hoặc transaction lỗi trước ghi xong nghiệp vụ
            R->>DB: ROLLBACK nếu đã mở transaction
            S->>FS: Discard blob vừa stage
            S-->>API: NOT_OWNER / STATUS / CONFLICT / CANCELLATION_PENDING hoặc lỗi ghi
            API-->>FE: Thêm tệp thất bại, không hoàn tác việc tạo Draft trước đó
        end
    end
    NV->>FE: Mở lại hồ sơ để kiểm tra và kết thúc
    Note over FE,DB: Hợp đồng Draft được lưu bền vững, không tự tạo lượt duyệt<br/>Upload replay bỏ blob stage mới, không thêm metadata lần nữa
```

## 2. SYS-CTR-02 — Xem danh sách hợp đồng theo quyền

**Nguồn:** US-CTR-02 AC-01..04, AC-06. **Tác nhân:** người có quyền xem phân hệ. **Hậu điều kiện:** chỉ trả hồ sơ thuộc phạm vi; tra cứu không làm đổi dữ liệu.

```mermaid
sequenceDiagram
    autonumber
    actor U as Người dùng có quyền
    participant FE as ContractListPage
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core

    U->>FE: Mở danh sách Hợp đồng
    FE->>API: GET /contracts/filter-options và GET /contracts với query hiện tại
    API->>API: Kiểm tra phiên, contracts.view và lấy Actor cho mỗi request
    break E1 — Không được truy cập phân hệ
        API-->>FE: 401 / 403
        FE-->>U: Từ chối truy cập, không hiển thị dữ liệu hợp đồng
    end
    API->>S: Filters(actor) và List(actor, query)
    S->>S: Kiểm tra vai trò và tham số query
    break Query không hợp lệ
        S-->>API: 422 VALIDATION
        API-->>FE: Báo tham số tìm kiếm hoặc phân trang không hợp lệ
        FE-->>U: Kết thúc lần tra cứu lỗi, có thể sửa điều kiện
    end
    S->>R: FiltersAsync và ListAsync
    alt A1 — SalesStaff
        R->>R: Scoped(actor): OwnerId = actor.Id
    else A2 — SalesManager có phòng đang quản lý
        R->>R: Scoped(actor): OwningDepartmentId = phòng quản lý
    else A3 — Pháp chế hoặc BGĐ
        R->>R: Scoped(actor): có bước duyệt hoặc đề nghị hủy được giao
    else Vai trò không có phạm vi hợp lệ
        R->>R: Không có hồ sơ được phép trả về
    end
    R->>DB: Lấy bộ lọc trong phạm vi, áp keyword/status/type/areaCode<br/>COUNT, sắp xếp, phân trang, đọc areaCodes
    alt E4 — Lỗi truy xuất danh sách hoặc bộ lọc
        DB-->>R: Lỗi dữ liệu
        R-->>S: Lỗi truy xuất
        S-->>API: Lỗi
        API-->>FE: Không tải thành công
        FE-->>U: Hiện lỗi, cho thử lại hoặc kết thúc<br/>Không dùng dữ liệu chưa tải thành công như kết quả mới
    else Truy xuất thành công
        DB-->>R: Filters, total và items
        R-->>S: ContractFilters và ContractPage
        S-->>API: Bộ lọc và danh sách kèm scope/page/size
        API-->>FE: Response thành công
        FE-->>U: Hiện mã, tiêu đề, khách hàng, loại, hiệu lực,<br/>trạng thái và người phụ trách
    end
    loop Người dùng tiếp tục tra cứu hoặc thử lại sau lỗi tải
        alt Nhập điều kiện hoặc đổi trang
            U->>FE: Tìm từ khóa, lọc khu vực/trạng thái/loại hoặc đổi trang
        else A4 — Không nhập điều kiện
            U->>FE: Giữ danh sách trong phạm vi hiện tại
        else Thử lại lỗi tải
            U->>FE: Bấm thử lại
        end
        FE->>API: GET /contracts với query mới, tải lại bộ lọc nếu cần
        API->>S: List(actor, query)
        S->>R: ListAsync(actor, query)
        R->>DB: Áp lại Scoped trước mọi điều kiện, COUNT và phân trang
        DB-->>R: Kết quả hoặc lỗi truy xuất
        R-->>S: Kết quả
        S-->>API: Response
        API-->>FE: Response
        alt A5 — Không có kết quả phù hợp
            FE-->>U: Danh sách rỗng, cho xóa/đổi bộ lọc hoặc kết thúc
        else Tải thành công và có kết quả
            FE-->>U: Hiện kết quả mới và điều kiện đang áp dụng
        else E4 — Tải lại thất bại
            FE-->>U: Báo lỗi, cho thử lại hoặc kết thúc
        end
    end
    alt A6 — Chỉ xem danh sách
        U->>FE: Rời danh sách, không chọn hồ sơ
        FE-->>U: Kết thúc tra cứu, không thay đổi dữ liệu
    else Chọn hợp đồng
        U->>FE: Chọn một dòng hợp đồng
        FE->>API: GET /contracts/{code}
        API->>S: Get(actor, code)
        S->>R: FindAsync(actor, code)
        R->>DB: Kiểm tra lại hồ sơ trong Scoped(actor), đọc chi tiết
        alt E3 — Không tồn tại hoặc không còn trong phạm vi
            DB-->>R: Không có hồ sơ
            R-->>S: null
            S-->>API: 404 NOT_FOUND
            API-->>FE: Không tìm thấy hồ sơ được phép truy cập
            FE-->>U: Cho quay lại danh sách, không cung cấp nội dung hồ sơ
        else E4 — Không đọc được chi tiết
            DB-->>R: Lỗi truy xuất
            R-->>S: Lỗi
            S-->>API: Lỗi
            API-->>FE: Không tải được chi tiết
            FE-->>U: Thử lại hoặc quay về danh sách
        else Được phép xem và đọc thành công
            DB-->>R: ContractRecord
            R-->>S: Hồ sơ
            S-->>API: Chi tiết trong phạm vi
            API-->>FE: contract
            FE-->>U: Mở chi tiết đúng hồ sơ, kết thúc tra cứu danh sách
        end
    end
```

## 3. SYS-CTR-03 — Chỉnh sửa hợp đồng

**Nguồn:** US-CTR-16, chỉ hợp đồng. **Tác nhân:** SalesStaff phụ trách hồ sơ. **Tiền điều kiện:** `Draft` hoặc `RevisionRequested`, không có đề nghị hủy chờ. **Hậu điều kiện:** lưu dữ liệu mới và audit, giữ trạng thái hồ sơ; không tự trình lại.

```mermaid
sequenceDiagram
    autonumber
    actor NV as Người phụ trách hợp đồng
    participant FE as ContractDetailPage / ContractEditPage
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core
    participant FS as ContractFileStorage

    NV->>FE: Mở chi tiết hợp đồng từ danh sách
    FE->>API: GET /contracts/{code}
    API->>S: Get(actor, code) sau kiểm tra phiên/quyền
    S->>R: FindAsync theo phạm vi
    R->>DB: Đọc hồ sơ và yêu cầu chỉnh sửa hiện có
    DB-->>R: Hồ sơ hoặc không có dữ liệu được phép xem
    R-->>S: Kết quả
    S-->>API: Chi tiết hoặc lỗi
    API-->>FE: Response
    break E1 — Không có quyền xem hoặc không có hồ sơ trong phạm vi
        FE-->>NV: Từ chối truy cập, kết thúc không sửa
    end
    opt A1 — Hồ sơ RevisionRequested
        FE-->>NV: Hiện nội dung/lý do/người yêu cầu chỉnh sửa được phép xem
        NV->>FE: Đọc yêu cầu cần đáp ứng
    end
    NV->>FE: Chọn Chỉnh sửa
    FE->>FE: Kiểm tra quyền, owner, trạng thái và đề nghị hủy đang chờ
    break E1/E2 — FE xác định không được sửa
        FE-->>NV: Không cung cấp thao tác sửa, hiện trạng thái hiện tại
        Note over FE,API: Nếu gọi PUT trực tiếp, BE vẫn kiểm tra lại các điều kiện này
    end
    FE->>API: GET /contracts/form-options
    API->>S: Options(actor)
    S->>R: CatalogAsync()
    R->>DB: Đọc danh mục khách hàng, dịch vụ, khu vực
    DB-->>R: Danh mục
    R-->>S: Catalog
    S-->>API: Options đã lọc
    API-->>FE: Nạp biểu mẫu từ nội dung đã lưu và danh mục
    break E4 — Không tải được dữ liệu biểu mẫu
        FE-->>NV: Báo lỗi, không cho lưu với dữ liệu chưa tải được
    end
    NV->>FE: Rà soát và chỉnh sửa nội dung/điều khoản/hạng mục
    alt A2 — Rời trang khi chưa lưu nội dung
        NV->>FE: Chọn quay lại
        FE-->>NV: Cảnh báo nội dung chưa lưu
        alt Xác nhận bỏ thay đổi
            NV->>FE: Bỏ thay đổi
            break Kết thúc không lưu nội dung
                FE-->>NV: Quay lại chi tiết với nội dung đã lưu trước đó
            end
        else Tiếp tục chỉnh sửa
            NV->>FE: Giữ trang sửa
        end
    else Tiếp tục hoàn thiện
        NV->>FE: Chọn nội dung cần lưu
    end
    opt Thay đổi tài liệu trong khi hoàn thiện hồ sơ
        loop Từng tệp cần thêm hoặc xóa
            alt Thêm tệp
                NV->>FE: Chọn tệp mới
                FE->>API: POST attachments, multipart file + baseVersion + key + CSRF
                API->>S: Upload(actor, code, version, stream, key)
                S->>S: Validate đuôi/tên/kích thước, tối đa 20 MiB
                alt Tệp không hợp lệ
                    S-->>API: 422 INVALID_FILE
                    API-->>FE: Không thêm tệp, cho bỏ lựa chọn và chọn lại
                else Tệp hợp lệ
                    S->>FS: StageAsync, tính fingerprint
                    FS-->>S: Blob stage và fingerprint
                    S->>R: IdempotentAsync, LockAsync, kiểm tra Editable
                    R->>DB: Khóa contract, kiểm tra owner/status/version/pending request
                    alt Đủ điều kiện và ghi thành công
                        S->>R: AddFileAsync và Changed
                        R->>DB: INSERT attachment, version++, audit FILE_ADDED<br/>Lưu response và COMMIT
                        R-->>S: Hồ sơ mới
                        S-->>API: contract
                        API-->>FE: Cập nhật tệp và baseVersion
                    else Bị từ chối hoặc lỗi trước khi ghi xong nghiệp vụ
                        R->>DB: ROLLBACK
                        S->>FS: Discard blob stage mới
                        S-->>API: Lỗi nghiệp vụ hoặc lỗi ghi
                        API-->>FE: Báo lỗi, không ghi nhận thêm tệp thành công
                    end
                end
            else Xóa tệp đã lưu
                NV->>FE: Xóa tệp khỏi hồ sơ
                FE->>API: DELETE attachments/{id}?baseVersion với key + CSRF
                API->>S: RemoveFile(actor, code, id, version, key)
                S->>R: IdempotentAsync, khóa hồ sơ, kiểm tra Editable và FileAsync
                R->>DB: Kiểm tra attachment thuộc đúng contract
                alt Được phép và có tệp
                    S->>R: RemoveFileAsync và Changed
                    R->>DB: DELETE metadata, version++, audit FILE_REMOVED<br/>Lưu response và COMMIT
                    R-->>S: Hồ sơ mới
                    S-->>API: contract
                    API-->>FE: Cập nhật tệp và baseVersion
                else Không có tệp, sai quyền/trạng thái/version hoặc lỗi ghi
                    R->>DB: ROLLBACK
                    S-->>API: 404 / 403 / 409 hoặc lỗi ghi
                    API-->>FE: Xóa thất bại, không báo thành công
                end
            end
        end
    end
    loop Lưu nội dung, sửa lỗi rồi lưu lại nếu người dùng tiếp tục
        NV->>FE: Bấm lưu nội dung
        FE->>FE: Validate các trường và chặn lưu lặp
        alt E3 — Thiếu hoặc sai dữ liệu tại FE
            FE-->>NV: Chỉ rõ lỗi, giữ nội dung để bổ sung
        else Dữ liệu FE hợp lệ
            FE->>API: PUT /contracts/{code}, draft + baseVersion mới nhất + CSRF
            API->>API: Kiểm tra phiên, contracts.create, CSRF và Actor
            break Không đủ quyền endpoint hoặc phiên không hợp lệ
                API-->>FE: 401 / 403, không sửa hồ sơ
            end
            API->>S: Update(actor, code, request)
            S->>S: ContractValidator.Validate(draft)
            S->>R: TransactionAsync và LockAsync(actor, code)
            R->>DB: BEGIN, tìm trong phạm vi, khóa contract FOR UPDATE, đọc lại
            R-->>S: ContractRecord
            S->>R: Kiểm tra đề nghị hủy pending
            R->>DB: Đọc pending cancellation
            R-->>S: Kết quả
            S->>S: Kiểm tra SalesStaff phụ trách,<br/>Draft/RevisionRequested, baseVersion và không pending cancellation
            alt E1/E2 — Sai owner, trạng thái, version hoặc có đề nghị hủy chờ
                S-->>R: NOT_OWNER / STATUS / CONFLICT / CANCELLATION_PENDING
                R->>DB: ROLLBACK
                S-->>API: 403 / 409, ngoài phạm vi trả 404
                API-->>FE: Từ chối lưu, yêu cầu tải lại khi cần
            else Được phép chỉnh sửa
                S->>R: LockReferencesAsync(draft)
                R->>DB: Khóa chia sẻ khách hàng, dịch vụ và chuỗi khu vực
                R-->>S: References
                S->>S: Kiểm tra mẫu, khách hàng, khu vực và dữ liệu tham chiếu
                alt E3 — Tham chiếu không hợp lệ
                    R->>DB: ROLLBACK
                    S-->>API: VALIDATION / CUSTOMER_INACTIVE / AREA_INACTIVE
                    API-->>FE: Chỉ rõ trường/hạng mục cần sửa
                else Dữ liệu hợp lệ
                    S->>R: SaveDraftAsync và Changed(CONTRACT_UPDATED)
                    R->>DB: UPDATE nội dung, thay hạng mục, version++<br/>INSERT audit, giữ nguyên trạng thái
                    alt E4 — Lỗi lưu trước commit
                        R->>DB: ROLLBACK
                        R-->>S: Lỗi ghi
                        S-->>API: Lỗi lưu
                        API-->>FE: Không báo cập nhật thành công, cho thử lại
                    else Lưu thành công
                        R->>DB: COMMIT
                        R-->>S: Hồ sơ mới
                        S-->>API: contract
                        API-->>FE: 200
                        FE-->>NV: Về chi tiết, báo cập nhật thành công
                    end
                end
            end
        end
    end
    NV->>FE: Mở lại chi tiết, đối chiếu dữ liệu và lịch sử để kết thúc
    Note over FE,DB: Giữ Draft hoặc RevisionRequested, không tự trình lại<br/>Tệp đã lưu bằng request riêng không bị hoàn tác khi bỏ/sửa lỗi nội dung
```

## 4. SYS-CTR-05 — Hủy hồ sơ Nháp

**Nguồn:** US-CTR-18. **Tác nhân:** SalesStaff phụ trách. **Tiền điều kiện:** hồ sơ `Draft`. **Hậu điều kiện:** chuyển `Cancelled`, lưu người/thời điểm/lý do, audit và tăng version; không xóa vật lý hồ sơ.

```mermaid
sequenceDiagram
    autonumber
    actor NV as Người phụ trách
    participant FE as ContractDetailPage
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core

    NV->>FE: Mở chi tiết hồ sơ từ danh sách
    FE->>API: GET /contracts/{code}
    API->>S: Get(actor, code) sau kiểm tra quyền/phiên
    S->>R: FindAsync trong phạm vi
    R->>DB: Đọc hồ sơ
    DB-->>R: Hồ sơ
    R-->>S: ContractRecord
    S-->>API: Chi tiết
    API-->>FE: contract và version
    break E1/E2 — Không được xem/hủy hoặc hồ sơ không còn Draft
        FE-->>NV: Không cung cấp thao tác hủy Nháp, hiển thị trạng thái hiện tại
        Note over FE,API: Request trực tiếp vẫn bị BE kiểm tra lại
    end
    NV->>FE: Chọn Hủy hồ sơ
    FE-->>NV: Hộp thoại mã/tên hồ sơ, cảnh báo không thể sửa/trình<br/>Ô lý do, Xác nhận hủy và Không
    alt A1/A2 — Muốn xem lại hoặc không xác nhận
        NV->>FE: Chọn Không hoặc đóng hộp thoại
        break Kết thúc không hủy
            FE-->>NV: Trở lại chi tiết, Draft/version giữ nguyên, không có audit hủy
        end
    else Tiếp tục hủy
        NV->>FE: Nhập lý do
    end
    loop Xác nhận, bổ sung lý do hoặc thử lại nếu còn tiếp tục
        NV->>FE: Bấm Xác nhận hủy
        alt E3 — Lý do rỗng hoặc chỉ có khoảng trắng
            FE-->>NV: Yêu cầu nhập lý do, giữ nguyên hồ sơ
            NV->>FE: Bổ sung lý do
        else Có lý do
            FE->>API: POST /contracts/{code}/cancel<br/>reason + baseVersion + key + CSRF
            API->>API: Kiểm tra phiên, contracts.view/create, CSRF và Actor
            break E1 — Thiếu quyền hoặc phiên không hợp lệ
                API-->>FE: 401 / 403, không hủy
            end
            API->>S: Cancel(actor, code, request, key)
            S->>S: Validate lý do bắt buộc, tối đa 4000 ký tự và key
            S->>R: IdempotentAsync(actor, cancel, key, payload, action)
            alt Retry cùng key và payload đã commit
                R-->>S: Response replay, không hủy lần nữa
                S->>R: Kiểm tra lại phạm vi của hồ sơ
                R-->>S: Hồ sơ còn được xem hoặc NOT_FOUND
            else Key cũ với payload khác
                R-->>S: 409 IDEMPOTENCY_CONFLICT
            else Yêu cầu mới
                R->>DB: BEGIN, giữ key, khóa contract trong phạm vi FOR UPDATE
                R-->>S: Hồ sơ đọc lại dưới khóa
                S->>S: Kiểm tra SalesStaff phụ trách,<br/>status = Draft, version = baseVersion
                alt E1 — Sai người phụ trách
                    R->>DB: ROLLBACK
                    S-->>API: 403 NOT_OWNER, ngoài phạm vi trả 404
                else E2 — Không còn Draft hoặc đã đổi phiên bản
                    R->>DB: ROLLBACK
                    S-->>API: 409 STATUS / CONFLICT
                else Đủ điều kiện hủy
                    S->>R: CancelAsync và Changed(CONTRACT_CANCELLED)
                    R->>DB: UPDATE Cancelled, version++, người/thời điểm/lý do hủy<br/>INSERT audit và lưu response chống trùng
                    alt E5 — Không thể ghi hoàn tất trước commit
                        R->>DB: ROLLBACK
                        R-->>S: Lỗi lưu, giữ trạng thái đã commit trước đó
                    else Hủy thành công
                        R->>DB: COMMIT
                        R-->>S: contract Cancelled
                    end
                end
            end
            S-->>API: Kết quả hoặc lỗi
            API-->>FE: Response
            alt Thành công
                FE-->>NV: Hủy hồ sơ thành công, quay về danh sách
            else Bị từ chối hoặc lỗi ghi
                FE-->>NV: Báo lỗi, không hiện hủy thành công<br/>Cho tải lại hoặc thử lại theo tình huống
            end
        end
    end
    NV->>FE: Mở lại hồ sơ từ danh sách
    FE->>API: GET /contracts/{code}
    API-->>FE: Chi tiết mới nhất sau kiểm tra quyền
    FE-->>NV: Đối chiếu trạng thái và dấu vết hủy, kết thúc
    Note over FE,DB: Khi Cancelled không thể tiếp tục sửa hoặc trình<br/>Hồ sơ, nội dung và tài liệu vẫn dùng để tra cứu
```

Không có nhánh “chọn lý do ngoài danh sách” vì code hiện dùng văn bản tự do, chỉ kiểm tra bắt buộc và độ dài.

## 5. SYS-CTR-06 — Xem chi tiết hợp đồng

**Nguồn:** US-CTR-02 AC-05. **Tác nhân:** người được xem hồ sơ. **Hậu điều kiện:** hiển thị đúng thông tin được cấp quyền; không đổi nội dung, trạng thái hoặc version.

```mermaid
sequenceDiagram
    autonumber
    actor U as Người dùng được xem hồ sơ
    participant FE as ContractDetailPage
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core
    participant FS as ContractFileStorage

    U->>FE: Chọn hợp đồng từ danh sách hoặc mở URL chi tiết
    FE->>API: GET /contracts/{code} với Bearer token
    API->>API: Kiểm tra phiên, contracts.view, lấy Actor
    break E1 — Thiếu quyền hoặc phiên không hợp lệ
        API-->>FE: 401 / 403
        FE-->>U: Từ chối truy cập, không cung cấp nội dung hồ sơ
    end
    API->>S: Get(actor, code)
    S->>S: ViewRole(actor)
    S->>R: FindAsync(actor, code)
    R->>DB: Tìm contract trong Scoped(actor)
    alt E1/E2 — Ngoài phạm vi hoặc mã không tồn tại
        DB-->>R: Không có hồ sơ
        R-->>S: null
        S-->>API: 404 NOT_FOUND
        API-->>FE: Không tìm thấy hồ sơ được phép truy cập
        break Kết thúc không xem được
            FE-->>U: Không hiển thị cache hồ sơ ngoài quyền, cho quay về danh sách
        end
    else Hồ sơ trong phạm vi
        R->>DB: Đọc khách hàng, owner, dịch vụ/khu vực, attachment,<br/>lượt duyệt/yêu cầu chỉnh sửa hiện có, đề nghị hủy và audit
        alt E3 — Không thể đọc chi tiết
            DB-->>R: Lỗi truy xuất
            R-->>S: Lỗi
            S-->>API: Lỗi tải
            API-->>FE: Không tải thành công
            FE-->>U: Cho thử lại hoặc trở về danh sách
            break Người dùng kết thúc do lỗi tải
                U->>FE: Quay về danh sách, không thay đổi dữ liệu
            end
            U->>FE: Thử lại sau khi lỗi được khắc phục
            FE->>API: GET chi tiết lại, kiểm tra lại quyền và phạm vi
            API->>S: Get(actor, code)
            S->>R: FindAsync(actor, code)
            R->>DB: Truy xuất lại chi tiết
            DB-->>R: ContractRecord khi tải lại thành công
        else Truy xuất thành công
            DB-->>R: ContractRecord
        end
    end
    R-->>S: ContractRecord
    S->>S: Detail(record, actor), đổi trạng thái sang nhãn client<br/>Giới hạn comment bước Pháp chế, ưu tiên tên actor từ audit snapshot
    S-->>API: Chi tiết theo phạm vi được xem
    API-->>FE: contract
    FE-->>U: Hiện mã, tiêu đề, khách hàng, owner, thời điểm, trạng thái<br/>Dịch vụ/khu vực, hiệu lực, giá trị, điều khoản và nội dung
    alt A1 — Không có tệp
        FE-->>U: Hiện chưa có tài liệu, các nội dung khác vẫn đầy đủ
    else Có tệp
        FE-->>U: Danh sách tên và thông tin tài liệu
        opt Người dùng tải một tài liệu để xem
            U->>FE: Bấm tải tệp
            FE->>API: GET /contracts/{code}/attachments/{id}
            API->>S: Download(actor, code, id) sau kiểm tra quyền/Actor
            S->>R: FindAsync theo phạm vi rồi FileAsync(contractId, id)
            R->>DB: Kiểm tra lại hồ sơ và metadata thuộc đúng contract
            alt Không còn quyền hoặc không có hồ sơ/metadata
                R-->>S: NOT_FOUND
                S-->>API: 404
                API-->>FE: Từ chối tải
            else Được tải
                R-->>S: FileMetadata
                S->>FS: Open(metadata)
                alt Blob không tồn tại hoặc khóa lưu trữ không hợp lệ
                    FS-->>S: 404 FILE_UNAVAILABLE
                    S-->>API: Lỗi tải tệp
                    API-->>FE: 404
                else Blob hợp lệ
                    FS-->>S: Stream
                    S-->>API: Metadata và Stream
                    API-->>FE: application/octet-stream, tên tải xuống, nosniff
                    FE->>FE: Tạo object URL, tải xuống rồi thu hồi URL
                end
            end
            FE-->>U: Tải được tệp hoặc báo lỗi, không tự sửa dữ liệu hồ sơ
        end
    end
    alt A2 — Chưa có lượt duyệt
        FE-->>U: Hiện trạng thái hồ sơ, không dựng lượt duyệt giả
    else Có thông tin xử lý trước đó
        FE-->>U: Hiện phần thông tin hiện có trong phạm vi quyền xem
        Note over FE: Không mô tả thao tác trong use case tiến độ/phê duyệt ở sơ đồ này
    end
    alt A3 — Chỉ có quyền xem hoặc trạng thái không cho thao tác ghi
        FE-->>U: Không cung cấp nút sửa/hủy/thêm-xóa tệp ngoài quyền
    else Có thao tác phù hợp
        FE-->>U: Hiện các nút được phép theo role, owner và trạng thái
    end
    U->>FE: Quay về danh sách hoặc rời trang
    Note over FE,DB: Kết thúc xem, dữ liệu và version hợp đồng không đổi
```

## 6. US-CTR-19 — Đề nghị và quyết định hủy hồ sơ chưa ký

**Chưa có mã SYS riêng trong đặc tả được cung cấp.** Đây là một use case xuyên suốt từ người phụ trách gửi đề nghị đến Sales/BGĐ quyết định, hoặc kết thúc tại nhánh từ chối/không thể xử lý.

**Tác nhân:** SalesStaff phụ trách, SalesManager được giao và BGĐ được giao khi cần. **Trạng thái được lập đề nghị:** `Submitted`, `UnderReview`, `RevisionRequested`, `Approved`, chưa có chữ ký. **Hậu điều kiện:** chấp thuận cuối → `Cancelled`; từ chối → giữ nguyên hợp đồng; chưa xử lý xong → giữ đề nghị chờ ở cấp hiện tại.

```mermaid
sequenceDiagram
    autonumber
    actor NV as Người phụ trách
    actor ND as SalesManager / BGĐ được giao
    participant FE as ContractDetailPage / CancellationPanel
    participant API as Pipeline / ContractsController
    participant S as ContractService
    participant R as ContractRepository
    participant DB as PostgreSQL qua EF Core

    NV->>FE: Mở chi tiết hợp đồng và chọn Đề nghị hủy
    FE->>API: GET /contracts/{code}
    API->>S: Get(actor, code) sau kiểm tra quyền/phiên
    S->>R: FindAsync theo phạm vi
    R->>DB: Đọc hồ sơ và các đề nghị hiện có
    DB-->>R: Hồ sơ, version và đề nghị
    R-->>S: ContractRecord
    S-->>API: Chi tiết
    API-->>FE: contract
    break Không xem được hoặc không được phép đề nghị theo dữ liệu hiện tại
        FE-->>NV: Không cung cấp nút đề nghị, kết thúc không thay đổi hồ sơ
        Note over FE,API: BE vẫn kiểm tra owner/status khi bị gọi trực tiếp
    end
    FE-->>NV: Hộp thoại bên đề nghị, lý do, Đóng và Xác nhận
    alt A — Không xác nhận gửi
        NV->>FE: Chọn Đóng
        break Kết thúc không lập đề nghị
            FE-->>NV: Giữ nguyên hồ sơ, không có audit yêu cầu mới
        end
    else Tiếp tục đề nghị
        NV->>FE: Chọn Công ty ABC hoặc Khách hàng và nhập lý do
    end
    loop Bổ sung dữ liệu nếu lỗi, đến khi gửi thành công hoặc kết thúc
        NV->>FE: Xác nhận gửi đề nghị
        alt E — Lý do rỗng
            FE-->>NV: Yêu cầu lý do, giữ nội dung để bổ sung
        else Có lý do
            FE->>API: POST /contracts/{code}/cancellation-requests<br/>party, reason, baseVersion hợp đồng, key, CSRF
            API->>API: Kiểm tra phiên, contracts.view/create, CSRF và Actor
            break Không đủ quyền endpoint hoặc phiên không hợp lệ
                API-->>FE: 401 / 403, không tạo đề nghị
            end
            API->>S: RequestCancellation(actor, code, request, key)
            S->>S: Validate lý do bắt buộc, tối đa 4000 ký tự, key
            S->>R: IdempotentAsync cho thao tác gửi đề nghị
            alt Retry cùng key và payload đã commit
                R-->>S: Response replay, không tạo đề nghị lần nữa
                S->>R: Kiểm tra lại phạm vi hợp đồng
                R-->>S: Hồ sơ còn được xem hoặc NOT_FOUND
            else Key cũ nhưng payload khác
                R-->>S: IDEMPOTENCY_CONFLICT
            else Yêu cầu mới
                R->>DB: BEGIN, giữ key, khóa contract trong phạm vi FOR UPDATE
                R-->>S: Hồ sơ mới nhất
                S->>R: HasSignedAsync và HasPendingCancellationAsync
                R->>DB: Kiểm tra chữ ký đã có và đề nghị pending-sales/pending-board
                R-->>S: Kết quả
                S->>S: Kiểm tra SalesStaff phụ trách, baseVersion,<br/>trạng thái cho phép, chưa ký, không pending và party hợp lệ
                alt E — Sai owner, version, trạng thái, đã ký, trùng pending hoặc party sai
                    R->>DB: ROLLBACK
                    S-->>API: NOT_OWNER / CONFLICT / STATUS / CANCELLATION_PENDING / VALIDATION
                    API-->>FE: Lỗi tương ứng, không lập đề nghị
                else Đủ điều kiện lập đề nghị
                    S->>R: ApproversAsync(owningDepartmentId)
                    R->>DB: Tìm SalesManager Active quản lý phòng sở hữu<br/>Tìm BGĐ Active có điều kiện quản lý
                    R-->>S: Sales và Board assignee
                    S->>S: Bắt buộc Sales, thêm Board nếu hồ sơ Approved<br/>Không cho người đề nghị tự duyệt
                    alt E — Thiếu người duyệt phù hợp
                        R->>DB: ROLLBACK
                        S-->>API: 409 NO_APPROVER
                        API-->>FE: Không lập đề nghị thiếu cấp quyết định
                    else Xác định đủ người duyệt
                        S->>R: AddCancellationAsync, NotifyAsync(sales), Changed
                        R->>DB: INSERT pending-sales, version đề nghị = 1<br/>Chụp status/version hợp đồng và assignee<br/>INSERT notification + audit CANCELLATION_REQUESTED + response
                        alt E — Không thể ghi hoàn tất trước commit
                            R->>DB: ROLLBACK
                            R-->>S: Lỗi, không có đề nghị hoặc thông báo dở dang
                        else Gửi thành công
                            R->>DB: COMMIT
                            R-->>S: Hồ sơ kèm đề nghị pending-sales
                        end
                    end
                end
            end
            S-->>API: Kết quả gửi hoặc lỗi
            API-->>FE: Response
            FE-->>NV: Hiện pending-sales khi gửi thành công<br/>Hợp đồng giữ status/version, khóa sửa liên quan khi đang chờ
        end
    end
    break Không gửi thành công hoặc người dùng dừng sau lỗi
        FE-->>NV: Kết thúc lần đề nghị, không chuyển sang quyết định
    end
    loop Mỗi cấp được giao quyết định, dừng khi approved/rejected hoặc chờ xử lý
        ND->>FE: Mở hồ sơ có đề nghị được giao
        FE->>API: GET /contracts/{code} bằng phiên người quyết định
        API->>S: Get(actor, code) sau kiểm tra quyền/Actor
        S->>R: FindAsync(actor, code)
        R->>DB: Kiểm tra phạm vi và đọc hồ sơ/đề nghị
        R-->>S: ContractRecord
        S-->>API: Chi tiết
        API-->>FE: Hồ sơ kèm bên đề nghị, lý do và quyết định các cấp đã có
        FE-->>ND: Hiện Xem xét đề nghị nếu đúng assignee và có approvals.approve
        ND->>FE: Mở xem xét, chọn chấp thuận hoặc không chấp thuận
        alt A — Đóng hộp thoại chưa quyết định
            ND->>FE: Chọn Đóng
            break Kết thúc chờ xử lý ở cấp hiện tại
                FE-->>ND: Giữ pending-sales hoặc pending-board, không ghi quyết định
            end
        else E — Từ chối nhưng chưa nhập lý do
            ND->>FE: Xác nhận không chấp thuận, để trống lý do
            FE-->>ND: Yêu cầu nhập lý do, chưa ghi quyết định
            ND->>FE: Bổ sung lý do và xác nhận lại
        else Quyết định đã đủ thông tin
            ND->>FE: Nhập ghi chú nếu cần và xác nhận
        end
        FE->>API: POST /contracts/{code}/cancellation-requests/{id}/decision<br/>approve, reason, baseVersion đề nghị, key riêng, CSRF
        API->>API: Kiểm tra phiên, contracts.view, approvals.approve và CSRF
        break E — Không đủ quyền endpoint hoặc phiên không hợp lệ
            API-->>FE: 401 / 403, đề nghị vẫn chờ
        end
        API->>S: DecideCancellation(actor, code, id, request, key)
        S->>R: IdempotentAsync cho quyết định này
        alt Retry cùng key và payload đã commit
            R-->>S: Response replay, không ghi lại quyết định
            S->>R: Kiểm tra lại phạm vi hồ sơ
            R-->>S: Hồ sơ còn được xem hoặc NOT_FOUND
        else Key cũ nhưng payload khác
            R-->>S: 409 IDEMPOTENCY_CONFLICT
        else Quyết định mới
            R->>DB: BEGIN, giữ key, khóa contract và cancellation_request FOR UPDATE
            R-->>S: Hồ sơ và trạng thái đề nghị mới nhất
            S->>S: Kiểm tra pending-sales/pending-board, đúng assignee/vai trò<br/>SalesManager phải quản lý phòng sở hữu<br/>Version đề nghị đúng, status/version hợp đồng khớp snapshot
            alt E — Không có hồ sơ/đề nghị, sai assignee, đã xử lý hoặc xung đột
                R->>DB: ROLLBACK
                S-->>API: 404 NOT_FOUND / 403 NOT_ASSIGNEE / 409 STEP_DONE hoặc CONFLICT
                API-->>FE: Không ghi quyết định, yêu cầu tải lại khi cần
            else Được quyết định
                S->>S: Validate lý do khi từ chối, giới hạn 4000 ký tự<br/>Xác định có cần BGĐ hoặc là quyết định cuối
                alt Không chấp thuận ở Sales hoặc BGĐ
                    S->>R: DecideCancellationAsync(status = rejected)
                    R->>DB: Lưu quyết định/lý do/thời điểm, version đề nghị++
                    Note over S,DB: Hợp đồng giữ status/version, không dừng lượt duyệt
                else Sales chấp thuận và cần BGĐ vì hồ sơ gốc Approved
                    S->>R: DecideCancellationAsync(status = pending-board), NotifyAsync(board)
                    R->>DB: Lưu quyết định Sales, version đề nghị++<br/>INSERT notification cho BGĐ
                    Note over S,DB: Hợp đồng vẫn Approved, tiếp tục vòng lặp với BGĐ assignee
                else Chấp thuận tại cấp quyết định cuối
                    S->>R: HasSignedAsync và HasRunningSigningAsync
                    R->>DB: Kiểm tra lại chữ ký, khóa phiên Signing nếu có
                    R-->>S: Kết quả trạng thái ký
                    alt E — Đã ký hoặc đang Signing
                        R->>DB: ROLLBACK
                        S-->>API: 409 STATUS / SIGNING_CANCELLATION_REQUIRED
                        API-->>FE: Không ghi quyết định cuối, không tự dừng ký
                        break Kết thúc chờ chức năng ký xử lý
                            FE-->>ND: Đề nghị vẫn pending ở cấp hiện tại, hợp đồng giữ nguyên
                        end
                    else Chưa ký, không có phiên Signing
                        S->>R: DecideCancellationAsync(status = approved), CancelAsync
                        R->>DB: Lưu quyết định cuối, version đề nghị++<br/>Hợp đồng Cancelled, version++, người/thời điểm/lý do hủy
                        S->>R: StopApprovalRoundsAsync(contractId)
                        R->>DB: Running round thành Withdrawn<br/>INSERT notification cho assignee có bước Pending/Reviewing
                    end
                end
                opt Đã có kết quả cuối approved hoặc rejected
                    S->>R: NotifyAsync(owner) và QueueDeliveryAsync(email snapshot)
                    R->>DB: INSERT thông báo kết quả cho người phụ trách<br/>INSERT contract_delivery: Pending nếu có email, Failed nếu thiếu
                end
                S->>R: Changed(CANCELLATION_DECIDED)
                R->>DB: INSERT audit CANCELLATION_DECIDED và response chống trùng
                alt E — Lỗi ghi quyết định/kết quả/audit trước commit
                    R->>DB: ROLLBACK toàn bộ quyết định và tác động của request
                    R-->>S: Lỗi lưu
                else Ghi quyết định thành công
                    R->>DB: COMMIT
                    R-->>S: Hồ sơ kèm trạng thái đề nghị mới
                end
            end
        end
        S-->>API: Kết quả hoặc lỗi
        API-->>FE: Response
        FE-->>ND: Hiện kết quả mới khi thành công, lỗi nếu không thành công
    end
    NV->>FE: Mở lại chi tiết để xem kết quả
    FE->>API: GET /contracts/{code}
    API-->>FE: Chi tiết mới nhất sau kiểm tra quyền và phạm vi
    alt Đề nghị approved
        FE-->>NV: Hợp đồng Cancelled, người/thời điểm/lý do hủy<br/>Đầy đủ quyết định từng cấp và lịch sử
    else Đề nghị rejected
        FE-->>NV: Hợp đồng giữ trạng thái, hiện lý do/người từ chối
    else Chưa có quyết định cuối
        FE-->>NV: Hiện pending-sales hoặc pending-board và người đang được giao
    end
    Note over FE,DB: Kết thúc lần thực hiện theo trạng thái thực tế<br/>contract_delivery không chứng minh khách hàng đã nhận email
```

Nếu hợp đồng chưa `Approved`, Sales chấp thuận là quyết định cuối. Nếu hợp đồng đã `Approved` lúc đề nghị, phải qua Sales rồi BGĐ. Code hiện chặn khi phiên ký đang chạy, chưa gọi dịch vụ dừng ký; kết quả khách hàng mới được ghi hàng đợi, chưa gửi email thực tế.

## Đối chiếu test case và code

Các nhóm test case Excel tương ứng lần lượt là `01`, `02`, `03`, `05`, `06`, `19`. Mỗi ca chọn một đường đi hoàn chỉnh trong sơ đồ của use case tương ứng; không coi từng request hoặc nhánh validate là use case độc lập.

- [Đặc tả use case hợp đồng](../../specs/contracts/sys%20uc%20hợp%20đồng.md).
- [ContractsController](../../../backend/src/QTKD.Api/Controllers/Contracts/ContractsController.cs), [CurrentActor](../../../backend/src/QTKD.Api/Authentication/CurrentActor.cs).
- [ContractService](../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractService.cs), [Management](../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractManagementService.cs), [Cancellation](../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractCancellationService.cs), [File](../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractFileService.cs).
- [ContractRepository](../../../backend/src/QTKD.Infrastructure/Repositories/ContractRepository.cs), [Queries](../../../backend/src/QTKD.Infrastructure/Repositories/Contracts/ContractManagementQueries.cs), [Writes](../../../backend/src/QTKD.Infrastructure/Repositories/Contracts/ContractManagementWrites.cs), [CancellationWrites](../../../backend/src/QTKD.Infrastructure/Repositories/Contracts/ContractCancellationWrites.cs), [FileStorage](../../../backend/src/QTKD.Infrastructure/Repositories/Contracts/ContractFileStorage.cs).
- [serverContractsApi](../../../frontend/src/features/contracts/api/serverContractsApi.ts), [contractHttp](../../../frontend/src/features/contracts/api/contractHttp.ts), [CancellationPanel](../../../frontend/src/features/contracts/components/CancellationPanel.tsx).

Các sơ đồ bám hiện trạng triển khai. Chúng không bổ sung chức năng còn thiếu trong đặc tả và không phải bằng chứng các ca kiểm thử đã được chạy.
