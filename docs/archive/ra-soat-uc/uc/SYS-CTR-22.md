@title SYS-CTR-22 – Theo dõi hợp đồng sắp hết hạn
@note 22. Theo dõi hợp đồng sắp hết hạn - US-CTR-25
@note Theo dõi hợp đồng sắp hết hạn
@row Tên Use Case (SYS-CTR-22)
22. Theo dõi hợp đồng sắp hết hạn
@row Tác nhân
Nhân viên Kinh doanh phụ trách hợp đồng Trưởng phòng Kinh doanh (người quản lý).
@row Mục tiêu
Xem các hợp đồng sắp hết hạn trong phạm vi phụ trách hoặc quản lý, kèm tình hình thực hiện được phép xem, để chủ động rà soát và liên hệ khách hàng về nhu cầu gia hạn.
@row Kích hoạt
Người dùng chọn thẻ "Hợp đồng sắp hết hạn" trên trang làm việc, hoặc chọn trạng thái "Sắp hết hạn (30 ngày)" trong danh sách hợp đồng (SYS-CTR-02 – Xem danh sách hợp đồng/phụ lục theo quyền hạn).
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền xem hợp đồng. Quy tắc “sắp hết hạn”: Là hợp đồng, không phải phụ lục. Trạng thái là "Có hiệu lực". Ngày kết thúc hiện hành (tính cả phụ lục gia hạn) còn từ 0 đến 30 ngày.
@row Hậu điều kiện
Hệ thống chỉ hiển thị hợp đồng và thông tin thực hiện thuộc phạm vi được phép xem. Không làm thay đổi hợp đồng, phụ lục, sản lượng hoặc công nợ; không tạo đề xuất gia hạn.
@row Dòng cơ bản
1. Người dùng chọn thẻ "Hợp đồng sắp hết hạn", hoặc mở danh sách hợp đồng và chọn tab "Sắp hết hạn (30 ngày)".
2. Hệ thống kiểm tra quyền xem hợp đồng và xác định phạm vi: Nhân viên Kinh doanh xem hợp đồng do mình phụ trách.
3. Hệ thống lấy các hợp đồng trong phạm vi thỏa quy tắc "sắp hết hạn".
4. Hệ thống hiển thị tổng số hợp đồng, ngưỡng 30 ngày và danh sách có phân trang (10 hoặc 20 dòng), hợp đồng có ngày kết thúc gần nhất xếp trước. Mỗi dòng gồm:
- mã, tiêu đề và loại hợp đồng;
- tên và mã khách hàng;
- ngày bắt đầu và ngày kết thúc hiện hành;
- số ngày còn lại (làm nổi bật khi còn từ 14 ngày trở xuống);
- trạng thái hợp đồng;
- tình trạng gia hạn (bảng bên dưới);
- người phụ trách.
5. Người dùng chọn một hợp đồng.
6. Hệ thống kiểm tra lại quyền và hiển thị trang chi tiết hợp đồng (SYS-CTR-06 – Xem chi tiết hợp đồng/phụ lục), kèm tình trạng gia hạn.
7. Nếu người dùng được xem khách hàng, trang chi tiết hiển thị thông tin liên hệ hiện tại của khách hàng gồm người liên hệ (kèm chức vụ), số điện thoại và email. Mục chưa có dữ liệu ghi "Chưa có".
8. Trang chi tiết hiển thị khu vực "Tình hình thực hiện" gồm hai phần độc lập là Sản lượng và Công nợ.
9. Ở phần Sản lượng, hệ thống hiển thị sản lượng thuộc các kỳ đã khóa của hợp đồng theo kỳ, dịch vụ, đơn vị tính và số lượng, lấy theo bản chốt mới nhất của mỗi kỳ, kèm thời điểm chốt. Kỳ gần nhất hiển thị trước. Hệ thống không cộng chung các đơn vị tính khác nhau.
10. Ở phần Công nợ, do hệ thống chưa có nguồn dữ liệu công nợ, hệ thống ghi "Chưa có nguồn dữ liệu công nợ".
11. Người dùng rà soát và liên hệ khách hàng ngoài hệ thống.
12. Khi người dùng quay lại danh sách bằng liên kết "Hợp đồng sắp hết hạn" trên đường dẫn của trang chi tiết, hệ thống giữ điều kiện lọc và trang đang xem, đồng thời tải lại dữ liệu mới nhất. Use Case kết thúc.
@row Dòng thay thế
A1 — Người dùng là Trưởng phòng Kinh doanh (bước 1, 2) Trang làm việc của Trưởng phòng có thẻ "Hợp đồng sắp hết hạn" với số hợp đồng của phòng; chọn thẻ mở danh sách đã lọc. Hệ thống giới hạn danh sách theo hợp đồng thuộc phòng do người dùng quản lý. Người dùng có thể lọc theo người phụ trách. Tiếp tục bước 3. Việc xem không cho phép Trưởng phòng chỉnh sửa hợp đồng thay người phụ trách. A2 — Không có hợp đồng sắp hết hạn (bước 3) Hệ thống hiển thị tổng số 0 và thông báo "Không có hợp đồng sắp hết hạn trong 30 ngày tới". Use Case kết thúc. A3 — Tìm kiếm và lọc (bước 4) Người dùng tìm theo mã, tiêu đề hợp đồng hoặc tên khách hàng; lọc theo khu vực thực hiện, loại hợp đồng hoặc tình trạng gia hạn (Chưa có phụ lục gia hạn, Đang lập phụ lục gia hạn, Đã gia hạn). Hệ thống áp dụng điều kiện trong phạm vi được phép và trong ngưỡng 30 ngày, cập nhật tổng số, trở về trang đầu và hiển thị các điều kiện đang áp dụng. Nếu không có kết quả, hệ thống thông báo "Không có hợp đồng đáp ứng điều kiện tìm kiếm" và cho phép xóa bộ lọc. Sau khi xóa, người dùng vẫn ở danh sách sắp hết hạn. A4 — Không có quyền xem sản lượng (bước 9) Người được xem sản lượng tại khu vực này là Nhân viên Kinh doanh phụ trách hợp đồng và Trưởng phòng Kinh doanh quản lý phòng sở hữu hợp đồng. Quyền này chỉ để xem, không mở quyền vào phân hệ sản lượng. Với người dùng khác, hệ thống ghi "Bạn không có quyền xem" và không trả về số liệu. Phần còn lại của trang vẫn sử dụng được. A5 — Chưa có dữ liệu sản lượng (bước 9) Nếu hợp đồng chưa có sản lượng thuộc kỳ đã khóa, hệ thống ghi "Chưa có sản lượng đã khóa". Hệ thống không dùng số 0 để thay cho dữ liệu chưa có hoặc không được xem.
@row Dòng ngoại lệ
E1 — Không có quyền truy cập (bước 2, 6) Hệ thống không cung cấp thông tin hợp đồng ngoài phạm vi, kể cả khi người dùng mở bằng đường dẫn trực tiếp hoặc tự đặt điều kiện lọc. Nếu Trưởng phòng Kinh doanh chưa được gán phòng quản lý, hệ thống không hiển thị dữ liệu hợp đồng. E2 — Không thể tải danh sách (bước 3) Hệ thống thông báo lỗi, không hiển thị tổng số 0 hoặc trạng thái danh sách trống, giữ điều kiện tìm kiếm và cho phép tải lại. E3 — Không thể tải chi tiết hợp đồng (bước 6) Hệ thống thông báo không tải được hồ sơ và cho phép tải lại. E4 — Không thể tải sản lượng (bước 9) Hệ thống báo lỗi tại phần Sản lượng và cho phép tải lại phần này; các thông tin khác của hợp đồng vẫn hiển thị. E5 — Không thể tải thông tin liên hệ khách hàng (bước 7) Hệ thống thông báo chưa tải được thông tin liên hệ và cho phép tải lại; các thông tin khác của hợp đồng vẫn hiển thị.
