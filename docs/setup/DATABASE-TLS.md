# Kết nối PostgreSQL qua TLS

Dùng khi `npm run connection:check`, migrate, seed hoặc `Start-Api.ps1` báo lỗi chứng chỉ hay kết nối. `connection:check` (chạy trong `DB/`) chỉ thực hiện `SELECT 1`, in mã lỗi và không in chuỗi kết nối.

## Cấu hình chứng chỉ CA

1. Trong Supabase, vào **Database Settings > SSL Configuration > Download certificate**. Lưu thành `DB/.env.supabase-ca.crt`; Git đã ignore file này.
2. Trong `DB/.env`, giữ URI lấy từ **Connect** và đặt phần query:

   ```text
   ?schema=qtkd&sslmode=verify-full&sslrootcert=./.env.supabase-ca.crt
   ```

3. Chạy lại `npm run connection:check`.

Đường dẫn tương đối được tính từ thư mục chứa `DB/.env`. Đường dẫn tuyệt đối phải URI-encode, ví dụ `C%3A%2Fcerts%2Fca.crt`; dùng `/`, không dùng `\`. Công cụ DB và `Start-Api.ps1` đọc cùng cấu hình này, không cần đặt thêm biến môi trường.

Máy đã tin cậy CA thì bỏ được `sslrootcert`. CA này khác chứng chỉ HTTPS của `localhost`.

Không tắt xác minh bằng `sslmode=no-verify`, `NODE_TLS_REJECT_UNAUTHORIZED=0` hay cách tương tự.

## Lỗi thường gặp

| Dấu hiệu | Xử lý |
| --- | --- |
| Chứng chỉ tự ký hoặc không xác minh được bên cấp | Kiểm tra CA đúng project. Mạng có kiểm tra TLS thì hỏi quản trị mạng |
| Tên máy chủ không khớp chứng chỉ | Dùng nguyên hostname từ Connect, không thay bằng IP |
| Chứng chỉ hết hạn | Kiểm tra đồng hồ máy và tải lại CA |
| `ENOENT`, "sslrootcert file does not exist" | Kiểm tra tên và vị trí file CA |
| `ENOTFOUND`, `EAI_AGAIN` | Lỗi DNS hoặc hostname, không phải lỗi CA |
| `ENETUNREACH`, `ETIMEDOUT` | Mạng không có IPv6: dùng URI Session pooler cổng 5432, gồm cả username của pooler |
| `28P01`, `28000` | Sai mật khẩu database, username hoặc chưa encode ký tự đặc biệt. Mật khẩu này khác `SEED_PASSWORD` |

Nguồn: [Supabase SSL](https://supabase.com/docs/guides/database/connecting-to-postgres#ssl), [tải CA](https://supabase.com/docs/guides/platform/ssl-enforcement).
