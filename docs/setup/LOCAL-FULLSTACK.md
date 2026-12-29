# Cài đặt đầy đủ trên máy local

Dùng tài liệu này khi cần dựng database mới hoặc muốn hiểu kỹ từng bước cấu hình. Chỉ cần chạy hệ thống với database chung thì theo [README gốc](../../README.md#4-cài-đặt-và-chạy).

## 1. Công cụ

| Công cụ | Phiên bản |
| --- | --- |
| .NET SDK | 10.0.4xx, từ 10.0.401, theo `backend/global.json` |
| Node.js | 24.11 trở lên (hoặc 22.18+ của nhánh 22) |
| PowerShell | Có sẵn trên Windows |

Kiểm tra bằng `node --version` và `dotnet --list-sdks`. Chạy lệnh .NET từ `backend/` để dùng đúng `global.json`.

## 2. File cấu hình

| File | Nội dung |
| --- | --- |
| `DB/.env` | `DIRECT_URL` là chuỗi kết nối database; `SEED_PASSWORD` là mật khẩu tài khoản demo |
| `DB/.env.supabase-ca.crt` | Chứng chỉ CA của database, nếu máy chưa tin cậy |
| `backend/.env` | `Jwt__SigningKey`; tùy chọn chuỗi kết nối riêng và cấu hình email |
| `frontend/.env.local` | `VITE_SESSION_IDLE_MINUTES=30` |

Nhận các file này qua kênh riêng của nhóm. Dựng môi trường riêng thì chép từ `.env.example` cùng thư mục rồi tự điền; `Jwt__SigningKey` là chuỗi ngẫu nhiên tối thiểu 32 byte. Không đưa giá trị thật lên Git và không đặt bí mật vào biến `VITE_*`.

`Start-Api.ps1` chọn chuỗi kết nối theo thứ tự:

1. Biến môi trường `ConnectionStrings__Identity`
2. `ConnectionStrings__Identity` trong `backend/.env`
3. Biến môi trường `DIRECT_URL`
4. `DIRECT_URL` trong `DB/.env`

## 3. Lấy chuỗi kết nối Supabase

Bỏ qua bước này nếu dùng database chung của nhóm.

1. Tạo project trên Supabase, đặt mật khẩu database riêng và chờ sẵn sàng.
2. Mở **Connect**, chọn **Direct connection** cổng 5432. Mạng chỉ có IPv4 thì chọn **Session pooler** cổng 5432 và giữ nguyên username. Không chọn Transaction pooler cổng 6543.
3. Điền mật khẩu database vào URI, URL-encode ký tự đặc biệt:

   ```dotenv
   DIRECT_URL="postgresql://<username>:<password-đã-encode>@<host>:5432/postgres?schema=qtkd&sslmode=verify-full&sslrootcert=./.env.supabase-ca.crt"
   ```

Tên database vẫn là `postgres`; schema `qtkd` do migration tạo. Hệ thống không dùng Supabase Auth, anon key hay service key. Lỗi chứng chỉ: xem [DATABASE-TLS.md](DATABASE-TLS.md).

## 4. Cài dependency

Làm theo [README gốc, mục 4.2](../../README.md#42-cài-dependency). Restore lỗi thì kiểm tra mạng tới `api.nuget.org` và `registry.npmjs.org`.

## 5. Chuẩn bị DB mới hoặc cập nhật schema

Các lệnh dưới đây **ghi vào database** mà `DIRECT_URL` trỏ tới. Với database chung, chỉ người phụ trách DB chạy. Pull code về không có nghĩa là phải migrate hay seed lại.

```powershell
Push-Location DB
npm run connection:check
npm run migrate:status
npm run migrate:deploy
npm run seed            # chỉ khi cần dữ liệu demo
npm run migrate:status
Pop-Location
```

- `migrate:deploy` chỉ áp migration còn thiếu. Không dùng `dotnet ef database update`, không xóa bảng `ef_migrations_history`.
- Seed chạy lại được: không ghi đè dữ liệu, không đổi mật khẩu tài khoản đã có.
- Seed báo trùng dữ liệu thì dừng và đối chiếu, không xóa dữ liệu để ép chạy.

Kiểm tra bằng [verify-supabase.sql](../../DB/scripts/verify-supabase.sql) trong SQL Editor. Database mới có 6 phòng ban, 11 vai trò và 13 tài khoản demo.

## 6. Chạy

Làm theo [README gốc, mục 4.4](../../README.md#44-chạy). Tùy chọn của `Start-Api.ps1`, cấu hình email và nơi lưu tệp: [backend/README.md](../../backend/README.md).

## 7. Kiểm tra sau khi chạy

1. Đăng nhập bằng một tài khoản demo. Trên database mới, hệ thống yêu cầu đổi mật khẩu.
2. Tải lại trang: phiên vẫn còn.
3. Mở một màn không có quyền: báo thiếu quyền và giữ phiên.
4. Đăng xuất rồi bấm quay lại: không xem được dữ liệu.

| Hiện tượng | Kiểm tra |
| --- | --- |
| `/health/live` trả 200 nhưng đăng nhập lỗi 500 | Log backend và kết nối database; `/health/live` không kiểm tra database |
| `CSRF_REJECTED` hoặc `SESSION_ENDED` ngay sau khi đăng nhập | Mở đúng `http://localhost:5173`, không gọi qua IP hay cổng khác |
| PowerShell chặn script | Xem Execution Policy của máy; không đổi chính sách toàn máy chỉ để chạy dự án |

Lỗi khác: [README gốc, mục 8](../../README.md#8-xử-lý-lỗi-thường-gặp).
