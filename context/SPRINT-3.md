# Sprint 3

Tổng hợp từ [kế hoạch](../docs/sources/SprintPlan_QTKD.xlsx), sheet `Tổng quan` và `Sprint Backlog`. File này được bổ sung ngày 28/12/2026, sau khi sprint kết thúc. Nội dung là phạm vi theo kế hoạch, không phải tiến độ.

## Mục tiêu

Sprint 3 theo kế hoạch chạy từ **22/11/2026 đến 05/12/2026** (tuần 9-10): 46 US, 104 task (TASK-184..287), 233 giờ.

Bảng thanh toán đủ vòng đời, có ký điện tử mô phỏng; mở khóa kỳ sản lượng; hủy ngang, chấm dứt và gia hạn hợp đồng; kết thúc hiệu lực bảng giá; import Excel khu vực; các màn tra cứu; test E2E và deploy.

Kết quả cần đạt: chạy trọn luồng sản lượng đã khóa → bảng thanh toán → duyệt → ký → phát hành.

## Phân công theo thành viên

| Thành viên | Nội dung | Task |
| --- | --- | --- |
| Xuân | Hợp đồng sắp hết hạn (CTR-25); tra cứu theo khu vực (ARE-14, 15); AI Agent sản phẩm (PB-74); deploy | TASK-184..195 |
| Hiếu | Tra cứu theo khách hàng (CUS-08..11); hồ sơ tính phí (CUS-16); lịch sử bảng giá (PRC-17); hủy bảng thanh toán (PAY-12, 13) | TASK-196..212 |
| Minh | Trình, duyệt, phát hành bảng thanh toán (PAY-04, 05, 06, 09); mở khóa sản lượng (OUT-09, 10, 11); lịch sử sản lượng (OUT-14) | TASK-213..227 |
| Đan Anh | Lập, tính tiền, đối soát, chỉnh sửa bảng thanh toán (PAY-01, 02, 03, 14, 15; OUT-08, 12; PRC-12) | TASK-228..242 |
| Tuấn | Gia hạn hợp đồng (CTR-26, 27); import, sản lượng và lịch sử khu vực (ARE-03, 10, 11, 16); test E2E | TASK-243..257 |
| Lộc | Quy trình duyệt, ký điện tử, yêu cầu chỉnh sửa, tiến độ bảng thanh toán (PAY-07, 08, 10, 11, 16, 17) | TASK-258..272 |
| Phong | Hủy ngang, chấm dứt hợp đồng (CTR-20..24); nhắc hạn và kết thúc bảng giá (PRC-15, 16) | TASK-273..287 |

## Lưu ý

- **Mã task không thống nhất.** Mã trong workbook khác mã trong tên PR và issue GitHub. Ví dụ TASK-200 trong workbook là tra cứu theo khách hàng, còn PR #823 dùng TASK-200 cho quyền xem bảng giá của Kế toán trưởng. Khi nhận việc, xác định theo số issue/PR và use case.
- Mã US trong bảng trên khác mã use case `SYS-*` trong `docs/specs/`. Bảng mã cũ và mới ở [docs/specs/README.md](../docs/specs/README.md).
- Vai trò Kế toán trưởng và tuyến ký duyệt theo mốc 2 tỷ được bổ sung sau kế hoạch. Căn cứ là đặc tả hiện hành.
- **AI Agent sản phẩm (PB-74):** kế hoạch ghi "cần xác nhận với GV". Repo hiện chỉ có thư mục giữ chỗ, chưa có tính năng.
