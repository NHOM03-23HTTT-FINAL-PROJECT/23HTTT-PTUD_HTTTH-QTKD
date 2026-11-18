# Sprint 2

## Mục tiêu và phạm vi

Theo `Tổng quan!A8:I8` của [kế hoạch](../docs/sources/SprintPlan_QTKD.xlsx) (cập nhật 09/11/2026): Sprint 2 chạy từ **08/11/2026 đến 21/11/2026** (tuần 7-8), demo MVP2 ngày **21/11**. Kế hoạch ghi **42 US, 105 task (TASK-079..183), 243 giờ**; Product Backlog có 46 dòng Sprint 02, gồm 42 US và 4 hạng mục nền tảng (PB-27, 28, 29, 73).

Mục tiêu: hoàn thiện nền tảng (tài khoản - phòng ban - vai trò, danh mục, audit log, thông báo qua Outbox, job theo ngày); vòng đời hợp đồng sau duyệt; toàn bộ phụ lục; bảng giá dự thảo được khách hàng xác nhận, duyệt, có phiên bản và hiệu lực; người liên hệ khách hàng; vận hành khu vực; ghi nhận và khóa kỳ sản lượng.

Các nội dung dưới đây là kế hoạch, không phải chức năng đã có. Đối chiếu hiện trạng repo trước khi coi một task là đã làm.

## Kết quả cần đạt (MVP2, demo 21/11)

- HĐ được ghi nhận ký rồi tự Effective khi đến ngày.
- Phụ lục được duyệt 3 cấp (TP Kinh doanh → Pháp chế → BGĐ), ký và có hiệu lực.
- Bảng giá dự thảo được khách hàng xác nhận, duyệt 2 cấp (TP Kinh doanh → BGĐ) rồi Effective; tạo phiên bản mới thì bản cũ chuyển Superseded.
- Sản lượng được ghi nhận, điều chỉnh và khóa kỳ.
- Có đủ đầu vào để lập thanh toán (Sprint 3).

## Lịch trong sprint

Theo cột ghi chú của Sprint Backlog:

| Giai đoạn | Thời gian | Loại task |
| --- | --- | --- |
| Đặc tả + sequence, planning, Figma, ERD | 08/11-10/11 | `[Spec]`, `[QL]`, `[Design]` |
| Migration + API, màn hình FE | 11/11-19/11 | `[BE]`, `[FE]` |
| Unit test rule + Postman, test plan, regression, demo | 19/11-21/11 | `[Test]` |

## Phân công theo thành viên

| Thành viên | Giờ | Nội dung chính | Task |
| --- | --- | --- | --- |
| Xuân | 37 | Planning/review, Figma S2, bảng giá dự thảo (PRC-01, 02), gửi bảng giá đã duyệt (PRC-10), dashboard từng phòng ban | TASK-079..091 |
| Hiếu | 35 | Người liên hệ (CUS-12..15), đổi MST (CUS-03), bảng giá hiệu lực (PRC-11), phiên bản mới và ngày bắt đầu (PRC-13, 14) | TASK-092..106 |
| Minh | 35 | Sản lượng (OUT-01..07, 13), API tài khoản - phòng ban - vai trò | TASK-108..123 |
| Đan Anh | 34 | Hủy/sửa bảng giá dự thảo (PRC-03, 04), duyệt phụ lục 3 cấp (CTR-11, 13, 14), Outbox + Notification, ERD S2 | TASK-124..127, 131..134, 136, 174..176 |
| Tuấn | 35 | Khu vực (ARE-05..09, CTR-28), test PRC-13/14 và duyệt phụ lục, test plan, regression, kịch bản demo | TASK-107, 137..152, 177 |
| Lộc | 35 | Trình/rút/duyệt bảng giá trên engine (PRC-05..09), rút/đề nghị hủy hồ sơ (CTR-17, 19), thiết kế ký điện tử cho S3 | TASK-128..130, 153..165 |
| Phong | 32 | Ký và hiệu lực HĐ/phụ lục (CTR-07, 08, 15), phụ lục (CTR-09, 10, 16), job theo ngày, kiểm thử thông báo | TASK-135, 166..173, 178..183 |

Người thực hiện từng task ghi tại `Sprint Backlog!A:J`. Task test có thể do người khác phụ trách (ví dụ Tuấn test PRC-13/14 và duyệt phụ lục, Phong test PRC-01/02).

## US theo nhóm (PB → US → task)

### Nền tảng

| PB | Nội dung | Phụ trách | Task |
| --- | --- | --- | --- |
| PB-27 | Outbox ghi cùng transaction nghiệp vụ, worker phát event + retry, Notification Service, chuông thông báo (UC-CHUNG-05); lỗi thông báo không làm hỏng dữ liệu duyệt (APR-07) | Đan Anh; Phong kiểm thử | TASK-131..135 |
| PB-28 | Job hằng ngày: HĐ Approved → Active/Effective theo ngày hiệu lực (CTR-05), Active → Expired; HĐ/phụ lục/bảng giá → Effective. Nhắc hạn (CTR-25, PRC-15) và kết thúc hiệu lực (PRC-16) thuộc Sprint 3 | Phong | TASK-181..183 |
| PB-29 | Tạo/sửa/khóa-mở/vô hiệu hóa tài khoản, đặt lại mật khẩu, gán phòng ban và vai trò; không tự đăng ký; audit mọi thay đổi. Dashboard từng phòng ban | Xuân (đặc tả, dashboard), Minh (API) | TASK-089, 090, 123 |
| PB-73 | Test plan S2, regression MVP1, kịch bản demo MVP2; planning và retro | Tuấn, Xuân | TASK-079, 091, 152 |
| PB-01 | Cập nhật ERD S2 (trạng thái + xác nhận KH trên bảng giá dự thảo, version bảng giá, kỳ sản lượng, phụ lục, người liên hệ, outbox); Figma S2 | Đan Anh, Xuân | TASK-136, 080 |

### Khách hàng

| PB | US | Nội dung | Task |
| --- | --- | --- | --- |
| PB-30 | CUS-03 | Đổi mã số thuế có kiểm soát: quyền riêng, bắt buộc lý do, 10 hoặc 13 chữ số, không trùng kể cả Suspended | TASK-096..099 |
| PB-31..34 | CUS-12, 13, 14, 15 | Thêm, sửa, loại người liên hệ; xác định người liên hệ chính (tối đa một) | TASK-092..095 |

### Khu vực

| PB | US | Nội dung | Task |
| --- | --- | --- | --- |
| PB-35 | ARE-05 | Điều chuyển khu vực cha (re-parenting): chỉ Trưởng phòng Khai thác, chặn vòng lặp và quá 3 cấp, ghi audit (ARE-11) | TASK-137..140 |
| PB-36, PB-37, PB-50 | ARE-06, 07, CTR-28 | Tạm ngưng/kích hoạt lại khu vực (ARE-06 xử lý nhánh con Active; kích hoạt con cần cha Active); thông báo HĐ liên quan, không tự đổi hiệu lực HĐ | TASK-141..144 |
| PB-38 | ARE-08 | Gán danh mục dịch vụ được khai thác (ARE-12) | TASK-145..147 (không có task test riêng) |
| PB-39 | ARE-09 | Phân công nhân sự theo thời gian hiệu lực (ARE-10, mục 5.5) | TASK-148..151 |

### Hợp đồng và phụ lục

| PB | US | Nội dung | Task |
| --- | --- | --- | --- |
| PB-40, PB-41 | CTR-07, 08 | Ghi nhận ký, lưu bản đã ký, trạng thái Signed → Effective theo ngày hiệu lực | TASK-166..169 |
| PB-42, PB-43, PB-22 | CTR-09, 10, 16 | Phụ lục: tạo, trình duyệt, chỉnh sửa (CTR-16 phần phụ lục; phần hợp đồng đã ở S1) | TASK-170..173 |
| PB-44, PB-45, PB-46 | CTR-11, 13, 14 | Duyệt phụ lục 3 cấp trên engine | TASK-174..177 |
| PB-47 | CTR-15 | Ký và hiệu lực phụ lục | TASK-178..180 |
| PB-48, PB-49 | CTR-17, 19 | Rút hồ sơ đã trình chưa được rà soát; đề nghị hủy hồ sơ chưa ký | TASK-161..164 |

### Bảng giá (bỏ báo giá; lập dự thảo gửi KH xác nhận, cập nhật 09/11)

| PB | US | Nội dung | Task |
| --- | --- | --- | --- |
| PB-52, PB-53 | PRC-01, 02 | Lập bảng giá dự thảo; gửi KH và ghi nhận xác nhận, lưu lịch sử gửi/phản hồi | TASK-081..084 |
| PB-54, PB-55 | PRC-03, 04 | Hủy (kèm lý do) và sửa bảng giá chưa duyệt, gồm trạng thái Yêu cầu chỉnh sửa | TASK-124..127 |
| PB-56, PB-57 | PRC-05, 06 | Trình/rút bảng giá trên engine duyệt | TASK-153..156 |
| PB-58, PB-59 | PRC-07, 08 | Duyệt 2 cấp (TP KD → BGĐ): phê duyệt / yêu cầu chỉnh sửa / từ chối; chỉ người được giao ở bước hiện tại (APR-01) | TASK-157..160 |
| PB-60 | PRC-09 | Theo dõi tiến độ và lịch sử các lượt duyệt | TASK-128..130 |
| PB-61 | PRC-10 | Gửi bảng giá đã duyệt cho KH và Phòng Kế toán | TASK-085..088 |
| PB-62 | PRC-11 | Đến ngày bắt đầu chuyển Approved → Effective; phiên bản cũ → Superseded | TASK-100..103 |
| PB-63, PB-64 | PRC-13, 14 | Phiên bản mới bảng giá; ngày bắt đầu dựa trên kỳ đã lập bảng thanh toán; chặn chồng thời gian | TASK-104..107 |

### Sản lượng

| PB | US | Nội dung | Task |
| --- | --- | --- | --- |
| PB-65..67 | OUT-01, 02, 03 | Ghi nhận sản lượng, tiếp nhận từ khu vực, xử lý ngoại lệ (trùng, thiếu chứng từ); không ghi vào kỳ đã khóa | TASK-108..111 |
| PB-68, PB-69 | OUT-04, 05 | Điều chỉnh khi chưa khóa kỳ, truy vết sau điều chỉnh | TASK-112..115 |
| PB-70, PB-71 | OUT-06, 07 | Tổng hợp và khóa kỳ (chỉ Trưởng phòng Khai thác). Mở khóa là Sprint 3 | TASK-116..119 |
| PB-72 | OUT-13 | Tra cứu sản lượng theo quyền | TASK-120..122 |

## Kịch bản nghiệm thu MVP2 theo kế hoạch

1. HĐ Approved được ghi nhận ký, lưu bản đã ký, tự chuyển Effective khi đến ngày hiệu lực (job theo ngày).
2. Lập phụ lục gắn HĐ gốc, trình, duyệt 3 cấp, ghi nhận ký, có hiệu lực.
3. Lập bảng giá dự thảo, gửi KH, ghi nhận KH đồng ý, trình, TP Kinh doanh rồi BGĐ duyệt; người không được giao không duyệt được; rút được khi TP chưa xử lý.
4. Bảng giá đến ngày hiệu lực thành Effective; tạo phiên bản mới thì bản cũ thành Superseded; không chồng thời gian.
5. Khu vực: đổi khu vực cha, tạm ngưng/kích hoạt lại, gán dịch vụ, phân công nhân sự; HĐ liên quan nhận thông báo.
6. Ghi nhận, điều chỉnh, tổng hợp và khóa kỳ sản lượng; kỳ đã khóa không sửa trực tiếp.
7. Thông báo qua Outbox hiện ở chuông; lỗi thông báo không làm hỏng dữ liệu nghiệp vụ.
8. Regression MVP1 pass; test case PRC-01..06, sản lượng, thông báo pass.

Nguồn: `Tổng quan!F8`, `Product Backlog!A27:I73`. Danh sách chi tiết các bước demo do Tuấn chốt ở TASK-152.

## Ngoài phạm vi Sprint 2

Thuộc Sprint 3 theo kế hoạch: lập/tính tiền/đối soát bảng thanh toán và ký điện tử bảng thanh toán; mở khóa kỳ sản lượng; hủy ngang, chấm dứt, gia hạn HĐ; nhắc hạn HĐ/bảng giá và kết thúc hiệu lực bảng giá (CTR-25, PRC-15, PRC-16); import Excel khu vực; các màn tra cứu; E2E và deploy. Sprint 2 chỉ chuẩn bị thiết kế dịch vụ ký điện tử (TASK-165).

Đã bỏ khỏi kế hoạch: US-APR-08 (PB-51, chuyển người duyệt khi vắng mặt, cập nhật 09/11) và US-SIG-01 (PB-132).

## Lưu ý và khoảng trống

- Workbook ghi Sprint 1 hiện là 21 US, 78 task, 267 giờ (`Tổng quan!A7:I7`), lệch với số 27 US/67 task/250 giờ trong [SPRINT-1.md](SPRINT-1.md). Chưa cập nhật SPRINT-1.md; đối chiếu với workbook trước khi dựa vào số liệu.
- Nhiều AC trong Product Backlog bị rút gọn (ghi "+N AC khác trong file user story"), và file user story chưa có trong repo. Không tự điền AC thiếu như yêu cầu đã chốt; nêu rõ khoảng trống.
- Mã US (ví dụ US-ARE-05) khác mã business rule cùng hậu tố trong PDF (ví dụ ARE-05 là dữ liệu sản lượng khu vực). Không gán nhầm.
- Bảng giá PRC-05..08 chạy trên workflow engine dùng chung; cấu hình 2 cấp (TP KD → BGĐ) khác 3 cấp của hợp đồng/phụ lục, nên engine không được cố định ba cấp.
- Tên tài khoản demo, nhóm quyền cho các chức năng mới và hành vi chi tiết khi chuyển trạng thái chưa được chốt trong repo; xem UC chi tiết hoặc hỏi người phụ trách.
