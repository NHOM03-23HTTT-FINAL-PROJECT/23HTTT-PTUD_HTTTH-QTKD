---
name: qtkd-implement
description: Dùng khi triển khai hoặc sửa một chức năng QTKD theo đặc tả SYS, ở backend, frontend hoặc cả hai; khi tạo API, nối màn hình với API, thay mock bằng API thật, hoặc khi nghi một nút đang gọi sai endpoint, sai quyền hay sai dữ liệu.
---

# Triển khai một chức năng theo đặc tả

Đọc `AGENTS.md` trước. Task đổi quyền, tiền, ký duyệt hoặc migration đi theo `qtkd-task` và phải có kế hoạch được duyệt.

| Bước | Làm khi | Cách làm |
| --- | --- | --- |
| Đọc đặc tả | Luôn làm; lỗi nhỏ thì chỉ đọc phần liên quan | Skill `qtkd-read-spec` |
| 1. Lập bảng nối | Có gọi API | Mục 1 |
| 2. Tạo hoặc sửa API, DB | Bảng nối có API thiếu hoặc sai | Mục 2 |
| 3. Dựng giao diện | Có màn hình mới hoặc đổi bố cục | Mục 3 |
| 4. Nối API vào giao diện | Màn hình có đọc hoặc ghi dữ liệu | Mục 4 |
| 5. Kiểm tra và tự soát | Luôn làm | Mục 5 |

Bước không có điều kiện tương ứng thì bỏ qua. Trong mọi bước, viết code theo `qtkd-clean-code`.

## 1. Lập bảng nối

Mỗi thao tác của người dùng hoặc bước hệ thống trong đặc tả là một dòng:

| Bước đặc tả | Nút hoặc thời điểm tải | Method, đường dẫn | Quyền | Gửi | Nhận | Lỗi → giao diện |
| --- | --- | --- | --- | --- | --- | --- |

Tìm API có sẵn trước khi thêm mới, theo thứ tự:

1. `docs/specs/<module>/README.md`: danh sách endpoint của module.
2. Controller trong `backend/src/QTKD.Api/Controllers/<Module>/`: **nguồn đúng nhất** về đường dẫn, quyền và dữ liệu.
3. `docs/api/list_api-<module>.md`: có thể cũ hơn code. Mục ghi "đề xuất" chưa chắc tồn tại.

Tên giống nhau chưa đủ. Mở service để xác nhận endpoint làm đúng bước đó, với đúng vai trò và trạng thái. Đã có thì dùng lại; thiếu trường thì mở rộng DTO; chỉ tạo endpoint mới khi không có cái nào phục vụ bước đó.

## 2. Tạo hoặc sửa API, DB

Theo "Mẫu module" trong `docs/architecture/STRUCTURE.md`, bản mẫu là Notifications. Module đang theo kiểu cũ thì giữ kiểu của module đó.

| Từ đặc tả | Thành |
| --- | --- |
| Tác nhân | `[Authorize(Policy = "<quyền>")]`; quyền lấy từ `PermissionCatalog` |
| Phạm vi, người được giao, trạng thái | Kiểm tra trong service, lọc trong repository |
| Dữ liệu vào, trường bắt buộc | DTO request và validator |
| Dòng cơ bản | Một phương thức service |
| Dòng A, E | `BusinessException(mã, HTTP, chi tiết)` |
| Hậu điều kiện, nhật ký | Ghi cùng một transaction |

- Đường dẫn: `/api/v1/<tài nguyên số nhiều>`. Đọc dùng `GET`. Thao tác nghiệp vụ dùng `POST /{id:guid}/<động từ>`, ví dụ `/submit`, `/lock`.
- Action ghi có `[RequireCsrf]`. Tạo mới chống gửi lặp; sửa thì gửi phiên bản đang xem và trả 409 khi đã cũ.
- Mã lỗi viết `CHỮ_HOA_GẠCH_DƯỚI`, dùng lại mã có sẵn trước. HTTP: 400 hoặc 422 dữ liệu sai, 401 hết phiên, 403 thiếu quyền, 404 không thấy hoặc ngoài phạm vi, 409 xung đột trạng thái, phiên bản, trùng.
- Danh sách lọc, sắp xếp và phân trang ở DB.
- Quyền mới: thêm vào `PermissionCatalog`, migration cấp quyền và `demo-seed.json`.

Test theo mục "Thêm một module mới" trong STRUCTURE.md: validator, service với repository giả, API với quyền và CSRF, repository trên SQLite. Khóa dòng thì thêm test PostgreSQL trên DB tạm.

## 3. Dựng giao diện

Làm theo skill `qtkd-figma` và `figma-design-system.md`: chọn khung mẫu, dùng component và token có sẵn. Chưa có khung Figma thì hỏi người dùng muốn vẽ trước hay dựng theo khung mẫu gần nhất.

## 4. Nối API vào giao diện

Mỗi module gọi API qua một file trong `features/<module>/api`. Trang và component không gọi `fetch` trực tiếp.

- **Client:** dùng đúng client mà file API của module đang import: `apiRequest` ở `lib/http/client.ts`, hoặc `api` ở `contracts/api/contractHttp.ts`. Hai bên có lớp `ApiError` khác nhau (`detail` và `details`), import nhầm thì `instanceof` luôn sai. Gửi tệp bằng `FormData` thì dùng `api`, vì `apiRequest` luôn đặt kiểu JSON. Cả hai tự gắn token, CSRF và tiền tố `/api/v1`.
- **Kiểu:** đặt ở `types/`, khớp tên và khả năng null của DTO trong C#. Enum khớp từng giá trị.
- **Tải dữ liệu:** hook nhận `AbortSignal`, bỏ kết quả của lần gọi cũ khi bộ lọc đổi.
- **Thao tác ghi:** khóa nút khi đang gửi, chỉ báo thành công sau khi API trả thành công, rồi tải lại dữ liệu liên quan.
- **Lỗi:** mỗi mã lỗi trong bảng nối có câu báo tiếng Việt trong `utils`. Lỗi gắn với trường thì hiện tại trường. 403 không đăng xuất người dùng. 409 do phiên bản cũ thì mời tải lại, giữ dữ liệu đang nhập.
- **Quyền:** route và nút dùng cùng mã quyền với `[Authorize]` của endpoint. Route nghiệp vụ bật `apiReady` trong `AppRouter.tsx` khi đã nối API thật.
- **Hiển thị `code`, gọi API bằng `id`,** trừ khi endpoint nhận mã.
- Nối xong thì bỏ dữ liệu giả của chức năng đó.

## 5. Kiểm tra và tự soát

Với từng dòng của bảng nối:

1. Bấm nút hoặc mở màn hình, xem tab Network: đúng method, đường dẫn, nội dung gửi.
2. Dữ liệu trên màn hình khớp phản hồi, tải lại trang vẫn đúng.
3. Thử một tài khoản thiếu quyền, một hồ sơ ngoài phạm vi và một lỗi trong đặc tả.

Sau đó:

1. Tự soát theo mục 4 của `qtkd-clean-code`, gồm chạy các lệnh trong `AGENTS.md`.
2. API đổi thì cập nhật `docs/api/list_api-<module>.md` và danh sách endpoint trong `docs/specs/<module>/README.md`.

Không có môi trường để chạy thì ghi rõ dòng nào chưa kiểm tra.
