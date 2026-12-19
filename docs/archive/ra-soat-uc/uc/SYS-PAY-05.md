@title SYS-PAY-05 – Duyệt bảng thanh toán
@note Nguồn: US-PAY-05 – Duyệt bảng thanh toán; gộp US-PAY-06 – Hoàn tất phê duyệt
@note Đặc tả use case SYS-PAY-05 – Duyệt bảng thanh toán:
@row Tên Use Case (SYS-PAY-05)
Duyệt bảng thanh toán
@row Tác nhân
Người được giao tại bước duyệt hiện tại:
- Bước Duyệt kế toán: Nhân viên Kế toán hoặc Kế toán trưởng được phân công.
- Bước Ban Giám đốc: Phó Giám đốc, và Tổng Giám đốc với hợp đồng từ 2 tỷ.
@row Mục tiêu
Cho phép người được giao kiểm tra bảng thanh toán đã trình và quyết định duyệt, yêu cầu chỉnh sửa hoặc từ chối theo tuyến cố định Duyệt kế toán → Phê duyệt, bảo đảm chỉ bảng đúng số liệu mới được chuyển sang ký.
@row Kích hoạt
Người được giao mở bảng từ thông báo hoặc danh sách "Bảng thanh toán chờ duyệt".
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01).
- Bảng thanh toán ở trạng thái Trình duyệt (Submitted) và lượt duyệt hiện tại đang chạy.
- Người dùng là người được giao tại bước hiện tại (do trưởng bộ phận phân công hoặc tự nhận theo SYS-PAY-16); bước chưa được xử lý; các bước trước đã được duyệt hợp lệ.
@row Hậu điều kiện
- Nếu duyệt ở bước Duyệt kế toán: kết quả bước được ghi nhận, bước Phê duyệt chuyển sang Chờ phân công để Giám đốc phân công (SYS-PAY-16); bảng vẫn ở Trình duyệt.
- Nếu duyệt ở bước Phê duyệt: lượt duyệt hoàn tất, bảng chuyển sang Đã duyệt (Approved), không được chỉnh sửa trực tiếp và Nhân viên Kế toán được thông báo để gửi ký (SYS-PAY-07).
- Nếu yêu cầu chỉnh sửa: bảng chuyển sang Yêu cầu sửa (Revision), lượt duyệt hiện tại dừng; sau khi chỉnh sửa, bảng được trình lại từ bước Duyệt kế toán.
- Nếu từ chối: bảng chuyển sang Bị từ chối (Rejected), lượt duyệt kết thúc và bảng không được trình lại (APR-04).
- Hệ thống lưu người quyết định, bước, thời điểm, kết quả, ý kiến hoặc lý do và phiên bản bảng được xem xét.
@row Dòng cơ bản
1. Người được giao mở danh sách "Bảng thanh toán chờ duyệt".
2. Hệ thống hiển thị các bảng có bước hiện tại được giao cho người dùng.
3. Người dùng chọn một bảng.
4. Hệ thống hiển thị nội dung bảng tại lúc trình, kết quả đối soát, ghi chú trình và ý kiến các bước trước.
5. Người dùng chọn "Duyệt" và nhập ý kiến. Ở bước ký duyệt của Ban Giám đốc, người dùng vẽ chữ ký.
6. Hệ thống kiểm tra ý kiến, người được giao, bước hiện tại, phiên bản bảng và các yêu cầu đang chờ.
7. Hệ thống ghi kết quả bước. Nếu còn bước sau, bảng giữ Trình duyệt và chuyển sang người duyệt tiếp theo.
8. Nếu là bước cuối, bảng chuyển sang Đã duyệt; chữ ký ở bước ký duyệt là chữ ký đại diện công ty.
9. Hệ thống thông báo cho người lập để gửi ký (SYS-PAY-07).
@row Dòng thay thế
A1 – Yêu cầu sửa: Người duyệt chọn yêu cầu sửa và nhập ý kiến; bảng chuyển sang Yêu cầu sửa, lượt duyệt kết thúc.
A2 – Từ chối: Người duyệt chọn từ chối và nhập ý kiến; bảng chuyển sang Bị từ chối, không trình lại.
A3 – Hợp đồng từ 2 tỷ: Phó Giám đốc duyệt (không ký), Tổng Giám đốc ký duyệt ở bước cuối.
@row Dòng ngoại lệ
E1 – Không phải người được giao, hoặc là người lập/người trình: Hệ thống từ chối.
E2 – Bước đã được xử lý hoặc chưa đến lượt: Hệ thống từ chối.
E3 – Thiếu ý kiến: Yêu cầu nhập.
E4 – Ký duyệt nhưng chưa vẽ chữ ký: Yêu cầu ký.
E5 – Bảng đã đổi phiên bản hoặc đang có yêu cầu chỉnh sửa/hủy chờ duyệt: Không ghi nhận.
