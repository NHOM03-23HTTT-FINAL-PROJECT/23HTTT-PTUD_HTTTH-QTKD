# QTKD Identity backend — TASK-022/023

.NET 10, Api/Application/Domain/Infrastructure. Identity Core custom store trên schema qtkd hiện có, EF Core quản lý migration (`QtkdDbContext`, áp bằng `src/QTKD.DbTool`); phần lớn module vẫn đọc/ghi bằng SQL qua Npgsql.
Đọc docs/specs/identity/TASK-022-023-PLAN.md và ADR 0001–0003 trước khi sửa hợp đồng auth.

## Hiện trạng

Có source login/JWT/session/refresh/logout/change-password, đặt lại mật khẩu qua OTP, quản lý users/departments/role grants, policy và integration tests.
Đã build solution và kiểm tra Identity, OpenAPI, OTP qua TestServer với SQLite và hộp thư giả lập. Cần kiểm tra thêm trên PostgreSQL test và relay SMTP của nhóm.
Tài liệu API: ../docs/specs/identity/list_api-auth.md. Bằng chứng kiểm tra: ../docs/testing/test-cases/identity.md.

## Chuẩn bị và chạy

1. Cài .NET SDK 10.0.403 (global.json cho phép bản vá mới trong feature band), Node/npm phù hợp DB/frontend.
2. Nhận backend/.env và DB/.env qua kênh bảo mật của nhóm. Từ backend/, chạy `dotnet restore QTKD.slnx`, rồi `dotnet build src/QTKD.Api/QTKD.Api.csproj --no-restore`; global.json áp dụng theo thư mục chạy lệnh.
3. Với DB chung đã chuẩn bị, chỉ kiểm tra connection/migrate:status từ DB/. Chỉ phụ trách DB mới cần adopt/deploy/seed theo DB/README.md; không dùng `dotnet ef database update`, EnsureCreated hoặc reset DB ứng dụng.
4. Khi dùng override: ConnectionStrings:Identity là Npgsql key=value connection string, `SSL Mode=VerifyFull`, PostgreSQL direct/session port 5432; Jwt:SigningKey ngẫu nhiên ít nhất 32 byte. Không dùng service key hoặc API URL thay connection string.
5. dotnet run --project backend/src/QTKD.Api --launch-profile https. API mặc định https://localhost:7156.

Để dùng file .env local đã chuẩn bị, xem [hướng dẫn fullstack](../docs/setup/LOCAL-FULLSTACK.md). Chạy từ gốc repo `./backend/Start-Api.ps1 -ValidateOnly`, rồi `./backend/Start-Api.ps1`. Launcher đọc backend/.env, giữ ConnectionStrings__Identity trống để tự chuyển URI từ DB/.env; không in secret. Plain dotnet run ở bước 5 chỉ phù hợp khi đã export biến môi trường hoặc dùng user secrets, không tự đọc backend/.env.

Launcher kiểm tra migration EF Core trước khi chạy API; nếu còn pending hoặc DB lỗi thì dừng, không chạy API với schema thiếu. `-ValidateOnly` vẫn chỉ kiểm tra cấu hình offline. Người phụ trách DB có thể chạy `./backend/Start-Api.ps1 -Migrate` để áp dụng các migration còn thiếu, kiểm tra lại rồi chạy API. Cả hai bước dùng đúng connection đã nạp cho API (`ConnectionStrings__Identity`, gồm override/TLS/CA), không chuyển sang một DIRECT_URL khác. Không tự adopt, seed hay reset dữ liệu. Migration dùng `QTKD.DbTool`, không đưa `Database.Migrate()` vào tiến trình API. `-NoBuild` chỉ bỏ build API; DbTool vẫn được build để kiểm tra đúng danh sách migration hiện tại.

Launcher hiện chuyển sslmode nhưng chưa chuyển sslrootcert. Khi dùng CA tại DB/.env.supabase-ca.crt, chạy trong terminal BE từ gốc repo:

```powershell
$env:PGSSLROOTCERT = (Resolve-Path -LiteralPath './DB/.env.supabase-ca.crt').Path
./backend/Start-Api.ps1
```

CA PostgreSQL này khác HTTPS development certificate. Chạy `dotnet dev-certs https --trust` một lần để tin cậy HTTPS local. ValidateOnly không kiểm tra kết nối DB hoặc đọc CA.

Có thể đặt secret bằng environment Jwt__SigningKey và ConnectionStrings__Identity hoặc dotnet user-secrets của project. Không commit giá trị vào appsettings, README, log hoặc .env.example. Thiếu cấu hình, ứng dụng fail startup.
Các giá trị timeout/Cors:Origins ở appsettings.json là cấu hình không nhạy cảm. Cấu hình AllowedHosts và origins đúng khi đổi host.
Liveness /health/live chỉ chứng minh tiến trình chạy, không chứng minh kết nối DB.

FE dùng Vite proxy /api tới backend; bật VITE_AUTH_MODE=api. Cookie Secure đòi trình duyệt hỗ trợ ngữ cảnh localhost an toàn hoặc frontend HTTPS. Không tắt Secure để chạy production.

## Email mời ký và whiteboard mô phỏng

**Kiểm thử local không cần SMTP:** `Development` mặc định bật `Signing:DevelopmentPrintLinks`. Bấm gửi ký như bình thường; worker in `DEV WHITEBOARD URL (no email sent): https://...` trong terminal BE. Mở URL để tạo nét và xác nhận ký khách hàng. Sau đó worker in URL của doanh nghiệp, vẫn giữ thứ tự ký. Với phiên đã gửi thất bại, bấm **Gửi lại email ký** để xử lý ngay. Trong chế độ này, trạng thái gửi là giao nhận mô phỏng qua terminal, không có email thật. Đặt `Signing__DevelopmentPrintLinks=false` trong `backend/.env` để thử Gmail thật. Cờ này luôn bị bỏ qua ngoài Development, kể cả khi đặt true. Các URL là liên kết riêng có quyền ký; chỉ dùng terminal local để kiểm thử.

Trong Development, URL whiteboard mặc định là `https://localhost:7156/api/v1/signing/public/{token}`. Mỗi bên có token riêng; email doanh nghiệp chỉ được gửi sau khi khách hàng ký. Người nhận mở URL không cần đăng nhập, tạo bất kỳ nét nào bằng chuột/chạm/phím cách/phím mũi tên rồi bấm **Xác nhận ký**. Tương tác với bảng chưa gửi chữ ký; lỗi lưu cho phép thử lại với nét đã vẽ. Phiên đóng, hết hạn hoặc chưa tới lượt sẽ bị BE chặn.

`Start-Api.ps1` nạp các khóa `Signing__*`, `SigningMail__*` và `PasswordRecovery__Smtp__*` được hỗ trợ từ `backend/.env`; biến môi trường có sẵn được ưu tiên và được khôi phục sau khi API dừng. Nếu không có section `SigningMail`, thư ký dùng chung SMTP OTP tại `PasswordRecovery:Smtp`. Nếu có section `SigningMail`, toàn bộ cấu hình của section đó được dùng, không trộn tài khoản/mật khẩu của hai relay. Cấu hình SMTP thiếu sẽ trả `SIGNING_MAIL_NOT_CONFIGURED`, không tạo phiên ký chờ email vô thời hạn.

Nếu cần relay riêng, điền trong `backend/.env` đã được Git ignore:

```dotenv
Signing__PublicBaseUrl=https://localhost:7156
SigningMail__Enabled=true
SigningMail__Host=smtp.example.com
SigningMail__Port=587
SigningMail__EnableSsl=true
SigningMail__From=sender@example.com
SigningMail__Username=
SigningMail__Password=
```

Điền username/password riêng nếu relay yêu cầu, không gửi secret qua chat hoặc commit. Khởi động lại BE sau khi đổi cấu hình. `localhost` chỉ mở được trên chính máy chạy API; để người nhận ở máy khác ký, đặt `Signing__PublicBaseUrl` thành địa chỉ API HTTPS họ truy cập được và cấu hình `AllowedHosts` tương ứng. Production không có URL mặc định. Whiteboard và POST xác nhận chạy cùng origin của API, không dùng URL frontend.

Với Gmail, dùng `SigningMail__Host=smtp.gmail.com`, cổng `587`, `EnableSsl=true`, `From` và `Username` là địa chỉ Gmail gửi thư. Bật 2-Step Verification và tạo [App Password](https://support.google.com/accounts/answer/185833), điền mật khẩu ứng dụng vào `SigningMail__Password` tại `.env` (không dùng mật khẩu đăng nhập Gmail). Đây là xác thực máy chủ gửi mail; người nhận ký không nhập OTP. Nếu tài khoản Workspace không cho tạo App Password, cần quản trị viên cho phép hoặc dùng relay được cấp.

Mã phụ lục mới dùng sequence DB riêng, dạng `PL-000001` tới `PL-999999`; không quay vòng khi hết dải. Migration `20261117151031_AppendixCodeSequence` giữ nguyên mã hồ sơ cũ và bắt đầu sau mã PL 6 chữ số lớn nhất hiện có. Cấp số theo sequence có thể có khoảng trống khi transaction rollback; mã đã cấp không được tái sử dụng.

## Swagger và email OTP

Khi chạy API ở `Development`, mở [Swagger UI](https://localhost:7156/swagger/index.html) hoặc [OpenAPI JSON](https://localhost:7156/openapi/v1.json). Gọi `POST /api/v1/auth/login` với `X-QTKD-CSRF` bằng `1`, lấy `accessToken` và dán token vào **Authorize** để thử `GET /api/v1/auth/session`. Trình duyệt giữ refresh cookie cho các thao tác cần cookie. Origin của Swagger phải thuộc `Cors:Origins`.

Để bật gửi OTP, thêm cấu hình dưới đây vào `backend/src/QTKD.Api/appsettings.Local.json` đã được Git ignore, hoặc đặt các biến môi trường tương ứng như `PasswordRecovery__Smtp__Enabled` và `PasswordRecovery__Smtp__Password`. Chọn relay SMTP có STARTTLS và người gửi được phép. Dùng tài khoản ứng dụng có email công ty nhận được thư để QA.

```json
{
  "PasswordRecovery": {
    "Smtp": {
      "Enabled": true,
      "Host": "smtp.example.com",
      "Port": 587,
      "From": "recovery@example.com",
      "Username": "",
      "Password": ""
    }
  }
}
```

Điền `Username` và `Password` qua kênh cấu hình riêng nếu relay yêu cầu xác thực. Khởi động lại backend sau khi cập nhật cấu hình. Với `VITE_AUTH_MODE=api`, mở **Quên mật khẩu?**, nhập tài khoản có email nhận được thư và hoàn tất luồng bằng mã trong hộp thư. API trả `202` khi đã nhận yêu cầu vào hàng đợi trong bộ nhớ. Lỗi giao thư được ghi bằng mã sự kiện `PASSWORD_RECOVERY_DELIVERY_FAILED`. Có thể yêu cầu mã mới sau thời gian chờ. Bảng `qtkd.password_otp` hiện có đủ cột cho luồng này.

## Kiểm thử

Từ backend/: `dotnet test QTKD.slnx`. Mặc định SQLite in-memory với Identity/JWT middleware thật; không thay bằng auth handler luôn thành công. Test parser launcher độc lập từ gốc repo: `./backend/tests/LocalEnvironment.Tests.ps1`.
Chạy npm ci trong DB trước kiểm tra bcrypt hai chiều. Bộ test PostgreSQL dùng project test Supabase riêng và cần hai biến môi trường được mô tả trong tài liệu kiểm thử. Không tự dùng DB ứng dụng làm DB test.

## Ranh giới

- Application chỉ tham chiếu Domain; Api composition root đăng ký Infrastructure qua DI.
- UserManager xử lý user/password/email qua custom store. Vai trò/quyền qua IIdentityService; không dùng RoleManager mặc định.
- Runtime grants ở DB; FE permission constants phục vụ prototype/hiển thị.
- ResourceAccess handler không thay việc module sở hữu kiểm tra scope, trạng thái và assignee trong transaction.
- Logging vận hành có correlation/actor; audit interceptor append-only thuộc TASK-024, chưa triển khai ở đây.
- UI quản trị Identity vẫn chưa đầy đủ.


Contracts CRUD and cancellation integration: [setup](GETTING-STARTED.md).
