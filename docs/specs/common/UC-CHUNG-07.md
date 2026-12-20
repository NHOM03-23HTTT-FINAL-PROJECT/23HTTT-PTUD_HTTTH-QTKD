# UC-CHUNG-07 – Xem trang làm việc theo vai trò (dashboard theo role)

## Mô tả

Use case mô tả quá trình người dùng nội bộ xem trang làm việc (dashboard) ngay sau khi đăng nhập. Trang tổng hợp mọi loại hồ sơ và công việc thuộc vai trò của người dùng (hợp đồng, phụ lục, thỏa thuận hủy, biên bản chấm dứt, đề xuất gia hạn, bảng giá, bảng thanh toán, sản lượng, khu vực, khách hàng), cho biết hồ sơ nào, ở trạng thái nào, đang chờ ai, có cần phân công không và việc nào nên làm trước, để người dùng mở đúng hồ sơ cần làm. Mỗi tài khoản có một vai trò (ADR 0001); trang chỉ hiển thị dữ liệu trong phạm vi quyền của vai trò đó và không làm thay đổi dữ liệu nghiệp vụ.

## Tác nhân

Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Nhân viên/Trưởng phòng Pháp chế, Thành viên Ban Giám đốc, Tổng Giám đốc, Quản trị hệ thống

## Độ ưu tiên

Cao

## Kích hoạt

Người dùng đăng nhập thành công (UC-CHUNG-01), chọn logo hoặc "Bảng điều khiển" trên thanh điều hướng, hoặc bị chuyển về do không đủ quyền với trang đã yêu cầu.

## Tiền điều kiện

Người dùng đã đăng nhập (UC-CHUNG-01) và phiên còn hiệu lực. Tài khoản ở trạng thái "Đang hoạt động" và đã đổi mật khẩu tạm (nếu được yêu cầu).

## Hậu điều kiện

Thành công: Hệ thống hiển thị trang làm việc đúng vai trò, chỉ gồm dữ liệu trong phạm vi người dùng được phép xem. Mọi loại hồ sơ mà vai trò có thể phải xử lý đều xuất hiện trong khối "Hồ sơ chờ tôi xử lý" khi đang ở trạng thái cần người dùng hành động (xem mục A1–A10). Mỗi số đếm trên trang khớp với số dòng của danh sách mà nó mở tới. Việc ở dòng đầu tiên của khối "Hồ sơ chờ tôi xử lý" và thẻ "Việc nên làm đầu tiên" là cùng một việc, xác định theo quy tắc ưu tiên (mục Quy tắc chung). Dữ liệu nghiệp vụ, trạng thái hồ sơ, người được phân công và trạng thái đọc thông báo không thay đổi chỉ vì xem trang. Thất bại: Khối không tải được hiển thị thông báo lỗi riêng; các khối khác vẫn hiển thị.

## Dòng cơ bản

Người dùng đăng nhập thành công hoặc chọn "Bảng điều khiển". Hệ thống xác định vai trò, phòng ban và danh sách quyền của tài khoản từ phiên đăng nhập. Hệ thống chọn bố cục và màu phân hệ theo vai trò (Kinh doanh xanh dương, Khai thác cam, Kế toán xanh lá, Pháp chế tím, Ban Giám đốc chàm, Quản trị hệ thống xanh lơ), dựng thanh bên chỉ gồm các mục người dùng có quyền. Hệ thống hiển thị lời chào kèm họ tên, tên vai trò, phòng ban và ngày hiện tại; ngay sau đăng nhập hiện thông báo "Đăng nhập thành công" kèm thời điểm lần đăng nhập trước. Hệ thống hiển thị số thông báo chưa đọc trên biểu tượng chuông (UC-CHUNG-05). Hệ thống hiển thị hàng thẻ chỉ số KPI quan trọng của vai trò (A1–A10) trước tiên. Hệ thống hiển thị thẻ "Việc nên làm đầu tiên", khối "Hồ sơ chờ tôi xử lý", khối "Đang chờ người khác" và các khối riêng theo vai trò (A1–A10) với cấu trúc, nhóm và quy tắc ưu tiên ở mục Quy tắc chung; mỗi khối tải độc lập, khối người dùng không có quyền thì không hiển thị. Người dùng chọn một dòng hồ sơ, một chip loại hồ sơ, một thẻ chỉ số (mở danh sách đã lọc tương ứng) hoặc một liên kết truy cập nhanh. Hệ thống kiểm tra quyền và mở màn hình tương ứng. Kết thúc use case.

## Dòng thay thế

**A1 - Nhân viên Kinh doanh (tại bước 6-7)** Vai trò SalesStaff (demo.sales), phạm vi là khách hàng và hợp đồng do chính người dùng phụ trách.

Thẻ chỉ số: Hồ sơ cần xử lý (hợp đồng, phụ lục, bảng giá), Việc ưu tiên, Đang phê duyệt, HĐ sắp hết hạn (trong 30 ngày tới). Trang hiển thị bảng "Việc cần ưu tiên" (Hồ sơ, Việc cần làm, Thời hạn) thay cho thẻ "Việc nên làm đầu tiên".

Hệ thống hiển thị các biểu đồ phân bổ hồ sơ cần xử lý, việc đang chờ theo ngày phát sinh (7 ngày) và hợp đồng, phụ lục theo nhóm Dự thảo, Cần sửa, Đang duyệt; khối Bảng giá (Cần xử lý, Đang duyệt, "Lập bảng giá"); khối khu vực tạm ngưng và danh sách hồ sơ cần xử lý, đang chờ người khác. Tiếp tục bước 8.

**A2 - Trưởng phòng Kinh doanh (tại bước 6-7)** Vai trò SalesManager (demo.sales.manager), phạm vi là hợp đồng và khách hàng của phòng mình quản lý (SYS-CTR-02).

Hồ sơ chờ xử lý gồm các bước "Rà soát kinh doanh" được giao tự động cho người dùng khi nhân viên trình (SYS-CTR-07) và các bảng giá chờ Trưởng phòng duyệt. Thẻ chỉ số: HĐ/PL chờ tiếp nhận, HĐ/PL đang rà soát, Bảng giá chờ duyệt, HĐ/PL ở Pháp chế, BGĐ, Hợp đồng sắp hết hạn, Khách hàng tạm ngưng.

Hệ thống hiển thị bảng "Hợp đồng của phòng theo trạng thái", "Đề xuất gia hạn chờ quyết định", 5 quyết định tạm ngưng hoặc kích hoạt lại khách hàng gần nhất kèm lý do (SYS-CUS-03, SYS-CUS-04), khu vực tạm ngưng, "Khách hàng tạm ngưng chờ xem xét" và hai nút "Danh sách hợp đồng", "Theo dõi tiến độ". Không hiển thị "Tạo hợp đồng", "Tạo khách hàng" và "Phân công người duyệt". Tiếp tục bước 8.

**A3 - Nhân viên Khai thác (tại bước 6-7)** Vai trò OperationsStaff (demo.operations), phạm vi là các khu vực được phân công cho người dùng.

Thẻ chỉ số: Kỳ sản lượng chưa khóa, Kỳ cần hoàn thiện, Kỳ chờ xem xét, Khu vực của tôi, Khu vực thiếu thông tin, Khu vực tạm ngưng.

Hệ thống hiển thị bảng "Khu vực cập nhật gần đây" (5 khu vực), "Sản lượng theo kỳ", sơ đồ phân cấp mặt bằng tối đa 3 cấp Cảng → Bến/Bãi → Ô kèm số lượng từng cấp và hai nút "Sản lượng theo khu vực", "+ Ghi nhận sản lượng". Tiếp tục bước 8.

**A4 - Trưởng phòng Khai thác (tại bước 6-7)** Vai trò OperationsManager (demo.operations.manager).

Thẻ chỉ số: Khu vực chờ phân công, Khu vực sắp hết phân công (30 ngày tới), Kỳ chờ khóa, Kỳ chờ hoàn thiện, Khu vực tạm ngưng. Hệ thống hiển thị khối "Khu vực tạm ngưng" (lý do, người và thời điểm chuyển), khối "Khối lượng việc theo nhân viên" và hai nút "Phân công nhân sự", "+ Tạo khu vực". Tiếp tục bước 8.

**A5 - Nhân viên Kế toán (tại bước 6-7)** Vai trò Accountant.

Hệ thống hiển thị thẻ chỉ số Cảnh báo giá, Chờ lập bảng, Cần sửa, Chờ gửi ký, Chờ phát hành; bảng thanh toán gần đây và tiến độ duyệt, ký. Tiếp tục bước 8.

**A6 - Nhân viên Pháp chế (tại bước 6-7)** Vai trò LegalStaff (demo.legal), phạm vi là hợp đồng có bước "Rà soát pháp lý" được giao cho người dùng.

Hồ sơ chờ xử lý gồm các bước Rà soát pháp lý được giao cho người dùng, ở tình trạng Chờ tiếp nhận hoặc Đang rà soát (SYS-CTR-08). Thẻ chỉ số: Hồ sơ chờ tiếp nhận, Hồ sơ đang rà soát, Đã kết luận trong tháng, Đạt, chuyển Ban Giám đốc, Đang yêu cầu sửa hoặc bị từ chối.

Hệ thống hiển thị bảng "Hợp đồng chờ rà soát pháp lý" (mã, tên, khách hàng, giá trị, thời điểm giao, số ngày đã chờ; nút "Tiếp nhận" hoặc "Rà soát"), 5 kết luận pháp lý gần nhất của người dùng và hai nút "Đã rà soát", "Chờ rà soát pháp lý". Tiếp tục bước 8.

**A7 - Trưởng phòng Pháp chế (tại bước 6-7)** Vai trò LegalManager (demo.legal.manager).

Hệ thống hiển thị như A6, thêm phần phân công người duyệt (SYS-CTR-10): hồ sơ chờ xử lý có thêm hồ sơ đến bước Rà soát pháp lý ở tình trạng Chờ phân công; thẻ chỉ số có thêm "Hồ sơ chờ phân công" ở vị trí đầu; khối "Hồ sơ chờ phân công" (mã, tên, khách hàng, thời điểm Trưởng phòng Kinh doanh chấp thuận; nút "Phân công" và "Tự nhận"); khối "Khối lượng rà soát theo người" gồm từng nhân viên Pháp chế đang hoạt động kèm số hồ sơ Chờ tiếp nhận và Đang rà soát; nút "Đã rà soát" được thay bằng "Phân công người duyệt". Tiếp tục bước 8.

**A8 - Thành viên Ban Giám đốc (tại bước 6-7)** Vai trò BoardMember (demo.board), phạm vi là hợp đồng có bước "Phê duyệt" được giao cho người dùng.

Hồ sơ chờ xử lý gồm các hợp đồng, phụ lục được giao phê duyệt (SYS-CTR-09), hồ sơ chờ ký và bảng giá chờ duyệt. Thẻ chỉ số: HĐ/PL đang phê duyệt, Bảng giá chờ duyệt, HĐ/PL chờ tôi ký, Đã phê duyệt trong tháng, Đang yêu cầu sửa hoặc bị từ chối.

Hệ thống hiển thị bảng "Hợp đồng chờ phê duyệt" (mã, tên, khách hàng, giá trị, kết luận pháp lý tóm tắt, thời điểm giao), 5 kết quả phê duyệt gần nhất của người dùng và tiến độ của hồ sơ đang phê duyệt. Tiếp tục bước 8.

**A9 - Tổng Giám đốc (tại bước 6-7)** Vai trò BoardChair (demo.board.chair).

Trang có các thẻ chỉ số của A8 trừ "Đang yêu cầu sửa hoặc bị từ chối", danh sách hồ sơ cần xử lý và bảng "Tổng quan toàn công ty" (Chỉ tiêu, Số lượng, Chi tiết: hợp đồng theo trạng thái và hồ sơ cần quyết định), thay cho bảng hợp đồng chờ phê duyệt, kết quả gần nhất và tiến độ của A8. Phân công bước Phê duyệt thực hiện theo SYS-CTR-10. Tiếp tục bước 8.

**A10 - Quản trị hệ thống (tại bước 6-7)** Vai trò SystemAdmin (demo.admin), phạm vi là tài khoản, phòng ban, vai trò, quy trình, danh mục và nhật ký; không hiển thị dữ liệu hợp đồng, khách hàng.

Hồ sơ chờ xử lý gồm tài khoản Tạm khóa, phòng ban chưa có trưởng phòng (khiến hồ sơ không trình hoặc phân công được) và thông báo gửi lỗi. Thẻ chỉ số: Thông báo gửi lỗi, Phòng chưa có trưởng phòng, Đang tạm khóa, Đang hoạt động, Vô hiệu hóa. Hệ thống hiển thị bảng "Tài khoản người dùng" (5 tài khoản đầu danh sách: họ tên, tên đăng nhập, phòng ban, vai trò, trạng thái), thẻ "Quy trình phê duyệt Hợp đồng" (3 bước Rà soát kinh doanh → Rà soát pháp lý → Phê duyệt kèm phòng phụ trách và trưởng phòng hiện tại), thẻ quy trình phê duyệt Bảng giá và Bảng thanh toán, 5 dòng nhật ký mới nhất (UC-CHUNG-06) và truy cập nhanh: Tài khoản người dùng, Vai trò và phân quyền, Nhật ký hệ thống, Danh mục dùng chung. Tiếp tục bước 8.

**A11 - Không có hồ sơ chờ xử lý (tại bước 6)** Hệ thống hiển thị "Bạn không có hồ sơ chờ xử lý" trong khối, các khối khác hiển thị bình thường. Tiếp tục bước 7.

**A12 - Bị chuyển về do không đủ quyền (tại bước 4)** Người dùng mở một trang không có quyền → hệ thống chuyển về trang làm việc, hiển thị cảnh báo "Bạn không có quyền truy cập trang đã yêu cầu" kèm tên trang, đặt trên khối "Hồ sơ chờ tôi xử lý", không hiện thông báo đăng nhập thành công. Tiếp tục bước 5.

**A13 - Mở từ thông báo (tại bước 8)** Người dùng chọn biểu tượng chuông và chọn một thông báo → hệ thống xử lý theo UC-CHUNG-05 từ bước 4.

## Dòng ngoại lệ

**E1 - Lỗi tải một khối (tại bước 6-7)** Khối lỗi hiển thị "Không tải được dữ liệu" kèm nút "Tải lại"; không hiển thị số 0 hoặc "Bạn không có hồ sơ chờ xử lý" thay cho lỗi. Các khối khác không bị ảnh hưởng.

**E2 - Phiên hết hạn (tại bước 6-9)** Hệ thống chuyển đến màn hình đăng nhập (UC-CHUNG-01); sau khi đăng nhập lại, mở lại trang làm việc.

**E3 - Hồ sơ đã được người khác xử lý (tại bước 9)** Bước đã hoàn thành, lượt duyệt đã kết thúc hoặc hồ sơ chờ phân công đã được phân công → hệ thống mở hồ sơ ở chế độ xem với trạng thái mới nhất, không cho thao tác trên bước cũ, và cập nhật lại khối tương ứng trên trang làm việc.

**E4 - Không còn quyền với hồ sơ (tại bước 9)** Hệ thống hiển thị "Bạn không có quyền truy cập nội dung này", không mở hồ sơ và ở lại trang làm việc.
