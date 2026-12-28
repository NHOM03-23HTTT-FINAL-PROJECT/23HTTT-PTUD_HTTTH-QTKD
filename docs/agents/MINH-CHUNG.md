# Minh chứng quá trình dùng agent

Số liệu lấy từ git và GitHub ngày 28/12/2026. File chỉ ghi điều kiểm tra lại được.

## Hướng dẫn agent trong repo

| Ngày | Commit | Nội dung |
| --- | --- | --- |
| 28/10/2026 | `28e02f8a` | Tạo bộ khung và ngữ cảnh cho agent |
| 04/11/2026 | `7b0f1d52` | Cập nhật khi chuyển sang mẫu Controller → Service → Repository |
| 20/12/2026 | `0855ef10` | Tách đặc tả thành từng file use case |
| 28/12/2026 | Chưa commit | Chuẩn hóa vai trò, quy trình và cấu hình cho Claude, Codex |

## Dấu vết sử dụng công cụ

- **Claude Code:** 38 commit không phải merge có dòng `Co-Authored-By: Claude` (Hiếu 29, Phong 9). Có 16 PR của Hiếu ghi "Generated with Claude Code".
- **Codex:** 4 nhánh `codex/*` của Lộc, đầu nhánh từ 02/11 đến 08/11/2026.

Đây là mức tối thiểu nhìn thấy được. Không phải thành viên nào cũng ghi công cụ vào commit, nên không dùng số này để so sánh mức sử dụng.

## Review chéo trên PR

Trong 118 PR đã merge:

- 55 PR có review ghi trên GitHub.
- 14 PR từng bị yêu cầu sửa: #753, #754, #755, #756, #758, #759, #810, #817, #818, #819, #820, #821, #823, #825.
- 12 trong 14 PR có lượt chấp thuận sau khi sửa. PR #759 và #823 không có lượt chấp thuận ghi trên GitHub.

GitHub chỉ ghi tài khoản người review, không ghi công cụ họ dùng. Muốn nói một review do Claude hay Codex hỗ trợ thì cần người review xác nhận hoặc cung cấp ảnh phiên làm việc.

### PR #825: hủy bảng thanh toán

[PR #825](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/pull/825), ngày 14/12/2026. Code có Claude là đồng tác giả.

| Bước | Diễn biến |
| --- | --- |
| Bản đầu `ce1b2fa` | Cho Kế toán trưởng yêu cầu hủy bảng thanh toán |
| Review của Minh | Yêu cầu sửa 3 điểm. Lỗi mức cao: API đọc chỉ xét vai trò, chưa kiểm tra quyền hiện hành, nên người đã bị thu hồi quyền vẫn đọc được |
| Bản sửa `6c46f85` | Kiểm tra quyền hiện hành và phạm vi hồ sơ tại thời điểm khóa |
| Kết quả | Minh kiểm tra lại đủ 3 điểm và chấp thuận |

### PR #753: mở khóa kỳ sản lượng

[PR #753](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/pull/753), ngày 10/12/2026.

| Bước | Diễn biến |
| --- | --- |
| Review của Hiếu | Tìm 7 lỗi. Lỗi P1: thiếu trường `approve` vẫn bị ghi thành quyết định từ chối |
| Bản sửa `67690b3`, `46c0d35` | Sửa cả 7 lỗi |
| Kết quả | Hiếu kiểm tra lại, chạy build và 615 unit test đạt, rồi chấp thuận. Một số integration test vẫn lỗi, giống trên `main` |

### PR #810: vai trò Kế toán trưởng

[PR #810](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/pull/810), ngày 13/12/2026.

| Bước | Diễn biến |
| --- | --- |
| Review của Hiếu | Tìm 2 lỗi. Lỗi P1: sau migration không ai phân công được bước Duyệt kế toán |
| Bản sửa `1a7c65c` | Sửa điều kiện phân công, thêm test PostgreSQL |
| Kết quả | 775/775 unit test đạt. Integration 317 đạt, 2 lỗi có sẵn. 7 test phân công đạt trên PostgreSQL tạm |

## Cần nhóm bổ sung

- [ ] Ảnh hoặc bản ghi phiên làm việc thật với Claude và Codex: yêu cầu, kế hoạch, kết quả.
- [ ] Một task chạy đủ quy trình mới, có review chéo giữa hai công cụ.
- [ ] Kết quả chạy test trên bản nộp.
