@title SYS-ARE-14 – Tra cứu và theo dõi sản lượng thực hiện theo khu vực
@note US-ARE-10
@note Tra cứu và theo dõi sản lượng thực hiện theo khu vực
@row Tên Use Case (SYS-ARE-14)
14. Tra cứu và theo dõi sản lượng thực hiện theo khu vực
@row Tác nhân
Nhân viên Khai thác; Nhân viên Kế toán. Trưởng phòng Khai thác, Trưởng phòng Kế toán và Ban Giám đốc dùng cùng chức năng với phạm vi toàn bộ khu vực.
@row Mục tiêu
Xem tổng hợp sản lượng thực hiện tại khu vực theo kỳ ghi nhận để nắm khối lượng vận hành thực tế và theo dõi hiệu suất sử dụng mặt bằng. (US-ARE-10 – Tra cứu và theo dõi sản lượng thực hiện theo khu vực)
@row Kích hoạt
Người dùng mở thẻ "Sản lượng" trên trang chi tiết khu vực.
@row Tiền điều kiện
Người dùng đã đăng nhập và được xem khu vực. Người dùng có quyền xem sản lượng.
@row Hậu điều kiện
Hệ thống chỉ trả về sản lượng thuộc phạm vi được phép xem. Không làm thay đổi sản lượng, kỳ sản lượng hoặc tiến trình khóa kỳ đang diễn ra.
@row Dòng cơ bản
Người dùng mở trang chi tiết khu vực và chọn thẻ "Sản lượng". Hệ thống kiểm tra quyền và xác định phạm vi: Nhân viên Khai thác chỉ xem khu vực mình đang được phân công và các phân khu con của khu vực đó (ARE-10); Trưởng phòng Khai thác, Nhân viên Kế toán, Trưởng phòng Kế toán và Ban Giám đốc xem mọi khu vực. Hệ thống lấy các dòng sản lượng ghi nhận tại khu vực, mặc định của 3 kỳ gần nhất. Hệ thống hiển thị thẻ tổng hợp theo từng loại đại lượng và đơn vị tính. Hệ thống không cộng chung các đơn vị tính khác nhau. Hệ thống hiển thị bảng chi tiết, mỗi dòng là một hợp đồng trong một kỳ, gồm: kỳ ghi nhận (tháng/năm); khách hàng/hãng tàu; số hợp đồng; loại dịch vụ; số lượng và đơn vị tính; mã và tên khu vực theo snapshot lúc ghi nhận (ARE-08); tình trạng kỳ: Mở, Đã đối soát hoặc Đã khóa kỳ. Hệ thống xếp kỳ gần nhất trước, trong cùng kỳ xếp theo khách hàng. Người dùng chọn "Xuất báo cáo" và chọn định dạng bảng tính (.xlsx) hoặc tài liệu in (.pdf). Hệ thống tạo báo cáo theo đúng điều kiện đang áp dụng, ghi tên khu vực, kỳ, điều kiện lọc, người xuất và thời điểm xuất, ghi nhận lượt xuất và tải tập tin về. Use Case kết thúc.
@row Dòng thay thế
**A1 — Lọc số liệu (bước 4, 5)** Người dùng lọc theo kỳ (từ tháng đến tháng), khách hàng/hãng tàu, loại dịch vụ và phân khu trực thuộc; có thể chọn "Bao gồm khu vực con". Các điều kiện có thể kết hợp. Danh sách chọn khách hàng, dịch vụ và phân khu chỉ gồm giá trị có trong phạm vi được xem. Hệ thống cập nhật số liệu tổng hợp và bảng chi tiết theo cùng điều kiện, hiển thị điều kiện đang áp dụng và cho phép xóa bộ lọc. **A2 — Không có sản lượng (bước 3)** Hệ thống ghi "Chưa có sản lượng ghi nhận tại khu vực trong kỳ đã chọn"; số liệu tổng hợp để trống, không hiển thị 0. **A3 — Không có kết quả theo bộ lọc (A1)** Hệ thống thông báo "Không có sản lượng đáp ứng điều kiện lọc" và cho phép xóa bộ lọc. **A4 — Kỳ đang mở (bước 5)** Dòng thuộc kỳ Mở được ghi chú "Số liệu tạm, có thể thay đổi đến khi khóa kỳ". **A5 — Mở phiếu sản lượng (bước 5)** Người dùng thuộc Phòng Khai thác hoặc Phòng Kế toán chọn số hợp đồng trong một dòng để mở danh sách sản lượng của hợp đồng trong kỳ (SYS-OUT-05). Ban Giám đốc chỉ thấy văn bản, không có liên kết.
@row Dòng ngoại lệ
**E1 — Không có quyền xem sản lượng (bước 2)** Thẻ ghi "Bạn không có quyền xem sản lượng"; hệ thống không trả về số liệu, kể cả tổng số. Các thẻ khác vẫn sử dụng được. **E2 — Khu vực ngoài phạm vi được phân công (bước 2)** Với Nhân viên Khai thác, hệ thống thông báo không tìm thấy khu vực và không cung cấp số liệu. **E3 — Không thể tải số liệu (bước 3)** Thẻ thông báo lỗi, giữ điều kiện lọc và cho phép tải lại; không hiển thị số 0 hoặc danh sách trống. **E4 — Không thể xuất báo cáo (bước 8)** Hệ thống thông báo xuất thất bại, không tạo tập tin dở dang và cho phép thử lại.
