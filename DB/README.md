# Database QTKD

PostgreSQL trên Supabase, schema `qtkd`. EF Core quản lý toàn bộ schema; thư mục này chứa lệnh npm, test và tài liệu schema.

| Nội dung | Vị trí |
| --- | --- |
| DbContext | `backend/src/QTKD.Infrastructure/Persistence/QtkdDbContext.cs` |
| Entity, enum | `backend/src/QTKD.Domain/Entities`, `Enums` và thư mục theo module |
| Cấu hình bảng | `Persistence/Configurations/<Module>/` |
| Migration | `Persistence/Migrations/`; SQL viết tay ở `Migrations/Sql/` |
| Dữ liệu demo | `Persistence/Seed/demo-seed.json` |
| Công cụ DB | `backend/src/QTKD.DbTool` |
| Lịch sử migration | Bảng `qtkd.ef_migrations_history` |

Các thay đổi schema cần lưu ý khi tích hợp: [CHANGELOG.md](CHANGELOG.md). Lý do chọn kiểu dữ liệu và ràng buộc: [DECISIONS.md](data-dictionary/DECISIONS.md).

## Lệnh

Cần .NET SDK theo `backend/global.json`, Node.js 22.18+ (nhánh 22) hoặc 24.11+. `npm run check` và lệnh thêm migration cần thêm công cụ EF Core: `dotnet tool install --global dotnet-ef --version 10.0.3`. Chạy trong `DB/` sau `npm ci`:

| Lệnh | Tác dụng | Ghi lên database |
| --- | --- | --- |
| `npm run connection:check` | Thử kết nối bằng `SELECT 1` | Không |
| `npm run migrate:status` | Liệt kê migration đã áp và còn thiếu | Không |
| `npm run migrate:deploy` | Áp migration còn thiếu | **Có** |
| `npm run seed` | Chèn dữ liệu demo | **Có** |
| `npm run seed:check` | Kiểm tra dữ liệu demo, không kết nối | Không |
| `npm run check` | Kiểm tra schema trên PostgreSQL tạm, không kết nối Supabase | Không |

Dùng database chung thì chỉ chạy các lệnh đọc. Hai lệnh ghi dành cho người phụ trách DB. Không dùng `dotnet ef database update` và không chạy lại SQL thủ công trên database chung.

## Kết nối Supabase

1. Trong **Supabase > Connect**, lấy URI **Direct connection** cổng 5432. Mạng không có IPv6 thì dùng **Session pooler** cổng 5432. Không dùng Transaction pooler cổng 6543.
2. Điền vào `DB/.env` theo `.env.example`. Giữ `schema=qtkd` và `sslmode=verify-full`; URL-encode ký tự đặc biệt trong mật khẩu.
3. Đường dẫn `sslrootcert` tương đối được tính từ thư mục chứa `.env`. Lỗi chứng chỉ: xem [DATABASE-TLS.md](../docs/setup/DATABASE-TLS.md).

Sau khi migrate hoặc seed, dùng [scripts/verify-supabase.sql](scripts/verify-supabase.sql) để kiểm tra bằng truy vấn đọc.

## Thêm migration

1. Sửa entity và cấu hình bảng.
2. Từ `backend/`, sinh migration rồi đọc lại file:

   ```powershell
   dotnet ef migrations add <Ten> -p src/QTKD.Infrastructure -s src/QTKD.Infrastructure -c QtkdDbContext -o Persistence/Migrations
   ```

3. Model EF chỉ mô tả bảng, cột, khóa, index thường, sequence và enum. **CHECK, trigger, function, RLS, index biểu thức hoặc partial** phải viết bằng SQL: dùng `migrationBuilder.Sql(...)`, hoặc thêm file vào `Migrations/Sql` rồi gọi `MigrationSql.Run`.
4. Bảng mới phải bật RLS và thu hồi quyền của `anon`, `authenticated`.
5. Chạy `npm run check` trong `DB/`.
6. Ghi vào [CHANGELOG.md](CHANGELOG.md) nếu thay đổi ảnh hưởng tới module khác.

Không sửa migration đã áp trên database chung; thay đổi tiếp bằng migration mới. Đừng chạy API bản cũ trên schema mới khi migration bỏ hoặc đổi tên cột.

## Quy ước

- Khóa chính là `<bảng>_id`; khóa ngoại trỏ tới nó dùng cùng tên. Khóa ngoại mang vai trò giữ tên vai trò: `owner_id`, `created_by`.
- Ràng buộc và index: `<bảng>_pkey`, `<bảng>_<cột>_fkey`, `<bảng>_<cột>_key` (unique), `<bảng>_<cột>_idx`.
- Repository dùng EF Core LINQ. Khóa dòng bằng `.ForUpdate()` hoặc `.ForShare()` trong `Persistence/RowLocks.cs`; bảng chỉ dùng để lọc đặt trong `Any()` để không bị khóa.
- `audit_log` chỉ được thêm, không sửa hay xóa.
- Mã hồ sơ cấp bằng sequence nên có thể có khoảng trống khi giao dịch bị hủy; mã đã cấp không dùng lại.

## Dữ liệu demo

Seed có 6 phòng ban, 11 vai trò, 13 tài khoản và dữ liệu mẫu cho khách hàng, khu vực, hợp đồng, phụ lục, bảng giá, sản lượng, thanh toán, lượt duyệt, phiên ký. Tên đăng nhập dạng `demo.*`, email `example.invalid`, không có dữ liệu cá nhân thật. Danh sách tài khoản: [README gốc](../README.md#5-tài-khoản-demo).

- `SEED_PASSWORD` dài tối thiểu 12 ký tự, tối đa 72 byte UTF-8. Tài khoản mới phải đổi mật khẩu ở lần đăng nhập đầu.
- Chạy lại seed không ghi đè dữ liệu, không đặt lại mật khẩu và không khôi phục quyền đã gỡ.
- Tệp `demo-placeholder/...` chỉ là thông tin mô tả, không có tệp thật.

`scripts/seed-*.sql` và `cleanup-appendix-review.sql` là dữ liệu thử bổ sung cho bảng giá và rà soát phụ lục, cũng ghi lên database.

## Kiểm thử

`npm run check` gồm ba phần: đối chiếu quyền giữa dữ liệu demo, frontend và backend; so model EF với SQL migration; chạy `QTKD.DbTool` thật trên database trống. Test từng nghiệp vụ và test trình duyệt: [docs/testing](../docs/testing/README.md).

Test dùng PGlite, là PostgreSQL chạy trong tiến trình. Cách này không kiểm tra được phần riêng của Supabase như vai trò `anon`, pooler và TLS.
