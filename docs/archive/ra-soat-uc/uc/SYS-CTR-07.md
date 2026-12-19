@title SYS-CTR-07 – Rà soát hợp đồng/phụ lục
@note (sys-ctr-07 lấy lại từ sprint 1 để bổ sung thêm)
@row Tên Use Case (SYS-CTR-07)
7. Rà soát hợp đồng/phụ lục
@row Tác nhân
Trưởng phòng Kinh doanh
@row Mục tiêu
Cho phép Trưởng phòng Kinh doanh tiếp nhận và rà soát hồ sơ hợp đồng hoặc phụ lục hợp đồng đã được trình duyệt thuộc phạm vi quản lý, kiểm tra nội dung kinh doanh (với phụ lục: các nội dung điều chỉnh so với hợp đồng gốc) và đưa ra quyết định chấp thuận, yêu cầu chỉnh sửa hoặc từ chối trước khi hồ sơ được chuyển sang Phòng Pháp chế.
@row Kích hoạt
Trưởng phòng Kinh doanh lựa chọn tiếp nhận một hồ sơ hợp đồng hoặc phụ lục đã được Nhân viên Kinh doanh trình duyệt.
@row Tiền điều kiện
1. Trưởng phòng Kinh doanh đã đăng nhập, có quyền phê duyệt.
2. Hồ sơ (hợp đồng hoặc phụ lục) ở trạng thái Đã trình (Submitted), thuộc phòng của Trưởng phòng.
3. Người dùng được giao tại bước Rà soát kinh doanh của lượt duyệt hiện tại (giao tự động khi trình, SYS-CTR-04).
@row Hậu điều kiện
1. Sau khi tiếp nhận, hồ sơ ở trạng thái Đang rà soát (Under Review).
2. Chấp thuận: bước Rà soát pháp lý chờ Trưởng phòng Pháp chế phân công (SYS-CTR-10).
3. Yêu cầu chỉnh sửa: hồ sơ chuyển Yêu cầu chỉnh sửa, lượt duyệt dừng.
4. Từ chối: hồ sơ chuyển Bị từ chối, lượt duyệt kết thúc.
5. Hệ thống lưu người thực hiện, thời điểm, kết quả, ý kiến và phiên bản hồ sơ.
@row Dòng cơ bản
1. Trưởng phòng mở "Hồ sơ chờ tôi duyệt".
2. Hệ thống hiển thị hồ sơ được giao (hợp đồng, phụ lục), dạng bảng hoặc Kanban, có tìm kiếm, lọc và sắp xếp.
3. Trưởng phòng chọn một hồ sơ; hệ thống hiển thị chi tiết hồ sơ, tệp đính kèm, bảng giá và tiến độ duyệt.
4. Trưởng phòng chọn "Tiếp nhận rà soát".
5. Hệ thống chuyển hồ sơ sang Đang rà soát và ghi nhận người, thời điểm tiếp nhận.
6. Trưởng phòng kiểm tra hồ sơ, chọn quyết định "Chấp thuận", nhập "Ý kiến rà soát".
7. Hệ thống hiển thị hộp thoại xác nhận; Trưởng phòng xác nhận.
8. Hệ thống kiểm tra người được giao, bước hiện tại, phiên bản hồ sơ và ý kiến bắt buộc (tối đa 4000 ký tự).
9. Hệ thống ghi nhận kết quả, thông báo cho Trưởng phòng Pháp chế cần phân công.
@row Dòng thay thế
A1 – Yêu cầu chỉnh sửa (tại bước 6): Nhập "Nội dung cần chỉnh sửa và lý do", xác nhận. Hồ sơ trả về cho người phụ trách; khi trình lại bắt đầu từ bước Trưởng phòng Kinh doanh.
A2 – Từ chối (tại bước 6): Nhập "Lý do từ chối", xác nhận. Lượt duyệt kết thúc; hệ thống thông báo người phụ trách.
A3 – Hồ sơ là phụ lục: Hệ thống hiển thị thêm hợp đồng gốc và so sánh nội dung điều chỉnh.
@row Dòng ngoại lệ
E1 – Không phải người được giao hoặc không có quyền: Hệ thống từ chối.
E2 – Bước đã xử lý hoặc lượt duyệt đã kết thúc: Hệ thống yêu cầu tải lại hồ sơ.
E3 – Phiên bản hồ sơ không khớp bản đã trình: Không ghi nhận quyết định.
E4 – Chưa tải được hợp đồng gốc của phụ lục: Không cho ghi nhận quyết định.
E5 – Thiếu ý kiến hoặc lý do: Hệ thống yêu cầu nhập.
E6 – Gửi thông báo thất bại: Quyết định được giữ; người dùng chọn "Gửi lại thông báo".
