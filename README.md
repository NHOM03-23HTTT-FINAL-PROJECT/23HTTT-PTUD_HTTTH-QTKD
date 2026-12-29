# QTKD — Quản trị kinh doanh logistics

Hệ thống web của Nhóm 3 cho công ty dịch vụ logistics và khai thác cảng: quản lý khách hàng, khu vực, hợp đồng, bảng giá, sản lượng và thanh toán, từ lúc lập hồ sơ đến khi duyệt, ký điện tử và phát hành.

**Mục lục**

1. [Hệ thống làm gì](#1-hệ-thống-làm-gì)
2. [Công nghệ](#2-công-nghệ)
3. [Kiến trúc và cấu trúc thư mục](#3-kiến-trúc-và-cấu-trúc-thư-mục)
4. [Cài đặt và chạy](#4-cài-đặt-và-chạy)
5. [Tài khoản demo](#5-tài-khoản-demo)
6. [Làm việc với agent](#6-làm-việc-với-agent)
7. [Kiểm tra](#7-kiểm-tra)
8. [Xử lý lỗi thường gặp](#8-xử-lý-lỗi-thường-gặp)
9. [Tài liệu](#9-tài-liệu)

## 1. Hệ thống làm gì

### Luồng chính

```mermaid
flowchart LR
  KH[Khách hàng] --> HD[Hợp đồng<br/>và bảng giá]
  KV[Khu vực] --> HD
  HD --> D[Duyệt<br/>Kinh doanh → Pháp chế → Ban Giám đốc]
  D --> K[Khách hàng ký]
  K --> HL[Có hiệu lực]
  HL --> SL[Ghi nhận và<br/>khóa kỳ sản lượng]
  SL --> TT[Bảng thanh toán<br/>đối soát, duyệt, ký]
  TT --> PH[Phát hành<br/>cho khách hàng]
```

- **Ban Giám đốc duyệt theo giá trị hợp đồng:** dưới 2 tỷ, Phó Giám đốc ký duyệt; từ 2 tỷ, Phó Giám đốc duyệt rồi Tổng Giám đốc ký duyệt. Hợp đồng, phụ lục, bảng giá và bảng thanh toán dùng chung quy tắc này.
- **Ký điện tử là mô phỏng:** công ty ký khi ký duyệt, khách hàng ký trên bảng trắng qua liên kết riêng có thời hạn.

### Phân hệ

Nghiệp vụ chi tiết nằm trong đặc tả; mỗi README đặc tả liệt kê trang, service và endpoint của phân hệ.

| Phân hệ | Chức năng | Frontend `features/` | Backend `Features/` | Đặc tả |
| --- | --- | --- | --- | --- |
| Dùng chung | Đăng nhập, quên và đổi mật khẩu, thông báo, nhật ký truy vết, trang làm việc theo vai trò, tự lưu nháp | `auth`, `notifications`, `audit-logs`, `dashboard` | `Identity`, `Notifications`, `Audit`, `Dashboard`, `Drafts` | [common](docs/specs/common/README.md) |
| Quản trị | Tài khoản, phòng ban, theo dõi hoạt động, thông báo gửi lỗi | `users` | `Identity` | [admin](docs/specs/admin/README.md) |
| Khách hàng | Hồ sơ, người liên hệ, đổi mã số thuế, tạm ngưng và kích hoạt lại, lịch sử thay đổi | `customers` | `Customers` | [customers](docs/specs/customers/README.md) |
| Khu vực | Phân cấp mặt bằng, dịch vụ được khai thác, nhân sự phụ trách, nhập từ bảng tính, bàn giao sản lượng | `areas` | `Areas` | [areas](docs/specs/areas/README.md) |
| Hợp đồng | Hợp đồng và phụ lục: lập, trình, duyệt, ký, gia hạn, hủy ngang, chấm dứt | `contracts` | `Contracts`, `ContractApprovals`, `ContractExits`, `Signatures`, `Workflows` | [contracts](docs/specs/contracts/README.md) |
| Bảng giá | Lập, khách hàng xác nhận, duyệt, phiên bản mới, áp dụng theo ngày hiệu lực, tra cứu | `pricing` | `Pricing`, `Prices` | [prices](docs/specs/prices/README.md) |
| Sản lượng | Ghi nhận, điều chỉnh, khóa kỳ, mở khóa đặc biệt, tra cứu lịch sử | `outputs` | `Outputs` | [outputs](docs/specs/outputs/README.md) |
| Thanh toán | Lập bảng, đối soát, duyệt, ký, phát hành, chỉnh sửa, hủy | `payments` | `Payments` | [payments](docs/specs/payments/README.md) |

### Tác vụ chạy nền

API tự chạy các việc sau, không cần tiến trình riêng:

| Worker | Việc |
| --- | --- |
| `ContractLifecycleWorker` | Cập nhật vòng đời hợp đồng theo ngày |
| `PriceEffectivityWorker` | Đưa bảng giá vào áp dụng khi đến ngày hiệu lực |
| `SigningMailWorker`, `PaymentSigningWorker` | Gửi lời mời ký; đóng phiên ký thanh toán hết hạn |
| `ContractDeliveryWorker`, `PaymentNoticeWorker` | Gửi email hợp đồng và bảng thanh toán, thử lại khi lỗi |
| `NotificationDeliveryWorker` | Phát thông báo trong hệ thống |
| `PasswordRecoveryQueue` | Gửi mã OTP đặt lại mật khẩu |

## 2. Công nghệ

| Phần | Công nghệ |
| --- | --- |
| Frontend | React 18.3.1, TypeScript 5.6.3, Vite 5.4.11, React Router 6, Tailwind CSS 4 và daisyUI |
| Backend | .NET 10, ASP.NET Core, Identity Core, JWT, EF Core/Npgsql; xuất PDF bằng QuestPDF, Excel bằng ClosedXML |
| Database | PostgreSQL trên Supabase, schema `qtkd` |

Supabase chỉ cung cấp PostgreSQL, dự án không dùng Supabase Auth. Frontend gọi backend qua `/api`, không kết nối database trực tiếp.

## 3. Kiến trúc và cấu trúc thư mục

```mermaid
flowchart LR
  FE[Frontend<br/>React] -->|/api/v1| C[Controller<br/>QTKD.Api]
  C --> S[Service<br/>QTKD.Application]
  S -->|interface| R[Repository<br/>QTKD.Infrastructure]
  R --> DB[(PostgreSQL)]
  S --> E[Entity, enum<br/>QTKD.Domain]
```

- **Controller** nhận request, kiểm tra đăng nhập, quyền và CSRF.
- **Service** xử lý nghiệp vụ, phạm vi hồ sơ và trạng thái.
- **Repository** đọc ghi database bằng EF Core.
- Ẩn nút ở frontend chỉ để dễ dùng. Quyền luôn được kiểm tra lại ở backend.

```
frontend/                     Giao diện web
  src/
    app/                      Router và provider dùng chung
    features/<phân hệ>/       pages, components, api, hooks, types, utils
    components/               Component dùng chung: nút, bảng, form, thông báo...
    layouts/                  Khung trang, menu tài khoản
    lib/                      HTTP client, phiên đăng nhập, bản nháp
    constants/                Đường dẫn, vai trò và quyền, menu
    hooks/, utils/, config/   Hook, hàm và cấu hình dùng chung
    styles/                   Token màu, chữ, kích thước và CSS chung
  tests/                      Test chạy bằng Node

backend/                      API
  Start-Api.ps1               Nạp .env, kiểm tra migration rồi chạy API
  src/
    QTKD.Api/                 Controllers, xác thực, quyền, filter, Program.cs
    QTKD.Application/         Features/<phân hệ>: service, DTO, validator; Common/Interfaces
    QTKD.Domain/              Entity, enum, quy tắc cốt lõi
    QTKD.Infrastructure/      Repositories, Persistence, email, PDF, Excel, worker
      Persistence/            QtkdDbContext, Configurations, Migrations, Seed
    QTKD.DbTool/              Công cụ kiểm tra kết nối, migrate, seed
  tests/
    QTKD.UnitTests/           Test service, validator
    QTKD.IntegrationTests/    Test API, repository

DB/                           Lệnh database qua npm, test schema, từ điển dữ liệu

docs/
  specs/                      Đặc tả use case, căn cứ nghiệp vụ chính
  architecture/, decisions/   Kiến trúc và quyết định kỹ thuật
  api/                        Tài liệu endpoint
  setup/                      Cài đặt local, TLS
  testing/, diagrams/         Ca kiểm thử, sơ đồ
  agents/                     Cách nhóm tổ chức agent
  sources/, archive/          Đề bài, kế hoạch, bản lưu user story
context/                      Bối cảnh, phạm vi từng sprint, quy tắc từ đề bài

AGENTS.md                     Quy tắc chung cho agent
.agents/                      Vai trò và skill gốc, dùng chung cho Claude Code và Codex
.claude/, .codex/             Cấu hình riêng từng công cụ, trỏ về bản gốc
figma-design-system.md        Quy định giao diện theo Figma
```

Module backend mới làm theo mẫu trong [STRUCTURE.md](docs/architecture/STRUCTURE.md).

## 4. Cài đặt và chạy

### 4.1. Chuẩn bị

- Node.js 24 LTS và npm.
- .NET SDK 10.0.4xx, từ 10.0.401 trở lên theo [global.json](backend/global.json). Chạy lệnh .NET từ `backend/`.
- PowerShell; mạng truy cập được Supabase, npm và NuGet.

Nhận file cấu hình từ thành viên phụ trách qua kênh bảo mật của nhóm, rồi đặt đúng chỗ:

| File | Nội dung | Lưu ý |
| --- | --- | --- |
| `DB/.env` | `DIRECT_URL`, `SEED_PASSWORD` | Kiểm tra đúng project database |
| `DB/.env.supabase-ca.crt` | Chứng chỉ CA của database, nếu máy chưa tin sẵn | Tải được từ SSL Configuration của project |
| `backend/.env` | `Jwt__SigningKey`; tùy chọn: `ConnectionStrings__Identity`, cấu hình gửi email | Để trống `ConnectionStrings__Identity` thì dùng `DB/.env` |
| `frontend/.env.local` | `VITE_SESSION_IDLE_MINUTES=30` | Đổi xong phải khởi động lại Vite |

- Git chỉ chứa các file `.env.example`. Không gửi giá trị thật qua issue, README hay commit.
- `SEED_PASSWORD` là mật khẩu tài khoản demo, khác mật khẩu database nằm trong `DIRECT_URL`.
- Không đưa chuỗi kết nối hay khóa JWT vào biến `VITE_*`, vì các biến này lộ ra trình duyệt.

Khi dùng file CA ở trên, phần cuối của `DIRECT_URL` là:

```text
?schema=qtkd&sslmode=verify-full&sslrootcert=./.env.supabase-ca.crt
```

Đường dẫn CA tính từ thư mục chứa `DB/.env`. Dùng dấu `/`, không dùng `\`. Chi tiết: [TLS/CA](docs/setup/DATABASE-TLS.md).

### 4.2. Cài dependency

Từ gốc repo, chạy từng khối, có lỗi thì xử lý trước khi chạy tiếp:

```powershell
Push-Location DB
npm ci
Pop-Location

Push-Location frontend
npm ci
Pop-Location

Push-Location backend
dotnet restore QTKD.slnx
dotnet build QTKD.slnx --no-restore
Pop-Location

# Một lần trên mỗi máy
dotnet dev-certs https --trust
```

### 4.3. Kiểm tra database

```powershell
Push-Location DB
npm run connection:check
npm run migrate:status
Pop-Location
```

Hai lệnh này chỉ đọc. Dùng database chung thì không tự migrate hay seed; còn migration chưa áp thì báo người phụ trách DB. Cách dựng database mới: [LOCAL-FULLSTACK.md](docs/setup/LOCAL-FULLSTACK.md#5-chuẩn-bị-db-mới-hoặc-cập-nhật-schema). Không chạy `dotnet ef database update` trên database ứng dụng.

### 4.4. Chạy

Terminal backend, từ gốc repo:

```powershell
./backend/Start-Api.ps1 -ValidateOnly   # chỉ kiểm tra cấu hình
./backend/Start-Api.ps1
```

Script dừng nếu database còn thiếu migration. `dotnet run` trực tiếp không đọc `backend/.env`.

Terminal frontend, từ gốc repo:

```powershell
Set-Location frontend
npm run dev
```

| Địa chỉ | Dùng để |
| --- | --- |
| http://localhost:5173 | Ứng dụng web |
| https://localhost:7156/swagger/index.html | Xem và thử API |
| https://localhost:7156/health/live | Kiểm tra API đang chạy; không kiểm tra database |

Giữ đúng `localhost` và cổng 5173 để cookie đăng nhập hoạt động. Vite tự nhảy cổng thì tắt tiến trình cũ rồi chạy lại.

Khi chạy local, liên kết ký in ra terminal backend, không gửi email thật. Cấu hình SMTP: [backend/README.md](backend/README.md).

## 5. Tài khoản demo

Mật khẩu chia sẻ riêng trong nhóm. Danh sách theo dữ liệu seed trong repo; database chung có thể khác nếu đã được chỉnh.

| Username | Vai trò |
| --- | --- |
| `demo.sales`, `demo.sales.2` | Nhân viên Kinh doanh |
| `demo.sales.manager` | Trưởng phòng Kinh doanh |
| `demo.operations` | Nhân viên Khai thác |
| `demo.operations.manager` | Trưởng phòng Khai thác |
| `demo.accountant`, `demo.accountant.second` | Nhân viên Kế toán |
| `demo.accountant.reviewer` | Kế toán trưởng |
| `demo.legal` | Nhân viên Pháp chế |
| `demo.legal.manager` | Trưởng phòng Pháp chế |
| `demo.board` | Phó Giám đốc |
| `demo.board.chair` | Tổng Giám đốc |
| `demo.admin` | Quản trị hệ thống |

Tài khoản seed trên database mới phải đổi mật khẩu ở lần đăng nhập đầu. Seed lại hoặc đổi `SEED_PASSWORD` không đổi mật khẩu của tài khoản đã có.

## 6. Làm việc với agent

Nhóm dùng Claude Code và Codex. Cả hai đọc chung quy tắc ở [AGENTS.md](AGENTS.md) và skill ở `.agents/skills/`, nên cách làm giống nhau dù dùng công cụ nào.

### Bắt đầu

1. Pull code mới nhất và tạo nhánh cho task.
2. Mở Claude Code hoặc Codex **tại thư mục gốc repo** để công cụ nhận đúng quy tắc.
3. Gọi skill theo bảng dưới. Trong Claude Code gõ `/tên-skill`; trong Codex viết "Dùng skill tên-skill cho ...".

### Chọn skill

| Bạn muốn | Skill | Ví dụ trong Claude Code |
| --- | --- | --- |
| Làm trọn một task, có duyệt kế hoạch và review chéo | `qtkd-task` | `/qtkd-task SYS-OUT-01` |
| Làm một chức năng đã rõ yêu cầu: API, DB, giao diện | `qtkd-implement` | `/qtkd-implement SYS-OUT-01` |
| Tìm và đọc đặc tả | `qtkd-read-spec` | `/qtkd-read-spec SYS-CTR-07` |
| Viết hoặc sửa code backend: ASP.NET Core, EF Core | `qtkd-backend-dotnet` | `/qtkd-backend-dotnet <việc cần làm>` |
| Viết hoặc sửa code frontend: React, TypeScript | `qtkd-frontend-react` | `/qtkd-frontend-react <việc cần làm>` |
| Dựng giao diện từ Figma, vẽ màn hình ban đầu, cập nhật Figma theo giao diện đã chốt | `qtkd-figma` | `/qtkd-figma <link Figma>` |
| Soát code đã sạch, đúng và đủ theo đặc tả chưa | `qtkd-clean-code` | `/qtkd-clean-code SYS-PAY-04` |
| Review PR được gán và comment kết quả lên PR | `qtkd-review-pr` | `/qtkd-review-pr` hoặc `/qtkd-review-pr <số PR>` |

Phân vân giữa hai skill đầu: việc đụng tới **quyền, tiền, ký duyệt hoặc migration** thì luôn dùng `qtkd-task`.

Cần chuẩn bị thêm:

- `qtkd-review-pr`: cài GitHub CLI và đăng nhập bằng `gh auth login`.
- `qtkd-figma`: kết nối Figma với công cụ và có quyền mở file thiết kế.
- `qtkd-read-spec`: đặc tả trong repo đọc được ngay; đọc Google Doc thì cần kết nối Google Drive.

### Một task đi qua các bước

```mermaid
flowchart LR
  A[Đặc tả] --> B[Kế hoạch] --> G1{Bạn duyệt} --> C[Viết code] --> D[Kiểm thử] --> E[Review chéo] --> G2{Bạn duyệt PR} --> F[Merge]
```

Agent dừng ở hai chỗ để chờ bạn: sau khi lập kế hoạch và trước khi merge.

| Vai trò | Việc | Được sửa file |
| --- | --- | --- |
| `spec-analyst` | Làm rõ và viết đặc tả | Đặc tả, sơ đồ |
| `planner` | Lập kế hoạch | Không |
| `implementer` | Viết code và test | Trong phạm vi đã duyệt |
| `reviewer` | Review độc lập | Không |

Gọi riêng một vai trò: "Dùng subagent planner cho SYS-PAY-12" (Codex: "Dùng agent planner cho ...").

### Cách ra yêu cầu

Nêu mã use case hoặc số issue, phạm vi và điều không được đụng tới. Ví dụ:

> /qtkd-implement SYS-OUT-05. Chỉ làm bộ lọc theo khu vực, không đổi API đang có.

### Quy tắc chung

- Mỗi task một nhánh, một người phụ trách. Mỗi lúc chỉ một agent sửa code của task đó.
- Bạn chịu trách nhiệm về code: đọc diff và kết quả test trước khi mở PR.
- Agent không tự commit, push, merge hoặc deploy khi bạn chưa yêu cầu.
- Không dán mật khẩu, chuỗi kết nối hoặc khóa vào khung chat. Không cho agent chạy test, migration hay seed trên Supabase chung.
- Phần rủi ro cao phải được review bằng công cụ khác với công cụ đã viết code.
- Agent nêu chỗ tài liệu và code khác nhau thì người phụ trách phân hệ quyết định, rồi cập nhật đặc tả.
- Giao diện đã được người phụ trách chốt mà khác Figma thì cập nhật khung Figma tương ứng và ghi link vào PR.
- Mô tả PR theo [mẫu có sẵn](.github/pull_request_template.md).

### Sửa quy tắc hoặc skill

Quy tắc, vai trò và skill viết bằng tiếng Anh; agent vẫn trả lời, viết đặc tả và comment PR bằng tiếng Việt. Sửa bản gốc: quy tắc ở `AGENTS.md`, vai trò ở `.agents/roles/`, skill ở `.agents/skills/`. File trong `.claude/` và `.codex/` chủ yếu trỏ về bản gốc, không chép nội dung vào đó. Đổi `name` hoặc `description` của skill thì sửa cả file cùng tên trong `.claude/skills/`.

Cách tổ chức và phân công đầy đủ: [docs/agents/README.md](docs/agents/README.md).

## 7. Kiểm tra

Chạy phần liên quan đến thay đổi trước khi mở PR:

| Phạm vi | Thư mục | Lệnh |
| --- | --- | --- |
| Backend, unit | `backend/` | `dotnet test tests/QTKD.UnitTests` |
| Backend, integration | `backend/` | `dotnet test tests/QTKD.IntegrationTests` |
| Frontend | `frontend/` | `npm run typecheck`, `npm run test:auth`, `npm run build` |
| Schema, migration | `DB/` | `npm run check` |

Test cần PostgreSQL bị bỏ qua khi chưa cấu hình database tạm; bị bỏ qua không tính là đạt. Không trỏ test vào Supabase chung.

## 8. Xử lý lỗi thường gặp

| Hiện tượng | Kiểm tra |
| --- | --- |
| Vite báo `ECONNREFUSED /api/...` | Backend đã chạy ở cổng 7156 chưa; chứng chỉ HTTPS đã được tin cậy chưa |
| API không khởi động, báo thiếu migration | Pull code mới nhất; báo người phụ trách DB |
| `ENOENT` hoặc "sslrootcert file does not exist" | File CA có đúng tên và nằm cạnh `DB/.env` không |
| Lỗi TLS | Chạy `npm run connection:check` trong `DB/`; xem [TLS/CA](docs/setup/DATABASE-TLS.md) |
| `ENOTFOUND`, `ENETUNREACH` | DNS hoặc IPv6; dùng Session pooler cổng 5432 của Supabase |
| Sai mật khẩu demo | Hỏi mật khẩu hiện hành trong nhóm; seed không đặt lại mật khẩu cũ |
| Đăng nhập xong bị thoát | Mở đúng `http://localhost:5173`, không dùng địa chỉ IP |
| Báo không có quyền (403) | Vai trò của tài khoản không có quyền đó; phiên vẫn được giữ |
| Sửa cấu hình không có tác dụng | Khởi động lại; kiểm tra biến môi trường đang ghi đè file `.env` |
| Agent không thấy skill | Mở công cụ tại gốc repo, pull code mới, rồi mở phiên mới |

## 9. Tài liệu

| Cần tìm | Xem |
| --- | --- |
| Nghiệp vụ một chức năng | [docs/specs/](docs/specs/README.md) |
| Kiến trúc, cách thêm module | [STRUCTURE.md](docs/architecture/STRUCTURE.md) |
| Lý do chọn kỹ thuật | [docs/decisions/](docs/decisions/README.md) |
| Endpoint | [docs/api/](docs/api/README.md) hoặc Swagger khi chạy local |
| Cài đặt đầy đủ, dựng database mới | [LOCAL-FULLSTACK.md](docs/setup/LOCAL-FULLSTACK.md) |
| Chi tiết từng phần | [frontend](frontend/README.md), [backend](backend/README.md), [DB](DB/README.md) |
| Màu, chữ, khung mẫu giao diện | [figma-design-system.md](figma-design-system.md) |
| Bối cảnh, quy tắc gốc từ đề bài | [PROJECT.md](context/PROJECT.md), [BUSINESS-RULES.md](context/BUSINESS-RULES.md) |
| Phạm vi từng sprint | [Sprint 1](context/SPRINT-1.md), [Sprint 2](context/SPRINT-2.md), [Sprint 3](context/SPRINT-3.md) |
| Kiểm thử | [docs/testing/](docs/testing/README.md) |
| Thay đổi schema | [DB/CHANGELOG.md](DB/CHANGELOG.md) |
