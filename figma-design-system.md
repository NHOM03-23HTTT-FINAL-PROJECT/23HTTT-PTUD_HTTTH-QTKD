# Figma Design System — PTUD ERP (App shell + Dashboard theo vai trò)

- Nguồn: `BF3HZlqrRjne0QChadhzJV`, trang `06 Bảng giá (PRC)` (node `379:26394`) + trang gốc `00 · Components` (`9:928`).
- File **chỉ có Variables**, không có Paint/Text/Effect Styles. Typography, spacing, radius bên dưới lấy từ thống kê trên trang PRC.

## 1. Màu — Collection `Brand` (1 mode)

| Token | Hex | Token | Hex |
|---|---|---|---|
| `brand/primary` | `#0EA5E9` | `brand/primary-soft` | `#E0F2FE` |
| `bg/workspace` | `#F0F9FF` | `bg/surface` | `#FFFFFF` |
| `bg/subtle` | `#F8FAFC` | `border/default` | `#E2E8F0` |
| `text/primary` | `#0F172A` | `text/secondary` | `#475569` |
| `text/muted` | `#94A3B8` | `text/on-color` | `#FFFFFF` |
| `status/success` | `#15803D` | `status/success-soft` | `#DCFCE7` |
| `status/warning` | `#B45309` | `status/warning-soft` | `#FEF3C7` |
| `status/danger` | `#DC2626` | `status/danger-soft` | `#FEE2E2` |
| `status/info` | `#0369A1` | `status/info-soft` | `#E0F2FE` |
| `status/neutral` | `#475569` | `status/neutral-soft` | `#F1F5F9` |

**Màu phòng ban** `dept/*`: kinh-doanh `#3B82F6` · ke-toan `#10B981` · phap-che `#A855F7` · qtht `#06B6D4` · bgd `#6366F1` · khai-thac `#F97316`

## 2. Màu theo phân hệ — Collection `Phân hệ` (6 mode, đổi theme theo vai trò)

| Mode | `accent` | `accent-soft` | `accent-strong` |
|---|---|---|---|
| Kinh doanh | `#3B82F6` | `#EFF6FF` | `#1D4ED8` |
| Kế toán | `#10B981` | `#ECFDF5` | `#047857` |
| Pháp chế | `#A855F7` | `#FAF5FF` | `#7E22CE` |
| Quản trị hệ thống | `#06B6D4` | `#ECFEFF` | `#0E7490` |
| Ban Giám đốc | `#6366F1` | `#EEF2FF` | `#4338CA` |
| Khai thác | `#F97316` | `#FFF7ED` | `#C2410C` |

- `accent-strong` dùng cho: nút Primary, Nav đang chọn, Checkbox/Radio đang bật. `accent` dùng cho viền input khi focus.

## 3. Typography

- Font: **Inter** (Regular 400 / Medium 500 / Semi Bold 600 / Bold 700), line-height **140%** cho mọi cỡ chữ.

| Vai trò | Size / Weight |
|---|---|
| Display / số liệu KPI | 40 Bold |
| Tiêu đề trang | 26 Bold |
| Tiêu đề section | 22 Bold · 18 Semi Bold |
| Tiêu đề card / modal | 15 Semi Bold/Bold |
| Body, nút, nav, giá trị input | 14 Regular · 14 Semi Bold (nút, nav đang chọn) |
| Body nhỏ, bảng, label | 13 Regular/Medium (label field: 13 Medium) |
| Caption, helper, badge | 12 Regular/Medium/Semi Bold |
| Tiêu đề cột bảng / nhóm nav | 11 Semi Bold |
| Tag nhỏ ("Đã sửa") | 10 Semi Bold |

## 4. Spacing · Radius · Border · Shadow

- **Gap (auto-layout):** 2 · 4 · 6 · 8 · 10 · **12** · **16** · 24
- **Padding hay gặp:** `9/16` (nút) · `3/10` (badge) · `10/12` · `12/16` (alert, ô bảng) · `16` · `24` (card/panel) · `18/20` (stat card)
- **Radius:** 4 (checkbox) · 6 · **8 (mặc định: nút, input, nav)** · 10 (alert) · 12 (card) · 14/18/20 (panel, modal) · **999 (pill: badge, tag)**
- **Border:** 1px `border/default`; 1.5px (lỗi, checkbox); 2px (focus, radio đang bật)
- **Shadow:** `0 8 24 0 #0F1729/12%` (dropdown/popover) · `0 12 32 0 #0F1729/18%` (modal)

## 5. App shell

- Khung app rộng 1440 (nội dung 1424); nền `bg/surface`, vùng làm việc `bg/workspace`.
- **Topbar** cao 64, nền trắng, viền dưới `border/default`; logo 34×34 + tên công ty "ABC Logistics", ô search, chuông thông báo.
- **Sidebar** rộng 256, nền trắng, bố cục dọc, gap 2, padding 8/12, gồm các `Nav Item`.

## 6. Components (trang `00 · Components`)

| Component | Thuộc tính / Variants | Thông số chính |
|---|---|---|
| **Button** | `Type`: Primary · Secondary · Ghost · Danger · Danger Outline; `Label` | Cao 38, padding 9/16, r8, chữ 14 Semi Bold. Primary nền `accent-strong`; Secondary nền trắng + viền 1px; Danger nền `#DC2626`; Ghost padding 4, không nền |
| **Split Button** | `Label` | 198×38, nền `accent-strong`, r8 |
| **Nav Item** | `State`: Default · Active; `Icon` (swap), `Label`, `Show badge`, `Count` | 216×40, r8, padding 0/10/0/12, gap 12; Active: nền `accent-soft`, chữ `accent-strong` Semi Bold |
| **Status Badge** | `Tone`: Success · Warning · Info · Danger · Neutral · Accent; `Label` | Dạng pill r999, padding 3/10, chữ 12 Medium; nền `*-soft`, chữ màu đậm cùng tone |
| **Alert** | `Tone`: Info · Success · Warning · Danger; `Title`, `Body`, `Show action`, `Action` | r10, padding 12/16, viền 1px màu tone, nền `*-soft`, tiêu đề 14 Semi Bold |
| **Field** (input) | `State`: Default · Filled · Focus · Disabled · Error · Changed; `Label`, `Value`, `Helper`, `Required`, `Show helper` | Label 13 Medium, dấu * màu đỏ; ô input cao 40, r8, padding 0/12; Focus viền 2px `#3B82F6`; Error viền 1.5px `#DC2626` + helper đỏ; Disabled nền `#F8FAFC`; Changed có tag "Đã sửa" (pill `#3B82F6`) |
| **Text Area** | `State`: Default · Filled · Error; như Field | Ô nhập cao 88, padding 10/12, r8 |
| **Checkbox** | `State`: Off · On; `Label` | Ô 18×18 r4; Off viền 1.5px `#E2E8F0`; On nền `accent-strong` |
| **Radio** | `State`: Off · On; `Label` | Ô tròn 18×18; On viền 2px `accent-strong` |
| **Stat Card** | `Label`, `Value`, `Caption`, `Icon` | 260×120, nền trắng, viền 1px, r12, padding 18/20 |
| **Sprint Tag** | `Label` | Pill, nền `#B45309`, chữ 14 Bold trắng (chỉ dùng để chú thích trong file thiết kế) |
| **Icon/*** (35 icon) | 20×20, kiểu nét | grid, users, user-plus, map-pin, layers, file, file-plus, edit, inbox, check, clock, history, workflow, shield, pause, play, activity, list, lock, logout, bell, search, chevron, arrow-right, building, alert, info, x-circle, x, refresh, git-compare, eye, eye-off, mail, user |

**Số lần dùng trên trang PRC:** Nav Item 832 · Status Badge 342 · Button 312 · Alert 57 · Field 40 · Text Area 16.
