# UC-CHUNG-07 — Xem trang làm việc theo vai trò

| Mục | Nội dung |
|---|---|
| Tên UC | Xem trang làm việc theo vai trò |
| Use case ID | UC-CHUNG-07 |
| Mô tả | Use case mô tả quá trình người dùng nội bộ xem trang làm việc (dashboard) ngay sau khi đăng nhập: hồ sơ đang chờ chính mình xử lý, số thông báo chưa đọc, các chỉ số và khối thông tin đặc trưng cho vai trò, để mở nhanh đúng hồ sơ cần làm. Mỗi tài khoản có một vai trò (ADR 0001); trang chỉ hiển thị dữ liệu trong phạm vi quyền của vai trò đó và không làm thay đổi dữ liệu nghiệp vụ. |
| Actor | Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Nhân viên/Trưởng phòng Pháp chế, Thành viên Ban Giám đốc, Tổng Giám đốc, Quản trị hệ thống |
| Độ ưu tiên | Cao |
| Trigger | Người dùng đăng nhập thành công (UC-CHUNG-01), chọn logo hoặc "Bảng điều khiển" trên thanh điều hướng, hoặc bị chuyển về do không đủ quyền với trang đã yêu cầu. |

## Tiền điều kiện

1. Người dùng đã đăng nhập (UC-CHUNG-01) và phiên còn hiệu lực.
2. Tài khoản ở trạng thái "Đang hoạt động" và đã đổi mật khẩu tạm (nếu được yêu cầu).

## Hậu điều kiện

Thành công:

- Hệ thống hiển thị trang làm việc đúng vai trò, chỉ gồm dữ liệu trong phạm vi người dùng được phép xem.
- Mỗi số đếm trên trang khớp với số dòng của danh sách mà nó mở tới.
- Dữ liệu nghiệp vụ, trạng thái hồ sơ và trạng thái đọc thông báo không thay đổi.

Thất bại:

- Khối không tải được hiển thị thông báo lỗi riêng; các khối khác vẫn hiển thị.

## Luồng cơ bản

1. Người dùng đăng nhập thành công hoặc chọn "Bảng điều khiển".
2. Hệ thống xác định vai trò, phòng ban và danh sách quyền của tài khoản từ phiên đăng nhập.
3. Hệ thống chọn bố cục và màu phân hệ theo vai trò (Kinh doanh xanh dương, Khai thác cam, Kế toán xanh lá, Pháp chế tím, Ban Giám đốc chàm, Quản trị hệ thống xanh lơ), dựng thanh bên chỉ gồm các mục người dùng có quyền.
4. Hệ thống hiển thị lời chào kèm họ tên, tên vai trò, phòng ban và ngày hiện tại; ngay sau đăng nhập hiện thông báo "Đăng nhập thành công" kèm thời điểm lần đăng nhập trước.
5. Hệ thống hiển thị số thông báo chưa đọc trên biểu tượng chuông (UC-CHUNG-05).
6. Hệ thống hiển thị khối "Hồ sơ chờ tôi xử lý" theo vai trò (A1–A10): mỗi dòng gồm loại việc, mã và tên hồ sơ, tình trạng bước (Chờ phân công, Chờ tiếp nhận, Đang rà soát), thời điểm giao kèm số ngày đã chờ và nút mở hồ sơ; sắp xếp cũ nhất trước, tối đa 5 dòng kèm "Xem tất cả". Việc chờ duyệt chỉ tính bước người dùng là người được giao.
7. Hệ thống hiển thị thẻ chỉ số và các khối riêng theo vai trò (A1–A10); mỗi khối tải độc lập, khối người dùng không có quyền thì không hiển thị.
8. Người dùng chọn một dòng hồ sơ, một thẻ chỉ số (mở danh sách đã lọc tương ứng) hoặc một liên kết truy cập nhanh.
9. Hệ thống kiểm tra quyền và mở màn hình tương ứng.
10. Kết thúc use case.

## Luồng thay thế

### A1 — Nhân viên Kinh doanh (tại bước 6–7)

Vai trò SalesStaff (`demo.sales`), phạm vi là khách hàng và hợp đồng do chính người dùng phụ trách. Hồ sơ chờ xử lý gồm hợp đồng Yêu cầu chỉnh sửa (cần sửa và trình lại, SYS-CTR-03, SYS-CTR-04) và hợp đồng Nháp chưa trình. Thẻ chỉ số: Nháp, Đang duyệt, Yêu cầu chỉnh sửa, Đã duyệt. Hệ thống hiển thị bảng "Hợp đồng của tôi" (5 hợp đồng cập nhật gần nhất: mã, tên, khách hàng, giá trị, trạng thái; nút "Chỉnh sửa", "Trình duyệt" hoặc "Xem" theo trạng thái), tiến độ phê duyệt của hồ sơ đang duyệt gần nhất (SYS-CTR-11) và truy cập nhanh: Tạo khách hàng, Tạo hợp đồng, Danh sách khách hàng, Tra cứu khu vực. Tiếp tục bước 8.

### A2 — Trưởng phòng Kinh doanh (tại bước 6–7)

Vai trò SalesManager (`demo.sales.manager`), phạm vi là hợp đồng và khách hàng của phòng mình quản lý (SYS-CTR-02). Hồ sơ chờ xử lý gồm các bước "Rà soát kinh doanh" được giao tự động cho người dùng khi nhân viên trình, ở tình trạng Chờ tiếp nhận hoặc Đang rà soát (SYS-CTR-07). Thẻ chỉ số: Chờ tiếp nhận, Đang rà soát, Hồ sơ của phòng đang ở bước sau, Khách hàng tạm ngưng. Hệ thống hiển thị bảng "Hồ sơ chờ tôi rà soát" (mã, tên, khách hàng, người trình, giá trị, thời điểm trình; nút "Tiếp nhận" hoặc "Rà soát"), số hợp đồng của phòng theo trạng thái, 5 quyết định tạm ngưng hoặc kích hoạt lại khách hàng gần nhất kèm lý do (SYS-CUS-03, SYS-CUS-04) và truy cập nhanh: Danh sách khách hàng, Danh sách hợp đồng, Theo dõi tiến độ, Tra cứu khu vực. Không hiển thị "Tạo hợp đồng", "Tạo khách hàng" và "Phân công người duyệt". Tiếp tục bước 8.

### A3 — Nhân viên Khai thác (tại bước 6–7)

Vai trò OperationsStaff (`demo.operations`), phạm vi là toàn bộ khu vực khai thác. Hồ sơ chờ xử lý gồm khu vực thiếu thông tin (diện tích hoặc sức chứa chưa có), nút "Cập nhật" (UC-ARE-04). Thẻ chỉ số: Tổng khu vực, Đang hoạt động, Tạm ngưng, Thiếu thông tin. Hệ thống hiển thị bảng "Khu vực cập nhật gần đây" (5 khu vực: mã, tên, cấp, khu vực cha, trạng thái; nút "Xem", UC-ARE-13), sơ đồ phân cấp mặt bằng tối đa 3 cấp Cảng → Bến/Bãi → Ô kèm số lượng từng cấp và truy cập nhanh: Tra cứu khu vực, Sơ đồ phân cấp, Tạo khu vực. Tiếp tục bước 8.

### A4 — Trưởng phòng Khai thác (tại bước 6–7)

Vai trò OperationsManager (`demo.operations.manager`). Hệ thống hiển thị như A3, thêm phần của quyền quản lý khu vực: hồ sơ chờ xử lý có thêm khu vực đang hoạt động chưa có nhân sự phụ trách; khối "Khu vực tạm ngưng" liệt kê khu vực Tạm ngưng kèm lý do, người và thời điểm chuyển; truy cập nhanh có thêm Đổi khu vực cha (UC-ARE-02) và Phân công nhân sự khu vực. Tiếp tục bước 8.

### A5 — Nhân viên Kế toán (tại bước 6–7)

Vai trò Accountant (`demo.accountant`, `demo.accountant.reviewer`), chưa được cấp quyền nghiệp vụ. Khối hồ sơ chờ xử lý hiển thị "Bạn không có hồ sơ chờ xử lý"; không có thẻ chỉ số. Hệ thống hiển thị thẻ "Chưa có chức năng nghiệp vụ được cấp" kèm nút "Liên hệ Quản trị hệ thống", và thẻ "Thông tin tài khoản" (họ tên, tên đăng nhập, email công ty, phòng ban, vai trò, thời điểm đổi mật khẩu gần nhất) kèm nút "Đổi mật khẩu" (UC-CHUNG-04). Tiếp tục bước 8.

### A6 — Nhân viên Pháp chế (tại bước 6–7)

Vai trò LegalStaff (`demo.legal`), phạm vi là hợp đồng có bước "Rà soát pháp lý" được giao cho người dùng. Hồ sơ chờ xử lý gồm các bước Rà soát pháp lý được giao cho người dùng, ở tình trạng Chờ tiếp nhận hoặc Đang rà soát (SYS-CTR-08). Thẻ chỉ số: Chờ tiếp nhận, Đang rà soát, Đã rà soát trong tháng, Yêu cầu chỉnh sửa hoặc từ chối trong tháng. Hệ thống hiển thị bảng "Hợp đồng chờ rà soát pháp lý" (mã, tên, khách hàng, giá trị, thời điểm giao, số ngày đã chờ; nút "Tiếp nhận" hoặc "Rà soát"), 5 kết luận pháp lý gần nhất của người dùng và truy cập nhanh: Chờ rà soát pháp lý, Đã rà soát, Danh sách hợp đồng, Theo dõi tiến độ. Tiếp tục bước 8.

### A7 — Trưởng phòng Pháp chế (tại bước 6–7)

Vai trò LegalManager (`demo.legal.manager`). Hệ thống hiển thị như A6, thêm phần phân công người duyệt (SYS-CTR-10): hồ sơ chờ xử lý có thêm hồ sơ đến bước Rà soát pháp lý ở tình trạng Chờ phân công; thẻ chỉ số có thêm "Chờ phân công" ở vị trí đầu; khối "Hồ sơ chờ phân công" (mã, tên, khách hàng, thời điểm Trưởng phòng Kinh doanh chấp thuận; nút "Phân công" và "Tự nhận"); khối "Khối lượng rà soát theo người" gồm từng nhân viên Pháp chế đang hoạt động kèm số hồ sơ Chờ tiếp nhận và Đang rà soát; thanh bên và truy cập nhanh có thêm "Phân công người duyệt". Tiếp tục bước 8.

### A8 — Thành viên Ban Giám đốc (tại bước 6–7)

Vai trò BoardMember (`demo.board`), phạm vi là hợp đồng có bước "Phê duyệt" được giao cho người dùng. Hồ sơ chờ xử lý gồm các bước Phê duyệt được giao cho người dùng, ở tình trạng Chờ tiếp nhận hoặc Đang rà soát (SYS-CTR-09). Thẻ chỉ số: Chờ tiếp nhận, Đang phê duyệt, Đã phê duyệt trong tháng, Yêu cầu chỉnh sửa hoặc từ chối trong tháng. Hệ thống hiển thị bảng "Hợp đồng chờ phê duyệt" (mã, tên, khách hàng, giá trị, kết luận pháp lý tóm tắt, thời điểm giao; nút "Tiếp nhận" hoặc "Phê duyệt"), 5 kết quả phê duyệt gần nhất của người dùng, tiến độ của hồ sơ đang phê duyệt được giao sớm nhất và truy cập nhanh: Hồ sơ chờ phê duyệt, Lịch sử phê duyệt, Danh sách hợp đồng, Theo dõi tiến độ. Tiếp tục bước 8.

### A9 — Tổng Giám đốc (tại bước 6–7)

Vai trò BoardChair (`demo.board.chair`). Hệ thống hiển thị như A8, thêm phần phân công bước Phê duyệt (SYS-CTR-10): hồ sơ chờ xử lý có thêm hồ sơ đến bước Phê duyệt ở tình trạng Chờ phân công; thẻ chỉ số có thêm "Chờ phân công" ở vị trí đầu; khối "Hồ sơ chờ phân công" (mã, tên, khách hàng, giá trị, thời điểm Pháp chế chấp thuận; nút "Phân công" và "Tự nhận"); khối "Khối lượng phê duyệt theo người" gồm từng thành viên Ban Giám đốc đang hoạt động kèm số hồ sơ Chờ tiếp nhận và Đang phê duyệt; khối tổng quan số hợp đồng toàn công ty theo trạng thái; thanh bên và truy cập nhanh có thêm "Phân công người duyệt". Tiếp tục bước 8.

### A10 — Quản trị hệ thống (tại bước 6–7)

Vai trò SystemAdmin (`demo.admin`), phạm vi là tài khoản, phòng ban, vai trò, quy trình, danh mục và nhật ký; không hiển thị dữ liệu hợp đồng, khách hàng. Hồ sơ chờ xử lý gồm tài khoản Tạm khóa, phòng ban chưa có trưởng phòng (khiến hồ sơ không trình hoặc phân công được) và thông báo gửi lỗi. Thẻ chỉ số: Tài khoản đang hoạt động, Tạm khóa, Vô hiệu hóa, Thông báo gửi lỗi. Hệ thống hiển thị bảng "Tài khoản người dùng" (5 tài khoản cập nhật gần nhất: họ tên, tên đăng nhập, phòng ban, vai trò, trạng thái), thẻ "Quy trình phê duyệt Hợp đồng" (3 bước Rà soát kinh doanh → Rà soát pháp lý → Phê duyệt kèm phòng phụ trách và trưởng phòng hiện tại), 5 dòng nhật ký mới nhất kèm nút "Xem nhật ký" (UC-CHUNG-06) và truy cập nhanh: Tài khoản người dùng, Vai trò và phân quyền, Nhật ký hệ thống, Danh mục dùng chung. Tiếp tục bước 8.

### A11 — Không có hồ sơ chờ xử lý (tại bước 6)

Hệ thống hiển thị "Bạn không có hồ sơ chờ xử lý" trong khối, các khối khác hiển thị bình thường. Tiếp tục bước 7.

### A12 — Bị chuyển về do không đủ quyền (tại bước 4)

Người dùng mở một trang không có quyền → hệ thống chuyển về trang làm việc, hiển thị cảnh báo "Bạn không có quyền truy cập trang đã yêu cầu" kèm tên trang, đặt trên khối "Hồ sơ chờ tôi xử lý", không hiện thông báo đăng nhập thành công. Tiếp tục bước 5.

### A13 — Mở từ thông báo (tại bước 8)

Người dùng chọn biểu tượng chuông và chọn một thông báo → hệ thống xử lý theo UC-CHUNG-05 từ bước 4.

## Luồng ngoại lệ

### E1 — Lỗi tải một khối (tại bước 6–7)

Khối lỗi hiển thị "Không tải được dữ liệu" kèm nút "Tải lại"; không hiển thị số 0 hoặc "Bạn không có hồ sơ chờ xử lý" thay cho lỗi. Các khối khác không bị ảnh hưởng.

### E2 — Phiên hết hạn (tại bước 6–9)

Hệ thống chuyển đến màn hình đăng nhập (UC-CHUNG-01); sau khi đăng nhập lại, mở lại trang làm việc.

### E3 — Hồ sơ đã được người khác xử lý (tại bước 9)

Bước đã hoàn thành, lượt duyệt đã kết thúc hoặc hồ sơ chờ phân công đã được phân công → hệ thống mở hồ sơ ở chế độ xem với trạng thái mới nhất, không cho thao tác trên bước cũ, và cập nhật lại khối tương ứng trên trang làm việc.

### E4 — Không còn quyền với hồ sơ (tại bước 9)

Hệ thống hiển thị "Bạn không có quyền truy cập nội dung này", không mở hồ sơ và ở lại trang làm việc.
