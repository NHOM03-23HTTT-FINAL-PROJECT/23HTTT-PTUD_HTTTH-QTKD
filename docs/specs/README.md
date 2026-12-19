# Đặc tả use case

116 use case, mỗi file một use case. **Sửa đặc tả ở các file `.md` này.** `Tong-hop-dac-ta-use-case.docx` là bản Word xuất một lần để nộp, không tự cập nhật theo.

| Module | Số UC |
| --- | --- |
| [Quản trị tài khoản](admin/README.md) | 8 |
| [Khu vực khai thác](areas/README.md) | 16 |
| [Hợp đồng và phụ lục](contracts/README.md) | 28 |
| [Khách hàng](customers/README.md) | 15 |
| [Sản lượng](outputs/README.md) | 12 |
| [Bảng thanh toán](payments/README.md) | 14 |
| [Bảng giá](prices/README.md) | 15 |
| [Chức năng chung](common/README.md) | 8 |

Mỗi `README.md` của module liệt kê use case, sơ đồ đã có, trang giao diện, service và API để làm participant.

## Lưu ý về mã UC

Spec cũ trong [archive/specs-cu](../archive/specs-cu/) có một số mã khác với bộ hiện tại. Đặt tên sơ đồ theo mã hiện tại.

| Mã cũ | Nội dung | Mã hiện tại |
| --- | --- | --- |
| SYS-ADM-01 | Dashboard hoạt động tài khoản phòng ban | SYS-ADM-04 |
| SYS-ADM-02 | Nhật ký hoạt động từng tài khoản | SYS-ADM-05 |
| SYS-ARE-14 | Tra cứu bảng giá theo khu vực | SYS-ARE-11 |
| SYS-ARE-15 | Hợp đồng, khách hàng liên kết khu vực | SYS-ARE-12 |
| SYS-CTR-18 | Theo dõi hợp đồng sắp hết hạn | SYS-CTR-22 |
| SYS-PAY-02-01, 02-02 | Gửi và xác nhận sản lượng | SYS-PAY-02 |
