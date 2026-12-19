# Backend phụ lục và ký mô phỏng

Phạm vi theo đặc tả được cung cấp và xác nhận trực tiếp ngày 15/11/2026: SYS-CTR-02/03/05/06/13 cho phụ lục, SYS-CTR-12 cho cả hợp đồng và phụ lục. Tham chiếu US-CTR-09/16; yêu cầu trực tiếp mở rộng ngoài phân kỳ Sprint 1 cũ. Không triển khai hay thay đổi trình duyệt, phân công hoặc quyết định phê duyệt. Hồ sơ vẫn phải được quy trình hiện có đưa đến Approved trước khi gửi ký.

## Quy tắc đã thống nhất

- Hợp đồng gốc giữ nguyên nội dung. Phụ lục nằm trong `contract` với `document_type=Appendix`, cùng khách hàng và `parent_contract_id` trỏ đến hợp đồng gốc; nội dung điều chỉnh có cấu trúc trong `contract_appendix_detail`.
- Dùng Signed và Active. Chỉ hồ sơ đã ký mới được tự chuyển Active; worker chạy mỗi 30 giây theo ngày Việt Nam, hai đầu mốc ngày đều được tính. Phụ lục chỉ kích hoạt khi hợp đồng gốc Active. Qua ngày kết thúc, hồ sơ Approved/Signed/Active chuyển Expired; Approved hết hạn không trở thành bằng chứng đã ký.
- Hợp đồng hết vòng đời chặn tạo/sửa/hủy phụ lục, gửi ký và thao tác ký, kể cả khi worker chưa chạy. Hồ sơ lịch sử vẫn xem/tải được theo quyền. Không phục hồi hợp đồng hết hạn bằng một phụ lục ký muộn.
- Phụ lục không có ngày kết thúc riêng theo ngày kết thúc hiện hành của hợp đồng. Hết thời hạn áp dụng, phần dịch vụ được tính lại từ bản gốc và các phụ lục còn hạn. Điều khoản/Khác được trả thành các nội dung điều chỉnh còn hiệu lực để Pháp chế kiểm tra; không tự chọn một văn bản thắng khi mâu thuẫn.
- Gia hạn giữ mốc `extensionBaseEndDate` và `newContractEndDate`. Khoảng gia hạn thêm là `(mốc cũ, mốc mới]`; các khoảng nối tiếp được phép, khoảng trùng bị chặn từ Draft. Gia hạn phải nối tiếp chuỗi liên tục, bắt đầu áp dụng không muộn hơn mốc đang gia hạn; ngày kết thúc áp dụng riêng không được sớm hơn ngày kết thúc mới. Chuỗi phụ thuộc phải ký theo thứ tự; không được sửa/hủy một dự thảo làm mất nền của phụ lục khác.
- Dịch vụ được định danh bằng cặp dịch vụ/khu vực, thao tác `add` hoặc `remove`. Kiểm tra từng khoảng thời gian, kể cả mốc hết hạn của phụ lục khác; chặn thêm cặp đang tồn tại và xóa cặp không tồn tại. Draft giữ chỗ; khi ký kiểm tra lại dựa trên phụ lục thực sự đã ký. Dịch vụ thêm mới được lưu không có khu vực; Trưởng phòng Khai thác gán khu vực trước khi trình duyệt. Khu vực phải Active cùng các cấp cha và có liên kết với dịch vụ. Không tự kiểm tra xung đột văn bản điều khoản.
- Hai thay đổi cùng cặp dịch vụ/khu vực cùng ngày bắt đầu bị trả xung đột vì dữ liệu chỉ có ngày, không có thứ tự trong ngày; không dùng mã ngẫu nhiên để quyết định thay đổi nào có trước.
- Các thao tác ghi khóa hợp đồng gốc trước rồi phụ lục, kiểm tra quyền/người phụ trách/trạng thái/phiên bản và ghi audit trong cùng transaction. Không thêm quyền duyệt hoặc đường tắt Approved.

## API cho frontend

Action quản trị cần JWT, quyền `contracts.view`; action ghi thêm `contracts.create`, `Origin` hợp lệ và `X-QTKD-CSRF: 1`. Tạo/sửa/hủy/upload/xóa tệp phụ lục và tạo phiên ký nhận `Idempotency-Key`. Phạm vi xem giữ theo người phụ trách, phòng quản lý hoặc người được giao trên hồ sơ; quyền xem hợp đồng gốc không tự cấp quyền xem mọi phụ lục.

| API | Mục đích |
| --- | --- |
| `GET /api/v1/contracts?documentType=all` | Danh sách chung; `contract` là mặc định cũ, hoặc `appendix`. Lọc thêm `customerCode`, `ownerId`, `effectiveFrom`, `effectiveTo`, keyword/status/areaCode/contractType, page/size. |
| `GET /api/v1/contracts/{code}/effective` | Nội dung đang áp dụng hôm nay: ngày kết thúc gốc/hiện hành, dịch vụ thực tế, các điều chỉnh còn hiệu lực; không ghi đè bản gốc. |
| `GET /api/v1/contracts/{parentCode}/appendix-options` | Thông tin gốc, loại điều chỉnh, dịch vụ/khu vực, phụ lục liên quan và các mốc gia hạn đã giữ chỗ. |
| `POST /api/v1/contracts/{parentCode}/appendices` | Tạo Draft, body `{ baseVersion, draft }`. Người tạo là người phụ trách. |
| `GET /api/v1/appendices` | Danh sách phụ lục; lọc `parentCode`, keyword/status/customerCode/ownerId/effectiveFrom/effectiveTo/areaCode, page/size. |
| `GET /api/v1/appendices/{code}` | Chi tiết, `version`, tệp, tiến độ duyệt tóm tắt và `availableActions`. |
| `PUT /api/v1/appendices/{code}` | Body `{ version, draft }`; chỉ người phụ trách, Draft/RevisionRequested. |
| `POST /api/v1/appendices/{code}/cancel` | Body `{ version, reason }`; chỉ Draft, lưu lý do/người/thời điểm. |
| `POST /api/v1/appendices/{code}/attachments` | Multipart `file`, `baseVersion`; lưu phụ lục trước khi upload. |
| `GET/DELETE /api/v1/appendices/{code}/attachments/{id}` | Xem/tải; xóa nhận query `baseVersion` và khóa idempotency. |
| `GET /api/v1/contracts/{code}/signing-sessions/form-options` | Dùng cho cả mã HD/PL: phiên bản/nội dung, liên hệ khách hàng mặc định, người có quyền ký, thông tin doanh nghiệp cấu hình. |
| `GET /api/v1/contracts/{code}/signing-sessions` | Quá trình ký: phiên, hai bên, thời điểm, trạng thái email, tài liệu kết quả. |
| `POST /api/v1/contracts/{code}/signing-sessions` | Body `{ baseVersion, companySignerId, customerSignerName, customerSignerTitle, customerSignerEmail }`. Email người ký có thể lấy mặc định từ liên hệ hoặc nhập người được chọn. |
| `POST /api/v1/contracts/{code}/signing-sessions/{id}/retry` | Gửi lại email thất bại của phiên còn mở; giữ nguyên chữ ký đã ghi nhận. |
| `POST /api/v1/contracts/{code}/signing-sessions/{id}/cancel` | Body `{ reason }`; đóng phiên và ngừng các email chưa gửi. |
| `GET /api/v1/signing/public/{token}` | Trang whiteboard riêng cho từng bên; không yêu cầu tài khoản khách hàng. |

`draft` gồm `title`, `effectiveFrom`, `applicableUntil` nullable, `reason`, `adjustmentTypes` chọn nhiều trong `extension/services/terms/other`. Các trường có điều kiện:

```json
{
  "baseVersion": 3,
  "draft": {
    "title": "Điều chỉnh dịch vụ kho",
    "effectiveFrom": "2026-12-01",
    "applicableUntil": "2026-12-31",
    "reason": "Điều chỉnh nhu cầu sử dụng",
    "adjustmentTypes": ["services"],
    "serviceChanges": [{ "serviceCode": "DV-000001", "areaCode": "KV-01", "operation": "remove" }]
  }
}
```

Gia hạn: `extensionBaseEndDate`, `newContractEndDate`; điều khoản: `termsBefore`, `termsAfter`; khác: `otherName`, `otherBefore`, `otherAfter`. Ngày dùng `yyyy-MM-dd`; thời điểm dùng ISO UTC. Mã dịch vụ/khu vực trong ví dụ chỉ minh họa; lấy giá trị thật từ options. Khi bỏ một loại điều chỉnh, FE bỏ/null các trường riêng của loại đó.

Lỗi validation phụ lục dùng 422 và `fieldErrors`; sai phạm vi/quyền 403 hoặc 404, sai trạng thái/phiên bản/xung đột 409. Một số mã cần xử lý: `CONFLICT`, `EXTENSION_OVERLAP`, `EXTENSION_BASE_CHANGED`, `EXTENSION_BASE_NOT_SIGNED`, `SERVICE_CHANGE_CONFLICT`, `APPENDIX_HAS_DEPENDENTS`, `CONTRACT_LIFECYCLE_ENDED`, `APPENDIX_LIFECYCLE_ENDED`, `SIGNING_ALREADY_EXISTS`, `SIGNING_LINK_EXPIRED`. FE hiển thị thông báo và tải lại hồ sơ khi xung đột. Status ở API hợp đồng/phụ lục dùng dạng chữ thường như `revision-requested`; status phiên ký là `PendingSend/Signing/Succeeded/Failed/Cancelled`.

## Ký mô phỏng và cấu hình

Người ký doanh nghiệp phải là tài khoản Active, đã đổi mật khẩu bắt buộc và `CanSign=true`. Mỗi bên nhận token ngẫu nhiên riêng qua email; hash được lưu trong evidence. Khách hàng phải tương tác whiteboard trước khi email phía doanh nghiệp được mở gửi. Một thao tác vẽ sẽ tự lưu; lỗi mạng giữ nét vẽ và cho thử lại. Không yêu cầu chữ ký số/chứng thư hay đăng nhập phía khách hàng.

Chỉ chuyển hồ sơ Signed khi đã lưu hai chữ ký và tệp HTML bằng chứng có snapshot nội dung/phiên bản/thông tin người ký. Đây là **tệp bằng chứng mô phỏng**, không phải PDF có chữ ký số; không sửa các tệp gốc. Tệp kết quả tải qua API attachments của HD/PL với `signedFileId`.

Đặt trong cấu hình local hoặc biến môi trường, không commit tài khoản SMTP:

```text
Signing__PublicBaseUrl=https://<public-api-origin>
Signing__LinkLifetimeHours=168
Signing__CompanyIdentity__Name=<tên doanh nghiệp>
Signing__CompanyIdentity__TaxCode=<mã số thuế>
Signing__CompanyIdentity__Address=<địa chỉ>
Signing__CompanyIdentity__Email=<email liên hệ>
SigningMail__Enabled=true
SigningMail__Host=<smtp-host>
SigningMail__Port=587
SigningMail__EnableSsl=true
SigningMail__From=<email gửi>
SigningMail__Username=<tài khoản>
SigningMail__Password=<mật khẩu>
```

PublicBaseUrl phải là origin API mà người nhận email có thể mở; khi dùng host khác localhost cần cấu hình `AllowedHosts` tương ứng. SMTP worker chạy mỗi 10 giây, tự thử lại tối đa 5 lần với khoảng chờ tăng dần. Email được lưu DB và tiếp tục sau restart; có thể gửi lặp nếu tiến trình dừng sau SMTP nhận nhưng trước DB commit. Tương tác ký lặp không tạo chữ ký/phiên mới. Các link còn hạn vẫn bị chặn khi hợp đồng/phụ lục hết vòng đời. Worker không được đăng ký khi host chạy environment `Testing`.

## Migration và kiểm chứng

Hai migration EF: `20261115000100_ContractSigningStates` thêm enum ở ngoài transaction trước; `20261115000200_AppendixAndSigning` thêm ba bảng, khóa/index/CHECK/trigger/RLS. Không sửa migration baseline, không tự áp lên Supabase. Sau khi review áp bằng QTKD.DbTool theo `DB/README.md`.

Phụ lục seed/legacy chưa có `contract_appendix_detail` vẫn hiện metadata trong danh sách chung. Endpoint phụ lục có cấu trúc không tự suy diễn loại điều chỉnh/người tạo từ dữ liệu cũ: danh sách riêng chỉ lấy hồ sơ đã có chi tiết, truy cập hoặc gửi ký hồ sơ cũ trả `APPENDIX_DETAILS_UNAVAILABLE` (409). Cần bổ sung dữ liệu từ nguồn nghiệp vụ trước khi xử lý các hồ sơ đó.

Windows Application Control từng chặn nạp DLL (`0x800711C7`) khi scaffolding và vẫn chặn test runner .NET, kể cả ngoài sandbox. Migration SQL và frozen snapshot additions được viết thủ công theo model. Sau khi EF CLI chạy được, đã kiểm tra `has-pending-model-changes`: không có thay đổi; EF parity trên PGlite khớp 35 bảng, 334 cột, 109 khóa/FK, 136 index, 3 sequence, 20 enum. Một lỗi mapping có sẵn đăng ký hai CLR enum cho cùng `active_status` được sửa ở persistence boundary bằng converter; không đổi schema hay API khu vực.

Kiểm chứng thực tế trong phiên: solution build thành công; 8 kiểm tra SQL mới trên PGlite tạm đạt; 3 kiểm tra Identity offline đạt; EF model/SQL parity đạt; DbTool migrate 12 migration, seed hai lần, adopt idempotent và migrate tiếp trên DB kiểu Prisma đều đạt trên DB tạm. `npm run check` hiện dừng vì Node 26 không còn nhận flag cũ `--experimental-transform-types`; engines repo yêu cầu Node 22/24. Các bước được chạy riêng bằng Node. Kiểm tra SQL mới chạy bằng `npm.cmd run test:appendix-signing`. Suite .NET đã biên dịch nhưng chưa chạy được do chính sách Windows; chưa kiểm tra SMTP thật, trình duyệt whiteboard, HTTP end-to-end hoặc áp migration trên Supabase.

Kiểm tra UI tĩnh theo [checklist](../signatures/WHITEBOARD-CHECKLIST.md). Calibration dùng bản sao một file trong thư mục tạm `qtkd-signing-qa-*`: đổi tabindex canvas thành -1 đã được agent độc lập phát hiện; chứng minh kiểm tra bắt được lỗi keyboard reach. Chưa chứng minh kích thước/overflow/gesture bằng trình duyệt. Không thay đổi các màn FE nghiệp vụ.
