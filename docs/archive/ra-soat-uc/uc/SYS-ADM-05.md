@title SYS-ADM-05 – Xem nhật ký hoạt động của từng tài khoản
@row Tên Use Case (SYS-ADM-05)
Xem nhật ký hoạt động của từng tài khoản
@row Tác nhân
Quản trị hệ thống
@row Mục tiêu
Tra cứu danh sách nhật ký hoạt động của một tài khoản và xem chi tiết từng hoạt động để truy vết ai đã làm gì, lúc nào, trên đối tượng nào, thay đổi ra sao.
@row Kích hoạt
Người dùng chọn Nhật ký tại chi tiết một tài khoản, chọn Nhật ký hệ thống trong menu quản trị, hoặc chọn một mục trên Bảng điều khiển (SYS-ADM-04).
@row Tiền điều kiện
Người dùng đã đăng nhập (UC-CHUNG-01). Người dùng có quyền xem nhật ký truy vết (audit.view).
@row Hậu điều kiện
Hệ thống hiển thị các dòng nhật ký thỏa điều kiện lọc, có phân trang. Nhật ký và dữ liệu nghiệp vụ không thay đổi. Mỗi lần tra cứu danh sách và mỗi lần xem chi tiết được ghi thêm một dòng nhật ký.
@row Dòng cơ bản
Người dùng mở Nhật ký hệ thống.
Hệ thống kiểm tra quyền và hiển thị bộ lọc: Từ ngày, Đến ngày, Phòng ban, Người thực hiện, Loại đối tượng. Khi vào từ tài khoản hoặc Bảng điều khiển, điều kiện tương ứng (người thực hiện, khoảng ngày, phòng ban, hành động) được điền sẵn.
Hệ thống truy vấn nhật ký, mặc định 7 ngày gần nhất, mới nhất trước, 10 dòng mỗi trang, và ghi nhận lượt tra cứu vào nhật ký.
Hệ thống hiển thị tổng số bản ghi và các cột Thời điểm, Người thực hiện, Hành động, Đối tượng, Trạng thái (trước → sau), IP.
Người dùng đổi điều kiện lọc và chọn Tìm, nếu cần.
Người dùng chọn một dòng nhật ký.
Hệ thống hiển thị hộp thoại Chi tiết nhật ký gồm thông tin của dòng, ghi chú (nếu có) và bảng thay đổi (trường, trước, sau), đồng thời ghi nhận việc xem vào nhật ký.
Use case kết thúc khi người dùng đóng hộp thoại.
@row Dòng thay thế
**A1 – Xem toàn bộ lịch sử của một đối tượng (bước 7).** Người dùng chọn Xem toàn bộ lịch sử đối tượng; hệ thống lọc theo loại và đối tượng đó, bỏ giới hạn thời gian mặc định. Quay lại bước 3.
**A2 – Không có kết quả (bước 4).** Hệ thống hiển thị “Không có nhật ký phù hợp với điều kiện tìm kiếm”. Quay lại bước 5.
**A3 – Đặt lại (bước 5).** Hệ thống đưa bộ lọc về mặc định. Quay lại bước 3.
**A4 – Đóng hộp thoại (bước 7).** Hệ thống giữ nguyên danh sách, bộ lọc và trang đang xem.
**A5 – Mở đối tượng liên quan (bước 7).** Với hợp đồng, khu vực, khách hàng, bảng giá còn tồn tại và người dùng có quyền xem, người dùng chọn mã để mở chi tiết; nếu không, hệ thống ghi chú không còn tồn tại hoặc không có quyền mở.
@row Dòng ngoại lệ
**E1 – Không có quyền (bước 2).** Hệ thống hiển thị “Bạn không có quyền xem nhật ký truy vết” và không trả dữ liệu.
**E2 – Điều kiện lọc không hợp lệ (bước 5).** Ngày kết thúc trước ngày bắt đầu hoặc khoảng vượt 366 ngày (không áp dụng khi xem lịch sử một đối tượng): hệ thống báo lỗi tại ô lọc và không truy vấn.
**E3 – Yêu cầu sửa hoặc xóa nhật ký.** Giao diện không có thao tác sửa, xóa. Yêu cầu gửi trực tiếp bị từ chối (405) và việc từ chối được ghi vào nhật ký.
**E4 – Không thể tải danh sách (bước 3).** Hệ thống báo “Không tải được nhật ký” kèm liên kết Tải lại.
**E5 – Không tải được chi tiết (bước 7).** Hệ thống báo “Không tìm thấy dòng nhật ký” hoặc “Không tải được chi tiết”.
