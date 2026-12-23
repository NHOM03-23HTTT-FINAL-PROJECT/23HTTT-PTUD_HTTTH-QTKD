# Audit hiệu năng QTKD

**Ngày đo:** 22/12/2026  
**Phiên bản:** `main` tại `59aa4266` (#852), trùng `origin/main` sau khi pull fast-forward.

## Kết luận

- **Chuyển trang chậm chủ yếu do số lượt gọi PostgreSQL.** Frontend và API chạy trên máy local, còn API kết nối tới Supabase qua cấu hình hiện tại. Một lượt `SELECT 1` trên kết nối đã mở mất khoảng **28 ms**. Màn hình hợp đồng phát sinh **45 lệnh SQL**, tính cả dữ liệu, bộ lọc và kiểm tra phiên.
- **Điểm chậm nhất sau khi đăng nhập là danh sách tài khoản.** `GET /api/v1/users` mất khoảng **1,47 giây** để trả về 15 tài khoản, với **53 lệnh SQL**. Ba truy vấn tra cứu lặp lại cho từng tài khoản là nguyên nhân chính. Dashboard quản trị và màn hình nhật ký hệ thống cũng gọi endpoint này.
- **Lần mở đầu ở chế độ development chậm chủ yếu ở frontend.** Vite mất **4,59 giây** để hiện form đăng nhập lần đầu. Khi Vite đã xử lý các module, lần mở tiếp theo mất **0,58 giây**. Bản build hiện form trong **0,25–0,28 giây**.

## Điều kiện và cách đo

- Đo bằng Edge ở chế độ headless với tài khoản demo kinh doanh, kế toán và quản trị. So sánh Vite dev với bản build frontend. Backend chạy cấu hình Debug trong môi trường `Testing`, tắt worker nền để tránh tác động tới DB dùng chung và giảm nhiễu khi đếm SQL.
- Dùng số liệu thời gian của trình duyệt cho luồng giao diện, log request của API để đo backend và log EF Core để đếm lệnh SQL. Gọi lại từng endpoint riêng để tách truy vấn của nó khỏi các request song song. Tổng SQL theo màn hình được đếm trong lần chuyển trang quan sát được.
- Dùng `pg_stat_statements` và `EXPLAIN (ANALYZE, BUFFERS)` với các câu SELECT đại diện trong transaction read-only. Thời gian thực thi trong PostgreSQL và thời gian request HTTP được đo riêng.
- Kết quả phản ánh dữ liệu hiện tại và tải một người dùng. Chưa đo tải đồng thời, dữ liệu lớn, hoặc chi phí từ worker nền. Thời gian điều hướng có thể thay đổi theo độ trễ mạng, bộ nhớ đệm và vai trò.

## Kết quả đo

### Mở ứng dụng và đăng nhập

| Mốc đo | Thời gian |
| --- | ---: |
| Hiện form đăng nhập, Vite lần đầu | 4.590 ms |
| Hiện form đăng nhập, Vite đã warm | 577 ms |
| Hiện form đăng nhập, bản build | 250–275 ms |
| API đăng nhập lần đầu sau khi khởi động backend | 2.955 ms |
| API đăng nhập các lần tiếp theo | 576–614 ms |
| Từ gửi form đến khi dashboard kinh doanh tải xong, bản build | 1.545 ms |
| Từ gửi form đến khi dashboard kế toán tải xong, bản build | 1.008–1.096 ms |
| Từ gửi form đến khi dashboard quản trị tải xong, bản build | 2.122–2.147 ms |

### Các màn hình danh sách

Số đo dưới đây lấy từ bản build frontend với backend đã warm. Cột thời gian là số đo đại diện của API dữ liệu chính. Tổng SQL bao gồm các request phụ chạy khi mở cùng màn hình.

| Màn hình | API chính | Thời gian API | SQL của API chính | Tổng SQL khi mở màn hình |
| --- | --- | ---: | ---: | ---: |
| Khách hàng | `GET /customers` | 366 ms | 12 | 35 |
| Hợp đồng | `GET /contracts` | 319 ms | 11 | 45 |
| Tra cứu bảng giá | `GET /price-lists/lookup` | 346 ms | 12 | 45 |
| Bảng thanh toán | `GET /payments` | 402 ms | 14 | 37 |
| Sản lượng | `GET /outputs` | 374 ms | 12 | 48 |
| Quản lý tài khoản | `GET /users` | 1.470–1.503 ms | 53 | 76 |

Các đường dẫn API trong bảng dùng tiền tố `/api/v1`. Một số request chạy song song, nên tổng thời gian tải trang không bằng tổng thời gian của các API.

### Thời gian thực thi tại PostgreSQL

| Truy vấn đại diện | Thời gian thực thi |
| --- | ---: |
| Đọc một session | 0,045 ms |
| Đọc một tài khoản | 0,054 ms |
| Đọc quyền của một vai trò | 0,085 ms |
| Đọc danh sách 15 tài khoản | 0,085 ms |
| Đọc lịch sử một khu vực | 0,111 ms |
| Đọc trang gồm 10 hợp đồng | 0,816 ms |
| Tổng hợp nhiệm vụ dashboard kinh doanh | 4,852 ms |

Với danh sách tài khoản, log EF Core ghi nhận tổng cộng **1.455 ms** cho 53 lệnh SQL, trong khi toàn bộ request mất **1.472 ms**. Kết quả này và độ trễ khoảng 28 ms/lượt cho thấy việc gửi nhiều lệnh tuần tự chiếm phần lớn thời gian. Các truy vấn đại diện thực thi nhanh trên dữ liệu đã đo. Cần đo lại execution plan với dữ liệu lớn trước khi quyết định thay đổi index.

## Phát hiện và hướng xử lý

### P0 · Lặp truy vấn xác thực và phân quyền trên mỗi request

Trong 11 câu SQL của `GET /contracts`, 8 câu phục vụ kiểm tra phiên, tài khoản, vai trò, phòng ban, quyền và thông tin người thực hiện. Middleware đọc thông tin phiên và quyền, sau đó lớp phân quyền và lớp xác định người thực hiện truy vấn lại một phần dữ liệu. Đề xuất gom projection và tái sử dụng kết quả trong phạm vi một request, đồng thời duy trì kiểm tra phiên bị thu hồi, tài khoản bị khóa và quyền hiện hành. [Program.cs:96](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Api/Program.cs:96>) · [IdentityService.cs:107](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Application/Features/Identity/Services/IdentityService.cs:107>) · [IdentityPolicies.cs:13](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Api/Authorization/IdentityPolicies.cs:13>) · [CurrentActor.cs:14](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Api/Authentication/CurrentActor.cs:14>)

### P0 · N+1 ở danh sách tài khoản

`IdentityService.Users` gọi `View` tuần tự cho từng tài khoản. Mỗi lượt đọc thêm ba nhóm dữ liệu gồm vai trò, phòng ban và quyền. Với 15 tài khoản, vòng lặp này tạo **45 trong 53 lệnh SQL**. Đề xuất tải theo lô hoặc dùng projection để giữ số truy vấn gần như cố định khi số tài khoản tăng. Dashboard quản trị có thể đánh giá thêm nhu cầu dữ liệu riêng của danh sách việc cần làm. [IdentityService.cs:175](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Application/Features/Identity/Services/IdentityService.cs:175>) · [AdminTodo.tsx:103](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/frontend/src/features/dashboard/components/AdminTodo.tsx:103>)

### P1 · Request kiểm tra phiên và cập nhật hoạt động khi chuyển trang

`GET /auth/session` chạy 10 lệnh SQL, mất khoảng 280 ms. Middleware và controller đều thực hiện chuỗi đọc phiên. `POST /auth/activity` phát sinh thêm 13 lệnh và mất khoảng 450 ms. Trong các lần điều hướng đã đo, request activity vẫn xuất hiện ở các lần chuyển trang cách nhau khoảng một giây dù frontend có khoảng giới hạn 10 giây. Cần kiểm tra vòng đời bộ đếm và tái sử dụng kết quả kiểm tra phiên, giữ nguyên các quy tắc hết hạn và thu hồi phiên. [SessionProvider.tsx:109](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/frontend/src/app/providers/SessionProvider.tsx:109>) · [AuthController.cs:79](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Api/Controllers/Identity/AuthController.cs:79>)

### P1 · Dashboard kinh doanh tải tuần tự, dashboard khu vực truy vấn lịch sử theo từng mục

Trong lần đo trên bản build, API đăng nhập mất 588 ms, dashboard kinh doanh 421 ms và dashboard khu vực 458 ms. Request khu vực bắt đầu sau khi dữ liệu dashboard kinh doanh đã về. Riêng `GET /areas/dashboard` phát sinh 16 lệnh SQL, gồm hai lệnh đọc dữ liệu khu vực và sáu lệnh đọc lịch sử. Đề xuất tải cùng lúc hai nhóm dữ liệu độc lập, đọc lịch sử theo lô và giữ nguyên quy tắc lấy lý do tạm ngưng từ khu vực cha. [SalesStaffWorkspace.tsx:84](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/frontend/src/features/dashboard/components/SalesStaffWorkspace.tsx:84>) · [AreasService.Reports.cs:122](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/backend/src/QTKD.Application/Features/Areas/Services/AreasService.Reports.cs:122>)

### P1 · Frontend tải nhiều module từ màn hình đăng nhập

Vite dev đã warm tải 485 resource, khoảng 14,56 MB. Bản build tải 4 resource, khoảng 566 KB trong lần đo, với một bundle JavaScript khoảng 1,81 MB trước gzip và khoảng 520 KB sau gzip. Router import tĩnh nhiều màn hình nghiệp vụ, nên trình duyệt tải cả code của các màn hình chưa mở. Chế độ development cũng ghi nhận request trùng cho khách hàng, hợp đồng và dashboard kinh doanh khi chạy React StrictMode. Một số request bị hủy ở trình duyệt nhưng vẫn được backend xử lý xong. Đề xuất lazy load theo route, đồng thời kiểm tra các hiệu ứng tải dữ liệu và việc truyền tín hiệu hủy request. [AppRouter.tsx](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/frontend/src/app/router/AppRouter.tsx>) · [main.tsx:9](<D:/Git Clone/23HTTT-PTUD_HTTTH-QTKD/frontend/src/main.tsx:9>)

## Tiêu chí đề xuất để đo lại

Ưu tiên giảm truy vấn dùng chung của Identity và xử lý N+1 danh sách tài khoản. Dùng cùng dữ liệu demo, browser, cấu hình build và kết nối Supabase để đối chiếu trước và sau. Các mốc sau là mục tiêu đề xuất.

| Hạng mục | Baseline | Mục tiêu |
| --- | ---: | ---: |
| Truy vấn xác thực, phân quyền và actor khi lấy danh sách hợp đồng | 8 | 1–2 |
| Số SQL của `GET /users` với 15 tài khoản | 53 | Dưới 10, kiểm tra thêm với số tài khoản lớn hơn |
| API danh sách hợp đồng | 319 ms | Dưới 150 ms |
| API danh sách khách hàng | 366 ms | Dưới 180 ms |
| API danh sách tài khoản | Khoảng 1.470 ms | Dưới 300 ms |
| Dashboard kinh doanh sau khi gửi form đăng nhập | 1.545 ms | Dưới 900 ms |
| Dashboard quản trị sau khi gửi form đăng nhập | 2.122–2.147 ms | Dưới 1.000 ms |

## Trạng thái bàn giao

Audit hoàn tất trên `main` tại `59aa4266`. Working tree sạch, source và schema giữ nguyên sau khi pull. Các tiến trình đo đã dừng và log tạm đã được dọn. Đăng nhập demo tạo session và audit log theo luồng bình thường. Một phiên đo đầu nhận HTTP 403 khi logout và sẽ hết hạn theo cấu hình phiên.
