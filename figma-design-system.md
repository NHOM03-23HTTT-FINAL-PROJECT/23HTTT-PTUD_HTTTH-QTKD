# Quy định giao diện frontend theo Figma

Đo ngày 29/12/2026 từ trang [Luồng UI web (đồng bộ)](https://www.figma.com/design/BF3HZlqrRjne0QChadhzJV/?node-id=1136-34) (`1136:34`), đối chiếu với `frontend/src/styles/tokens.css` và các component dùng chung.

**Nguồn đúng:** trang Figma trên cho bố cục, `tokens.css` cho giá trị màu. Các trang `01` → `09` và Variables trong file Figma (collection `Brand`, `Phân hệ`) còn giữ bảng màu xanh da trời cũ, không dùng.

## 1. Màu

Trong CSS luôn viết `var(--token)`, không viết mã hex. Mã hex dưới đây dùng khi vẽ trong Figma.

| Nhóm | Token | Hex | Dùng cho |
| --- | --- | --- | --- |
| Nhấn | `--accent-strong` | `#152238` | Nút chính, menu đang chọn, trang hiện tại, ô chọn đang bật |
| | `--accent` | `#2b4a75` | Mã hồ sơ, liên kết, tab đang chọn, viền khi focus |
| | `--accent-soft` | `#eef1f6` | Nền nhấn nhạt |
| Thương hiệu | `--brand-primary` | `#a98a5b` | Viền dưới header, vạch menu đang chọn, avatar, biểu đồ |
| | `--brand-primary-soft` | `#f4efe6` | Nền thương hiệu nhạt |
| Nền | `--bg-workspace` | `#f6f5f3` | Vùng làm việc |
| | `--bg-surface` | `#ffffff` | Thẻ, bảng, ô nhập |
| | `--bg-subtle` | `#f4f3f1` | Ô bị khóa, vùng phụ, nền khi rê chuột |
| | `--table-head` | `#eeece8` | Đầu bảng |
| Khung app | `--chrome-bg` | `#152238` | Header |
| | `--chrome-muted` | `#aab4c4` | Chữ phụ trên header |
| | `--chrome-side` | `#f4f3f1` | Menu trái, thanh cuối trang |
| Viền | `--border-default` | `#dfdcd6` | Viền thẻ, bảng, ô nhập, đường kẻ |
| | `--border-strong` | `#8f8a80` | Viền cần nổi hơn |
| Chữ | `--text-primary` | `#20242b` | Nội dung chính |
| | `--text-secondary` | `#5b616c` | Nhãn, mô tả, đầu bảng |
| | `--text-muted` | `#80858e` | Gợi ý, tên nhóm menu |
| | `--text-on-color` | `#ffffff` | Chữ trên nền đậm |

| Trạng thái | Token | Hex | Nền nhạt (`-soft`) | Ví dụ |
| --- | --- | --- | --- | --- |
| Thành công | `--status-success` | `#267b65` | `#e6f2ee` | Có hiệu lực, Hoạt động, Hoàn thành |
| Cảnh báo | `--status-warning` | `#94651f` | `#f7efdc` | Sắp hết hạn, Cần chỉnh sửa |
| Nguy hiểm | `--status-danger` | `#a33e36` | `#f8e9e7` | Lỗi, Hủy, Quá hạn |
| Thông tin | `--status-info` | `#2b4a75` | `#eef1f6` | Đã trình |
| Trung tính | `--status-neutral` | `#5b616c` | `#f0efec` | Nháp |

- Mọi vai trò và phòng ban dùng chung bảng màu này. Không đổi màu theo phòng ban.
- Màu trạng thái luôn đi kèm chữ.
- Biểu đồ dùng navy `--accent-strong`, vàng đồng `--brand-primary`, rồi các màu trung tính nhạt.
- Cần màu mới thì thêm token trong `tokens.css` và một dòng ở bảng này.

## 2. Chữ

Font **Inter**, token `--font-sans`, chiều cao dòng 1.4.

| Vai trò | Cỡ | Độ đậm |
| --- | --- | --- |
| Số liệu trên thẻ dashboard | 24 | 600 |
| Tiêu đề trang (`h1`) | 22 | 700 |
| Tiêu đề hộp thoại | 18 | 600 |
| Tiêu đề thẻ, mục (`h2`) | 15–16 | 600 |
| Giá trị nhập, giá trị chi tiết, tab | 14 | 400; tab đang chọn 600 |
| Nội dung bảng, mô tả trang, nhãn ô nhập, menu, nút | 13 | 400; nhãn và nút 500; mã hồ sơ 600 |
| Đầu bảng, trạng thái, chú thích, nhãn chi tiết | 12 | 400; đầu bảng 600; trạng thái 500 |
| Tên nhóm menu (viết hoa) | 11 | 600 |

## 3. Kích thước

- **Khoảng cách:** 4 · 6 · 8 · 10 · 12 · **16** · 24. Giữa các thẻ và cột là 16, lề vùng làm việc là 24.
- **Bo góc:** `--radius` (4px) cho nút, ô nhập, thẻ, bảng và hộp thoại. Bo tròn hẳn chỉ cho avatar, nhãn phòng ban, chấm và số bước.
- **Viền:** 1px `--border-default`. Focus dùng viền `--accent` kèm bóng trong 1px để bố cục không xê dịch.
- **Bóng:** thẻ `--shadow-section`, danh sách thả và thông báo `--shadow-popover`, hộp thoại `0 12px 32px rgb(21 34 56 / 18%)`.
- **Chiều cao:** nút và bộ lọc 36, nút gọn 28, ô nhập trong biểu mẫu 40 (biểu mẫu hợp đồng 36), ô nhiều dòng 88, dòng bảng từ 63.

## 4. Khung ứng dụng

Khung Figma rộng **1280**.

| Phần | Quy định |
| --- | --- |
| Header | Cao 64, nền navy, viền dưới vàng đồng. Từ trái: logo và tên công ty, ô tìm kiếm 420×38, nhãn phòng ban, chuông 38×38, avatar 36 cùng tên và chức vụ |
| Menu trái | Rộng 224, thu gọn còn 56. Mục cao 34, icon 16. Nhóm cách nhau bằng đường kẻ, tên nhóm viết hoa. Mục đang chọn: nền trắng, chữ đậm navy, vạch trái vàng đồng |
| Vùng làm việc | Nền `--bg-workspace`, lề 24, nội dung rộng 1008 ở khung 1280 |
| Thanh cuối | Tên nhân viên và phiên bản, chữ nhỏ |

Phần này nằm trong `MainLayout`. Trang mới chỉ viết nội dung vùng làm việc.

## 5. Khung mẫu

Chọn một mẫu cho mỗi màn hình. Khi vẽ, nhân bản khung Figma tương ứng.

| Mẫu | Khung Figma | Bố cục từ trên xuống |
| --- | --- | --- |
| Đăng nhập | `1147:2` | Header đơn giản; một thẻ giữa màn hình rộng 573 |
| Dashboard | `1147:83` | Tiêu đề và ngày; 4 thẻ số liệu 240×122; hàng thẻ biểu đồ; bảng việc cần xử lý có tab và bộ lọc |
| Danh sách | `1147:1339` | Đường dẫn; tiêu đề, mô tả, nút chính bên phải; tab; thanh lọc; thẻ bảng có tổng số; phân trang |
| Biểu mẫu ngắn | `1147:966` | Tiêu đề, nút Hủy và Lưu ở góc phải; cột chính 710 và cột phụ 282; ô nhập hai cột |
| Biểu mẫu nhiều mục | `1147:1980` | Các mục đánh số nối nhau (thẻ 576) và cột phụ 380; nút Hủy và Lưu nháp ở cuối |
| Chi tiết nhiều tab | `1150:2` | Đường dẫn; tên, trạng thái, nút sửa; tab; dải số liệu; cột 710 và 282 |
| Chi tiết có phê duyệt | `1161:3478` | Các mục đánh số thu gọn được (thẻ 576); cột phải 380 gồm tiến độ duyệt, hồ sơ liên quan, thông tin quản lý, tệp |

Quy tắc chung:

- Mỗi trang một `h1` và tối đa một nút chính. Nút phụ đứng bên trái nút chính.
- Trang chi tiết và trang con có đường dẫn. Dùng các lớp `.breadcrumb`, `.page-header`, `.side-card` trong `page.css`.
- Bảng kẻ ô đủ viền. Cột đầu là mã hồ sơ dạng liên kết, dòng phụ dưới nội dung chính cỡ 12. Thiếu dữ liệu hiện `—`.
- Bảng rộng hơn khung thì cuộn ngang trong bảng, trang không cuộn ngang.
- Ô nhập có nhãn ở trên và dấu `*` đỏ khi bắt buộc. Lỗi hiện ngay dưới ô.
- Dưới 1100px, cột phụ xuống dưới cột chính. Dưới 760px, ô nhập còn một cột.
- Danh sách rỗng, đang tải, lỗi và thiếu quyền đều phải có giao diện.

## 6. Component dùng lại

Tìm ở `frontend/src/components` trước khi viết mới.

| Cần | Component | Ghi chú |
| --- | --- | --- |
| Nút, nút dạng liên kết | `Button`, `ButtonLink` | `variant`: `primary`, `secondary`, `ghost`, `danger`, `danger-outline` |
| Trạng thái | `StatusBadge` | Chấm màu và chữ; trong app không có nền |
| Bảng, phân trang | `DataTable`, `Pagination` | |
| Thanh lọc | `ListFilters`, `SingleChoiceFilter`, `CheckboxFilter` | |
| Ô nhập | `InputField`, `TextAreaField`, `SelectField`, `MultiSelectField`, `DateInput`, `OtpInput` | Lỗi, gợi ý, bắt buộc truyền qua props |
| Tệp đính kèm | `FileUploadField` | |
| Hộp thoại | `Dialog` | Nút ở góc dưới bên phải |
| Thông báo | `Alert`, `useToast` | |
| Tiến độ duyệt | `ApprovalTimeline`, `ApprovalProgressCard` | |
| Lưu nháp | `DraftBanner`, `DraftNote` | |
| Icon | `Icon` | SVG nét trong `assets/icons`, đổi màu bằng `color`, cỡ thường dùng 16 và 20 |

CSS riêng của module đặt cạnh trang hoặc component của module, tên lớp theo kiểu `khối__phần--biến-thể`. Không ghi đè component dùng chung từ CSS của module khác.

## 7. Kiểm tra trước khi xong

1. Đặt ảnh chụp web cạnh khung Figma ở 1280: thứ tự khối, độ rộng cột, chiều cao, cỡ chữ.
2. Xem lại ở 1100 và 760.
3. Không có mã hex mới trong CSS hoặc TSX của tính năng.
4. Dùng được bằng bàn phím, thấy rõ focus; nút chỉ có icon thì có `aria-label`.
