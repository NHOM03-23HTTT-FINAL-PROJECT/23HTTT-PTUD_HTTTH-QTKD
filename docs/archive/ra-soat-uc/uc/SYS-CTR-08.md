@title SYS-CTR-08 – Rà soát pháp lý hợp đồng/phụ lục
@note Nguồn: US-CTR-05 – Rà soát pháp lý hợp đồng; US-CTR-13 – Rà soát pháp lý phụ lục hợp đồng (gộp vào US-CTR-05) (sys-ctr-08 lấy lại từ sprint 1 để bổ sung thêm)
@note Đặc tả use case SYS-CTR-08 – Rà soát pháp lý hợp đồng và phụ lục (chưa
@row Tên Use Case (SYS-CTR-08)
8. Rà soát pháp lý hợp đồng/phụ lục
@row Tác nhân
Chính: người được phân công rà soát pháp lý (Nhân viên Pháp chế hoặc Trưởng phòng Pháp chế). Phối hợp: phòng ban được yêu cầu xác minh.
@row Mục tiêu
Rà soát pháp lý hợp đồng hoặc phụ lục đã được Trưởng phòng Kinh doanh chấp thuận, phối hợp xác minh khi cần và trình hồ sơ đạt yêu cầu lên Ban Giám đốc.
@row Kích hoạt
Người được phân công nhận thông báo hoặc mở "Chờ rà soát pháp lý".
@row Tiền điều kiện
1. Người dùng đã đăng nhập, có quyền rà soát pháp lý.
2. Hồ sơ đang Đang rà soát, bước Trưởng phòng Kinh doanh đã chấp thuận.
3. Người dùng được giao tại bước Rà soát pháp lý (SYS-CTR-10).
@row Hậu điều kiện
1. Chấp thuận: kết luận được lưu, hồ sơ được trình và giao thẳng cho Phó Giám đốc; hồ sơ vẫn Đang rà soát.
2. Yêu cầu chỉnh sửa: hồ sơ chuyển Yêu cầu chỉnh sửa, lượt duyệt dừng.
3. Từ chối: hồ sơ chuyển Bị từ chối, lượt duyệt kết thúc.
4. Kết luận pháp lý chỉ hiển thị cho vai trò Pháp chế.
@row Dòng cơ bản
1. Người dùng mở "Chờ rà soát pháp lý" (các nhóm: Chờ rà soát, Hủy / chấm dứt, Đã rà soát).
2. Người dùng chọn hồ sơ; hệ thống hiển thị nội dung, tệp đính kèm, bảng giá và kết quả rà soát trước.
3. Người dùng chọn "Tiếp nhận rà soát".
4. Người dùng kiểm tra pháp lý, chọn "Chấp thuận", nhập "Kết luận rà soát pháp lý".
5. Người dùng xác nhận "Chấp thuận và trình Ban Giám đốc".
6. Hệ thống kiểm tra người được giao, bước, phiên bản và kết luận.
7. Hệ thống ghi nhận chấp thuận, tự chuyển hồ sơ đến Phó Giám đốc (không cần thao tác trình riêng và không cần Giám đốc phân công) và thông báo.
@row Dòng thay thế
A1 – Phối hợp xác minh: Người dùng chọn "Yêu cầu phối hợp", chọn "Phòng ban phối hợp", nhập "Nội dung cần xác minh", "Hạn phản hồi", tài liệu liên quan. Người của phòng đó phản hồi tại mục phối hợp; yêu cầu đóng khi bước pháp lý kết thúc.
A2 – Yêu cầu chỉnh sửa (tại bước 4): Nhập nội dung và lý do; hồ sơ trả về người phụ trách, trình lại từ Trưởng phòng Kinh doanh.
A3 – Từ chối (tại bước 4): Nhập lý do; lượt duyệt kết thúc, thông báo người phụ trách và Trưởng phòng Kinh doanh.
A4 – Phụ lục: Hệ thống hiển thị hợp đồng gốc và các phụ lục liên quan để đối chiếu.
@row Dòng ngoại lệ
E1 – Không phải người được giao: Hệ thống từ chối.
E2 – Bước trước chưa chấp thuận, bước đã xử lý hoặc phiên bản không khớp: Không ghi nhận quyết định.
E3 – Thiếu kết luận hoặc lý do: Hệ thống yêu cầu nhập.
E4 – Chưa đối chiếu được hợp đồng gốc của phụ lục: Không cho chấp thuận; vẫn cho yêu cầu chỉnh sửa hoặc từ chối.
E5 – Chưa có Phó Giám đốc để giao bước phê duyệt: Hệ thống từ chối chấp thuận và báo lỗi.
E6 – Chưa gửi được yêu cầu phối hợp: Hệ thống báo lỗi, không tạo yêu cầu.
