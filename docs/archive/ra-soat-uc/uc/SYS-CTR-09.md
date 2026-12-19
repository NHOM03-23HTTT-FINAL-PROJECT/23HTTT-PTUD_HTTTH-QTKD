@title SYS-CTR-09 – Phê duyệt hợp đồng/phụ lục
@note Nguồn: US-CTR-06 – Phê duyệt hợp đồng ở cấp Ban Giám đốc; US-CTR-14 – Phê duyệt phụ lục ở cấp Ban Giám đốc (gộp vào US-CTR-06) (sys-ctr-09 lấy lại từ sprint 1 để bổ sung thêm)
@note Đặc tả use case SYS-CTR-09 – Phê duyệt hợp đồng và phụ lục:
@row Tên Use Case (SYS-CTR-09)
9. Phê duyệt hợp đồng/phụ lục
@row Tác nhân
Phó Giám đốc (PGĐ); Tổng Giám đốc (TGĐ) với hồ sơ giá trị từ 2 tỷ đồng.
@row Mục tiêu
Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối hồ sơ đã qua rà soát kinh doanh và pháp lý; bước phê duyệt cuối được thực hiện bằng ký duyệt.
@row Kích hoạt
Thành viên Ban Giám đốc nhận thông báo hoặc mở "Hồ sơ chờ phê duyệt".
@row Tiền điều kiện
1. Người dùng đã đăng nhập, có quyền phê duyệt.
2. Hồ sơ Đang rà soát, bước Kinh doanh và Pháp chế đã chấp thuận trong cùng lượt.
3. Người dùng được hệ thống giao tại bước Phê duyệt. Không cần tiếp nhận trước khi quyết định.
@row Hậu điều kiện
1. Giá trị dưới 2 tỷ: PGĐ ký duyệt, hồ sơ và bảng giá kèm theo chuyển Đã duyệt, sau đó hệ thống gửi ký cho khách hàng (SYS-CTR-12).
2. Giá trị từ 2 tỷ: PGĐ duyệt rồi TGĐ ký duyệt.
3. Yêu cầu chỉnh sửa hoặc từ chối: lượt duyệt dừng, không chuyển sang ký kết.
4. Hệ thống lưu người quyết định, thời điểm, ý kiến và phiên bản hồ sơ.
@row Dòng cơ bản
1. Người dùng mở "Hồ sơ chờ phê duyệt" và chọn hồ sơ.
2. Hệ thống hiển thị hồ sơ, tệp đính kèm, bảng giá, kết quả rà soát trước (kết luận pháp lý chỉ hiển thị cho Pháp chế).
3. Người dùng chọn "Ký duyệt" (ở bước duyệt cuối).
4. Người dùng xác nhận; hệ thống mở trang ký ở thẻ mới.
5. Người dùng ký trên bảng trắng.
6. Hệ thống ghi nhận phê duyệt và chữ ký phía công ty trong cùng một lần, chuyển hồ sơ sang Đã duyệt rồi Đang ký, gửi thư mời ký cho khách hàng.
@row Dòng thay thế
A1 – Hồ sơ từ 2 tỷ, bước PGĐ: Chọn "Duyệt và trình Tổng Giám đốc", nhập "Ý kiến phê duyệt"; hồ sơ chuyển đến TGĐ ký duyệt.
A2 – Yêu cầu chỉnh sửa: Nhập nội dung và lý do; hồ sơ trả về người phụ trách.
A3 – Từ chối: Nhập lý do; lượt duyệt kết thúc.
A4 – Phụ lục: Hiển thị thêm hợp đồng gốc và nội dung điều chỉnh.
A5 – Đóng trang ký mà chưa ký: Hồ sơ vẫn Đang rà soát; chọn "Ký duyệt" lại hoặc mở trang ký duyệt.
@row Dòng ngoại lệ
E1 – Không phải người được giao hoặc không có quyền: Hệ thống từ chối.
E2 – Bước trước chưa chấp thuận, lượt đã kết thúc hoặc phiên bản không khớp: Không ghi nhận.
E3 – Hợp đồng gốc của phụ lục không còn ở trạng thái cho phép: Không cho phê duyệt.
E4 – Điều kiện giá không đạt khi phê duyệt: Hệ thống chặn và báo lỗi.
E5 – Chưa cấu hình ký điện tử hoặc liên kết ký hết hạn: Hệ thống báo lỗi, hồ sơ giữ nguyên.
E6 – Chưa có Tổng Giám đốc để giao bước ký: Hệ thống từ chối.
