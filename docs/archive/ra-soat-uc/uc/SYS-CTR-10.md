@title SYS-CTR-10 – Phân công người duyệt hồ sơ hợp đồng
@row Tên Use Case (SYS-CTR-10)
10. Phân công người duyệt hồ sơ hợp đồng
@row Tác nhân
Trưởng phòng Pháp chế (bước Rà soát pháp lý).
@row Mục tiêu
Chỉ định đúng một người rà soát pháp lý cho hợp đồng hoặc phụ lục khi hồ sơ tới bước đó. Bước Rà soát kinh doanh và Phê duyệt được hệ thống giao tự động.
@row Kích hoạt
Trưởng phòng nhận thông báo hoặc mở "Phân công người duyệt".
@row Tiền điều kiện
- Người dùng đã đăng nhập, có quyền phân công và là trưởng Phòng Pháp chế.
- Bước Rà soát pháp lý đang Chưa phân công trong lượt duyệt đang chạy.
@row Hậu điều kiện
- Thành công: bước có người được giao và chuyển sang Chờ tiếp nhận; hệ thống ghi người phân công, thời điểm phân công và thông báo cho người được giao.
- Sau khi phân công, người được giao của bước không được thay đổi; chỉ người này được xử lý bước (APR-01).
- Thất bại: bước giữ tình trạng Chờ phân công.
@row Dòng cơ bản
1. Trưởng phòng mở "Phân công người duyệt".
2. Hệ thống hiển thị hồ sơ đang chờ phân công.
3. Trưởng phòng chọn hồ sơ.
4. Hệ thống hiển thị danh sách người đủ điều kiện (Nhân viên Pháp chế, Trưởng phòng Pháp chế đang hoạt động, có quyền) và khối lượng đang xử lý.
5. Trưởng phòng chọn một người (có thể chọn chính mình) và chọn "Phân công".
6. Hệ thống kiểm tra quyền, lượt duyệt, phiên bản, bước còn chưa phân công và người được chọn.
7. Hệ thống lưu người được giao, chuyển bước sang Chờ tiếp nhận, ghi nhật ký, thông báo và hiển thị "Đã phân công".
@row Dòng thay thế
A1 – Không có hồ sơ: Hệ thống báo không có hồ sơ cần phân công.
A2 – Không có người phù hợp: Hệ thống thông báo, bước giữ nguyên.
A3 – Không thực hiện: Trưởng phòng rời màn hình; bước giữ nguyên.
@row Dòng ngoại lệ
E1 – Không có quyền hoặc không phải trưởng phòng: Hệ thống từ chối.
E2 – Bước đã được phân công: Không đổi người được giao.
E3 – Lượt duyệt đã kết thúc hoặc hồ sơ đã đổi phiên bản: Hệ thống từ chối.
E4 – Người được chọn không hợp lệ: Hệ thống báo không thể phân công.
