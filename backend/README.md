# Backend QTKD

API ASP.NET Core trên .NET 10, bốn tầng Api / Application / Domain / Infrastructure, dùng EF Core với PostgreSQL. Kiến trúc và cách thêm module: [STRUCTURE.md](../docs/architecture/STRUCTURE.md). Danh sách endpoint: [docs/api](../docs/api/README.md).

| Thư mục | Nội dung |
| --- | --- |
| `src/QTKD.Api` | Controller, xác thực, policy, filter, middleware lỗi, `Program.cs` |
| `src/QTKD.Application` | Service, DTO, validator theo module; interface repository |
| `src/QTKD.Domain` | Entity, enum, quy tắc nghiệp vụ |
| `src/QTKD.Infrastructure` | Repository EF Core, cấu hình bảng, migration, tác vụ nền, gửi email, xuất tệp |
| `src/QTKD.DbTool` | Kiểm tra kết nối, áp migration, seed |
| `tests/` | Unit test, integration test, script kiểm thử luồng |
| `Start-Api.ps1`, `scripts/` | Chạy API với cấu hình local |

## Chạy API

Cài đặt lần đầu theo [README gốc](../README.md#4-cài-đặt-và-chạy). Từ gốc repo:

```powershell
./backend/Start-Api.ps1 -ValidateOnly   # chỉ kiểm tra cấu hình, không kết nối
./backend/Start-Api.ps1
```

| Tùy chọn | Tác dụng |
| --- | --- |
| `-ValidateOnly` | Kiểm tra cấu hình rồi dừng |
| `-NoBuild` | Bỏ bước build API; DbTool vẫn được build |
| `-Migrate` | Áp migration còn thiếu rồi chạy API; chỉ người phụ trách DB dùng |
| `-ApiEnvFile`, `-DatabaseEnvFile` | Dùng file cấu hình ở vị trí khác |

Script đọc `backend/.env`. Khi `ConnectionStrings__Identity` để trống, script chuyển `DIRECT_URL` trong `DB/.env` sang định dạng Npgsql, gồm cả `sslmode` và `sslrootcert`. Nếu database còn migration chưa áp, script dừng. API không tự migrate hay seed.

`dotnet run` trực tiếp không đọc `backend/.env`; chỉ dùng khi đã đặt biến môi trường hoặc user secrets.

- API: https://localhost:7156
- `/health/live` chỉ cho biết tiến trình đang chạy, không kiểm tra database.

## Cấu hình

Biến môi trường được ưu tiên hơn `backend/.env`. Không ghi giá trị bí mật vào `appsettings.json`, README, log hoặc `.env.example`.

| Khóa | Ý nghĩa |
| --- | --- |
| `Jwt__SigningKey` | Bắt buộc, ngẫu nhiên, tối thiểu 32 byte |
| `ConnectionStrings__Identity` | Chuỗi Npgsql thay cho `DB/.env`; thường để trống |
| `Cors:Origins`, `AllowedHosts` | Trong `appsettings.json`; sửa khi đổi địa chỉ chạy |
| `Storage__Root` | Nơi lưu tệp đính kèm; mặc định `src/QTKD.Api/.data/uploads`. Script chạy không nạp khóa này từ `.env`, phải đặt biến môi trường |
| `Signing__*`, `SigningMail__*` | Ký điện tử và email mời ký |
| `PasswordRecovery__Smtp__*` | Email mã OTP khi quên mật khẩu |

Tệp đính kèm không nằm trong database. Hai máy dùng chung database nhưng khác thư mục lưu tệp sẽ không tải được tệp của nhau.

## Email và liên kết ký

Doanh nghiệp ký trước ở bước ký duyệt, khách hàng ký sau. Người ký mở liên kết riêng, vẽ chữ ký rồi bấm xác nhận; không cần đăng nhập. Liên kết có quyền ký nên không chia sẻ.

**Khi chạy local**, liên kết ký in ra terminal backend dưới dạng `DEV WHITEBOARD URL (no email sent): ...`, không gửi email. Muốn thử gửi thật, đặt `Signing__DevelopmentPrintLinks=false`. Cờ này không có tác dụng ngoài môi trường Development.

**Gửi email thật**, điền trong `backend/.env`:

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

- Không khai báo `SigningMail` thì dùng chung SMTP của `PasswordRecovery`. Đã khai báo thì dùng toàn bộ mục đó, không trộn hai máy chủ.
- Thiếu cấu hình SMTP, API trả `SIGNING_MAIL_NOT_CONFIGURED`.
- `localhost` chỉ mở được trên máy chạy API. Để người khác ký, đặt `Signing__PublicBaseUrl` thành địa chỉ HTTPS họ truy cập được và thêm vào `AllowedHosts`.
- Với Gmail: `smtp.gmail.com`, cổng 587, mật khẩu là [App Password](https://support.google.com/accounts/answer/185833), không phải mật khẩu đăng nhập.

## Swagger và email OTP

Ở môi trường Development, mở [Swagger](https://localhost:7156/swagger/index.html). Swagger hiện có ba tài liệu: xác thực, sản lượng, thanh toán. Để thử API cần đăng nhập:

1. Gọi `POST /api/v1/auth/login` với header `X-QTKD-CSRF: 1`.
2. Lấy `accessToken`, dán vào **Authorize**.

Để gửi mã OTP quên mật khẩu, đặt các biến `PasswordRecovery__Smtp__Enabled`, `__Host`, `__Port`, `__From`, `__Username`, `__Password` trong `backend/.env`. Khi không dùng `Start-Api.ps1`, có thể đặt trong `src/QTKD.Api/appsettings.Local.json` (đã được Git ignore). Máy chủ SMTP phải hỗ trợ STARTTLS. API trả `202` khi đã nhận yêu cầu; gửi thư lỗi thì log ghi `PASSWORD_RECOVERY_DELIVERY_FAILED`.

## Kiểm thử

Từ `backend/`:

```powershell
dotnet test tests/QTKD.UnitTests
dotnet test tests/QTKD.IntegrationTests
```

Integration test chạy trên SQLite trong bộ nhớ; ca cần PostgreSQL bị bỏ qua khi chưa cấu hình. Chạy `npm ci` trong `DB/` trước vì có ca kiểm tra bcrypt bằng Node. Đầy đủ các mức test và biến môi trường: [docs/testing](../docs/testing/README.md).
