# Frontend QTKD

React 18, TypeScript, Vite, Tailwind CSS 4. Frontend chỉ gọi API thật, không có dữ liệu mẫu. Quy định giao diện: [figma-design-system.md](../figma-design-system.md).

## Chạy

Cần backend đang chạy ở `https://localhost:7156`, xem [README gốc](../README.md#4-cài-đặt-và-chạy).

```powershell
npm ci
npm run dev        # http://localhost:5173
```

| Biến | Đặt ở | Ý nghĩa |
| --- | --- | --- |
| `VITE_SESSION_IDLE_MINUTES` | `frontend/.env.local` | Số phút không thao tác trước khi kết thúc phiên, mặc định 30. Backend vẫn áp giới hạn riêng |
| `QTKD_API_PROXY` | Biến môi trường của terminal | Địa chỉ API khác mặc định cho Vite proxy |

Giữ đúng `localhost:5173`; dùng địa chỉ IP hoặc cổng khác thì cookie đăng nhập không hoạt động. Biến `VITE_*` lộ ra trình duyệt nên không chứa bí mật.

## Thư mục

```text
src/
  app/          Provider phiên đăng nhập, router, chặn quyền theo route
  components/   Component dùng chung: nút, bảng, form, thông báo, tệp, nhãn trạng thái
  constants/    Route, vai trò và quyền, menu điều hướng
  config/       Cấu hình phiên
  features/     Mỗi phân hệ một thư mục
  hooks/        Hook dùng chung: tự lưu nháp, tự làm mới...
  layouts/      Khung trang đăng nhập và khung trang chính
  lib/          HTTP client, phiên đăng nhập, bản nháp
  styles/       Biến màu, kích thước và CSS chung
  utils/        Định dạng ngày, tiền; quy tắc liên hệ
tests/          Test HTTP, phiên, route và nghiệp vụ
```

| Phân hệ | Nội dung |
| --- | --- |
| `auth` | Đăng nhập, quên và đổi mật khẩu |
| `dashboard` | Trang làm việc theo vai trò |
| `customers` | Khách hàng, hồ sơ xuất hóa đơn |
| `areas` | Khu vực khai thác |
| `contracts` | Hợp đồng, phụ lục, phê duyệt, gia hạn, chấm dứt, ký |
| `pricing` | Bảng giá |
| `outputs` | Sản lượng, khóa kỳ |
| `payments` | Bảng thanh toán |
| `notifications`, `audit-logs`, `users` | Thông báo, nhật ký, quản trị tài khoản |

Trong một phân hệ: `api/` gọi backend, `pages/` là màn hình, `components/`, `hooks/`, `types/` dùng riêng cho phân hệ đó.

## Gọi API

- Dùng `apiRequest` trong `lib/http/client.ts`, hoặc `api` trong `features/contracts/api/contractHttp.ts` nếu module đang dùng. Không gọi `fetch` trực tiếp trong trang hay component.
- Client tự gắn token, header CSRF và làm mới phiên. Token chỉ nằm trong bộ nhớ, không lưu vào Web Storage.
- 401 là phiên không còn hiệu lực. 403 là thiếu quyền; không đăng xuất người dùng.

## Route và quyền

- Đường dẫn khai báo ở `constants/routes.ts`, gắn trang ở `app/router/AppRouter.tsx`.
- Màn nghiệp vụ bọc trong `BusinessRoute` với `permission` hoặc `roles`. Đặt `apiReady` khi màn đã nối API, nếu không trang chỉ hiện "Chức năng chưa sẵn sàng".
- Quyền lấy từ backend. Ẩn nút hay chặn route chỉ để hiển thị, backend luôn kiểm tra lại.

## Kiểm tra

```powershell
npm run typecheck
npm run test:auth   # chạy toàn bộ test trong tests/
npm run build
```
