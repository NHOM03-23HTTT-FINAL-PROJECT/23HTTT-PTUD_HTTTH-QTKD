@title SYS-PRC-08 – Chỉnh sửa bảng giá chưa được duyệt
@note Nguồn: US-PRC-04 – Chỉnh sửa bảng giá chưa được duyệt (UC-PRC-02: dòng cơ bản, A1.1–A1.3, A3, A4, A5)
@note Đặc tả use case SYS-PRC-08 – Chỉnh sửa bảng giá chưa được duyệt:
@row Tên Use Case (SYS-PRC-08)
8.Chỉnh sửa bảng giá chưa được duyệt
@row Tác nhân
Nhân viên Kinh doanh phụ trách bảng giá.
@row Mục tiêu
Chỉnh sửa bảng giá chưa được duyệt để khắc phục sai sót hoặc cập nhật theo ý kiến người duyệt, khách hàng trước khi trình lại; mọi điều chỉnh đều có lý do và được lưu vết. (US-PRC-04 – Chỉnh sửa bảng giá chưa được duyệt)
@row Kích hoạt
Người dùng chọn "Chỉnh sửa" trên màn hình chi tiết bảng giá.
@row Tiền điều kiện
- Người dùng đã đăng nhập (UC-CHUNG-01) và là người phụ trách bảng giá.
- Bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối (US-PRC-04, AC-01).
@row Hậu điều kiện
- Thành công: nội dung mới được lưu; hệ thống ghi nội dung trước và sau, lý do, người sửa, thời điểm sửa (AC-07); trạng thái bảng giá giữ nguyên.
- Nếu điều chỉnh thuộc phạm vi áp dụng, dòng giá, dịch vụ hoặc thời gian hiệu lực, xác nhận trước đó của khách hàng không còn giá trị và bảng giá phải được gửi lại để khách hàng xác nhận theo SYS-PRC-02 (AC-08).
- Thất bại: nội dung đã lưu không thay đổi.
@row Dòng cơ bản
1. Người dùng mở màn hình chi tiết bảng giá.
2. Hệ thống hiển thị phạm vi áp dụng, thời gian hiệu lực, các dòng giá, tài liệu căn cứ, trạng thái và tình trạng xác nhận của khách hàng.
3. Người dùng chọn "Chỉnh sửa".
4. Hệ thống kiểm tra người dùng là người phụ trách và bảng giá đang ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối.
5. Hệ thống chuyển sang chế độ chỉnh sửa với các trường được phép sửa (AC-06): phạm vi áp dụng, thời gian hiệu lực, dòng giá (loại dịch vụ, khu vực thực hiện, đơn vị tính, đơn giá, thuế suất), thêm hoặc bớt dịch vụ, tài liệu căn cứ; mã bảng giá và trạng thái chỉ đọc.
6. Người dùng điều chỉnh nội dung và nhập lý do điều chỉnh.
7. Người dùng chọn "Lưu thay đổi".
8. Hệ thống kiểm tra lại như khi lập mới (AC-09): phạm vi rõ ràng; thời gian hiệu lực hợp lệ; dòng giá hợp lệ; không trùng thời gian với bảng giá Đã duyệt hoặc Đang áp dụng cùng đối tượng (trừ bảng giá sẽ được thay thế); không trùng đối tượng với một bảng giá chưa được duyệt khác (US-PRC-01, AC-07); có lý do điều chỉnh.
9. Hệ thống so sánh với nội dung đã lưu để xác định loại điều chỉnh: nội dung chính (phạm vi áp dụng, dòng giá, dịch vụ, thời gian hiệu lực) hay chỉ sửa lỗi trình bày, bổ sung tài liệu căn cứ.
10. Hệ thống lưu nội dung mới, ghi lịch sử điều chỉnh (nội dung trước và sau, lý do, người sửa, thời điểm). Nếu là điều chỉnh nội dung chính, hệ thống hủy hiệu lực xác nhận trước đó của khách hàng và đánh dấu bảng giá cần gửi lại để khách hàng xác nhận (SYS-PRC-02).
11. Hệ thống trở về chế độ xem chi tiết, hiển thị **"Cập nhật bảng giá thành công"** và nhắc gửi lại cho khách hàng nếu cần xác nhận lại.
@row Dòng thay thế
**A1 — Bảng giá đang Yêu cầu chỉnh sửa hoặc Bị từ chối (bước 2, 5)**
- Hệ thống hiển thị ý kiến hoặc lý do của người duyệt, người yêu cầu và thời điểm (AC-05).
- Người dùng chỉnh sửa theo dòng cơ bản; trạng thái bảng giá giữ nguyên. Sau khi khách hàng xác nhận lại (nếu cần), người dùng có thể trình duyệt lại. **A2 — Bảng giá là phiên bản mới (bước 5)**
- Với phiên bản mới của bảng giá đã duyệt (SYS-PRC-05), phạm vi áp dụng chỉ đọc; các nội dung khác được sửa theo dòng cơ bản (AC-06). **A3 — Chỉ sửa lỗi trình bày hoặc bổ sung tài liệu căn cứ (bước 9)**
- Hệ thống lưu thay đổi và ghi lịch sử, giữ nguyên xác nhận của khách hàng; không yêu cầu gửi lại (AC-08). **A4 — Người dùng hủy thao tác chỉnh sửa (bước 5–7)**
- Người dùng chọn "Hủy"; nếu đã có thay đổi, hệ thống yêu cầu xác nhận.
- Hệ thống bỏ các thay đổi chưa lưu và trở về chế độ xem chi tiết. Use Case kết thúc. **A5 — Không có thay đổi thực tế (bước 9)**
- Hệ thống thông báo không có nội dung cần cập nhật, không ghi lịch sử điều chỉnh.
@row Dòng ngoại lệ
**E1 — Người dùng không phải người phụ trách bảng giá** - Hệ thống từ chối chuyển sang chế độ chỉnh sửa và thông báo không đủ quyền. **E2 — Bảng giá đang Chờ duyệt** - Hệ thống không cho sửa (AC-02) và hướng dẫn rút hồ sơ (SYS-PRC-10) hoặc chờ kết quả duyệt. **E3 — Bảng giá Đã duyệt (kể cả chưa đến ngày áp dụng) hoặc Đang áp dụng** - Hệ thống không cho sửa (AC-03) và hướng dẫn tạo phiên bản mới (SYS-PRC-05). **E4 — Bảng giá Bị thay thế, Hết hiệu lực hoặc Đã hủy** - Hệ thống không cho sửa (AC-04) và hướng dẫn lập bảng giá mới cho giai đoạn tiếp theo (SYS-PRC-01). **E5 — Thiếu lý do điều chỉnh** - Hệ thống không lưu và yêu cầu nhập lý do (AC-07); dữ liệu đang nhập được giữ trên biểu mẫu. **E6 — Nội dung không hợp lệ hoặc bị trùng (bước 8)**
- Hệ thống chỉ rõ trường và nguyên nhân: phạm vi chưa rõ, thời gian hiệu lực sai, dòng giá không hợp lệ, trùng thời gian với bảng giá Đã duyệt / Đang áp dụng, hoặc trùng đối tượng với bảng giá chưa được duyệt khác.
- Hệ thống không lưu, giữ dữ liệu đang nhập để người dùng sửa lại. **E7 — Bảng giá bị thay đổi đồng thời** - Hệ thống phát hiện phiên bản đã thay đổi, không ghi đè dữ liệu mới hơn và yêu cầu tải lại bảng giá. **E8 — Không thể lưu nội dung chỉnh sửa** - Hệ thống thông báo cập nhật thất bại; dữ liệu đã lưu trước đó được giữ nguyên.
