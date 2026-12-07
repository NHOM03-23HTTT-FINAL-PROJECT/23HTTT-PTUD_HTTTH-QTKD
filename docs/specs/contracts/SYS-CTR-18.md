# SYS-CTR-18 — Theo dõi hợp đồng sắp hết hạn

| Mục | Nội dung |
|---|---|
| Tác nhân | Nhân viên Kinh doanh phụ trách hợp đồng; Trưởng phòng Kinh doanh (người quản lý). |
| Mục tiêu | Xem các hợp đồng sắp hết hạn trong phạm vi phụ trách hoặc quản lý, kèm tình hình thực hiện khi có dữ liệu và được phép xem, để chủ động rà soát và liên hệ khách hàng về nhu cầu gia hạn. (US-CTR-25 – Theo dõi hợp đồng sắp hết hạn) |
| Kích hoạt | Người dùng chọn thẻ "Hợp đồng sắp hết hạn" trên trang làm việc, hoặc chọn trạng thái "Sắp hết hạn (30 ngày)" trong danh sách hợp đồng (SYS-CTR-02 – Xem danh sách hợp đồng/phụ lục theo quyền hạn). |

## Tiền điều kiện

- Người dùng đã đăng nhập và có quyền xem hợp đồng.

## Hậu điều kiện

- Hệ thống chỉ hiển thị hợp đồng và thông tin thực hiện thuộc phạm vi được phép xem.
- Không làm thay đổi hợp đồng, phụ lục, sản lượng hoặc công nợ; không tạo đề xuất gia hạn.

## Quy tắc xác định "sắp hết hạn"

- Chỉ xét hợp đồng ở trạng thái Có hiệu lực. Phụ lục không là một dòng trong danh sách.
- Ngày kết thúc hiện hành là ngày kết thúc của hợp đồng, đã tính các phụ lục gia hạn đã ký và đã đến ngày bắt đầu áp dụng. Phụ lục đã từng được ký và áp dụng vẫn được tính. Phụ lục chưa ký không làm thay đổi ngày này.
- Hợp đồng thuộc danh sách khi: ngày hiện tại ≤ ngày kết thúc hiện hành ≤ ngày hiện tại + 30 ngày; ngày tính theo giờ Việt Nam.
- Số ngày còn lại = ngày kết thúc hiện hành − ngày hiện tại. Giá trị 0 hiển thị là "Hết hạn hôm nay".
- Thẻ trên trang làm việc, danh sách việc cần theo dõi và danh sách hợp đồng dùng chung quy tắc này, cho cùng một kết quả trong cùng phạm vi.

## Dòng cơ bản

1. Người dùng chọn thẻ "Hợp đồng sắp hết hạn", hoặc mở danh sách hợp đồng và chọn trạng thái "Sắp hết hạn (30 ngày)".
2. Hệ thống kiểm tra quyền xem hợp đồng và xác định phạm vi: Nhân viên Kinh doanh xem hợp đồng do mình phụ trách.
3. Hệ thống lấy các hợp đồng trong phạm vi thỏa quy tắc "sắp hết hạn".
4. Hệ thống hiển thị tổng số hợp đồng, ngưỡng 30 ngày và danh sách có phân trang, **hợp đồng có ngày kết thúc gần nhất xếp trước**. Mỗi dòng gồm:
   - mã, tiêu đề và loại hợp đồng;
   - tên và mã khách hàng;
   - ngày bắt đầu và ngày kết thúc hiện hành;
   - số ngày còn lại;
   - trạng thái hợp đồng;
   - tình trạng gia hạn (bảng bên dưới);
   - người phụ trách.
5. Người dùng chọn một hợp đồng.
6. Hệ thống kiểm tra lại quyền và hiển thị trang chi tiết hợp đồng (SYS-CTR-06 – Xem chi tiết hợp đồng/phụ lục).
7. Nếu người dùng được xem khách hàng, trang chi tiết hiển thị thông tin liên hệ hiện tại của khách hàng gồm người liên hệ, số điện thoại và email. Mục chưa có dữ liệu ghi "Chưa có".
8. Trang chi tiết hiển thị khu vực "Tình hình thực hiện" gồm hai phần độc lập là Sản lượng và Công nợ.
9. Ở phần Sản lượng, hệ thống hiển thị sản lượng thuộc các kỳ đã khóa của hợp đồng theo kỳ, dịch vụ, đơn vị tính và số lượng, lấy theo bản chốt mới nhất của mỗi kỳ, kèm thời điểm chốt. Kỳ gần nhất hiển thị trước. Hệ thống không cộng chung các đơn vị tính khác nhau.
10. Ở phần Công nợ, do hệ thống chưa có nguồn dữ liệu công nợ, hệ thống ghi "Chưa có nguồn dữ liệu công nợ".
11. Người dùng rà soát và liên hệ khách hàng ngoài hệ thống.
12. Khi người dùng quay lại danh sách, hệ thống giữ điều kiện lọc và trang đang xem, đồng thời tải lại dữ liệu mới nhất. Use Case kết thúc.

### Tình trạng gia hạn

Chỉ xét phụ lục gia hạn thời hạn chưa được tính vào ngày kết thúc hiện hành. Nếu có nhiều phụ lục đang xử lý, hiển thị phụ lục được cập nhật gần nhất, kèm mã phụ lục.

| Tình trạng hiển thị | Điều kiện |
|---|---|
| Chưa có phụ lục gia hạn | Không có phụ lục gia hạn, hoặc các phụ lục này đã bị hủy, bị từ chối hoặc hết hiệu lực mà chưa được ký. |
| Đang soạn | Phụ lục ở trạng thái Nháp hoặc Yêu cầu chỉnh sửa. |
| Đang phê duyệt | Phụ lục ở trạng thái Đã trình hoặc Đang rà soát. |
| Chờ ký | Phụ lục đã được duyệt hoặc đang ký. |
| Đã ký, chờ áp dụng | Phụ lục đã ký nhưng chưa đến ngày bắt đầu áp dụng; hiển thị thêm ngày kết thúc mới và ngày áp dụng. |

## Dòng thay thế

### A1 — Người dùng là Trưởng phòng Kinh doanh (bước 1, 2)

- Trang làm việc của Trưởng phòng có thẻ "Hợp đồng sắp hết hạn" với số hợp đồng của phòng; chọn thẻ mở danh sách đã lọc.
- Hệ thống giới hạn danh sách theo hợp đồng thuộc phòng do người dùng quản lý.
- Người dùng có thể lọc theo người phụ trách. Tiếp tục bước 3.
- Việc xem không cho phép Trưởng phòng chỉnh sửa hợp đồng thay người phụ trách.

### A2 — Không có hợp đồng sắp hết hạn (bước 3)

- Hệ thống hiển thị tổng số 0 và thông báo "Không có hợp đồng sắp hết hạn trong 30 ngày tới".
- Use Case kết thúc.

### A3 — Tìm kiếm và lọc (bước 4)

- Người dùng tìm theo mã, tiêu đề hợp đồng hoặc tên khách hàng; lọc theo khu vực thực hiện hoặc loại hợp đồng.
- Hệ thống áp dụng điều kiện trong phạm vi được phép và trong ngưỡng 30 ngày, cập nhật tổng số, trở về trang đầu và hiển thị các điều kiện đang áp dụng.
- Nếu không có kết quả, hệ thống thông báo "Không có hợp đồng đáp ứng điều kiện tìm kiếm" và cho phép xóa bộ lọc.

### A4 — Không có quyền xem sản lượng (bước 9)

- Người được xem sản lượng tại khu vực này là Nhân viên Kinh doanh phụ trách hợp đồng và Trưởng phòng Kinh doanh quản lý phòng sở hữu hợp đồng. Quyền này chỉ để xem, không mở quyền vào phân hệ sản lượng.
- Với người dùng khác, hệ thống ghi "Bạn không có quyền xem" và không trả về số liệu. Phần còn lại của trang vẫn sử dụng được.

### A5 — Chưa có dữ liệu sản lượng (bước 9)

- Nếu hợp đồng chưa có sản lượng thuộc kỳ đã khóa, hệ thống ghi "Chưa có sản lượng đã khóa".
- Hệ thống không dùng số 0 để thay cho dữ liệu chưa có hoặc không được xem.

## Dòng ngoại lệ

### E1 — Không có quyền truy cập (bước 2, 6)

- Hệ thống không cung cấp thông tin hợp đồng ngoài phạm vi, kể cả khi người dùng mở bằng đường dẫn trực tiếp hoặc tự đặt điều kiện lọc.
- Nếu Trưởng phòng Kinh doanh chưa được gán phòng quản lý, hệ thống không hiển thị dữ liệu hợp đồng.

### E2 — Không thể tải danh sách (bước 3)

- Hệ thống thông báo lỗi, không hiển thị tổng số 0 hoặc trạng thái danh sách trống, giữ điều kiện tìm kiếm và cho phép tải lại.

### E3 — Không thể tải chi tiết hợp đồng (bước 6)

- Hệ thống thông báo không tải được hồ sơ và cho phép tải lại.

### E4 — Không thể tải sản lượng (bước 9)

- Hệ thống báo lỗi tại phần Sản lượng và cho phép tải lại phần này; các thông tin khác của hợp đồng vẫn hiển thị.

## Ngoài phạm vi

- Lập, xem xét và quyết định đề xuất gia hạn (US-CTR-26).
- Gửi thông báo nhắc hạn; ghi nhận lịch sử liên hệ khách hàng.
- Lập, sửa sản lượng; xây dựng nguồn dữ liệu công nợ.
- Thay đổi ngưỡng 30 ngày.

## Đối chiếu tiêu chí chấp nhận

| Tiêu chí | Nội dung đáp ứng |
|---|---|
| AC-01 | Dòng cơ bản bước 1–4; quy tắc "sắp hết hạn"; E1. |
| AC-02 | Dòng cơ bản bước 4; Tình trạng gia hạn. |
| AC-03 | Dòng cơ bản bước 8–10; A4, A5, E4. |
| AC-04 | A1. |

## Khoảng cách so với hệ thống hiện tại

| # | Hiện tại | Cần sửa | Phục vụ |
|---|---|---|---|
| 1 | Thẻ của nhân viên và danh sách tính ngày kết thúc hiện hành bằng hai cách khác nhau. | Dùng chung một cách tính. | AC-01 |
| 2 | Danh sách xếp theo thời điểm cập nhật. | Khi lọc "Sắp hết hạn", xếp theo ngày kết thúc gần nhất. | Mục tiêu rà soát |
| 3 | Chưa có số ngày còn lại, tình trạng gia hạn và ngưỡng đang áp dụng. | Bổ sung khi lọc "Sắp hết hạn". | AC-02, mục tiêu rà soát |
| 4 | Khi trống chỉ có thông báo chung của bộ lọc. | Thông báo riêng theo A2. | AC-02 |
| 5 | Trang chi tiết chỉ hiện một thông tin liên hệ. | Hiện đủ người liên hệ, số điện thoại, email hiện tại. | Mục tiêu liên hệ khách hàng |
| 6 | Chưa có "Tình hình thực hiện"; vai trò Kinh doanh chưa xem được sản lượng. | Bổ sung khu vực này và phần xem sản lượng theo phạm vi hợp đồng. | AC-03 |
| 7 | Trang làm việc của Trưởng phòng chưa có thẻ; danh sách chưa có ô lọc người phụ trách. | Bổ sung thẻ và ô lọc. | AC-04 |
