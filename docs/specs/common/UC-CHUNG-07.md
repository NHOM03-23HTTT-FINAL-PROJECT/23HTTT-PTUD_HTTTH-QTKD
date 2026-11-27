# UC-CHUNG-07 — Xem trang làm việc theo vai trò

| Mục | Nội dung |
|---|---|
| Tên UC | Xem trang làm việc theo vai trò |
| Use case ID | UC-CHUNG-07 |
| Mô tả | Use case mô tả quá trình người dùng nội bộ xem trang làm việc (dashboard) ngay sau khi đăng nhập. Trang tổng hợp mọi loại hồ sơ và công việc thuộc vai trò của người dùng (hợp đồng, phụ lục, thỏa thuận hủy, biên bản chấm dứt, đề xuất gia hạn, bảng giá, bảng thanh toán, sản lượng, khu vực, khách hàng), cho biết hồ sơ nào, ở trạng thái nào, đang chờ ai, có cần phân công không và việc nào nên làm trước, để người dùng mở đúng hồ sơ cần làm. Mỗi tài khoản có một vai trò (ADR 0001); trang chỉ hiển thị dữ liệu trong phạm vi quyền của vai trò đó và không làm thay đổi dữ liệu nghiệp vụ. |
| Actor | Nhân viên/Trưởng phòng Kinh doanh, Nhân viên/Trưởng phòng Khai thác, Nhân viên Kế toán, Nhân viên/Trưởng phòng Pháp chế, Thành viên Ban Giám đốc, Tổng Giám đốc, Quản trị hệ thống |
| Độ ưu tiên | Cao |
| Trigger | Người dùng đăng nhập thành công (UC-CHUNG-01), chọn logo hoặc "Bảng điều khiển" trên thanh điều hướng, hoặc bị chuyển về do không đủ quyền với trang đã yêu cầu. |

## Tiền điều kiện

1. Người dùng đã đăng nhập (UC-CHUNG-01) và phiên còn hiệu lực.
2. Tài khoản ở trạng thái "Đang hoạt động" và đã đổi mật khẩu tạm (nếu được yêu cầu).

## Hậu điều kiện

Thành công:

- Hệ thống hiển thị trang làm việc đúng vai trò, chỉ gồm dữ liệu trong phạm vi người dùng được phép xem.
- Mọi loại hồ sơ mà vai trò có thể phải xử lý đều xuất hiện trong khối "Hồ sơ chờ tôi xử lý" khi đang ở trạng thái cần người dùng hành động (xem mục A1–A10).
- Mỗi số đếm trên trang khớp với số dòng của danh sách mà nó mở tới.
- Việc ở dòng đầu tiên của khối "Hồ sơ chờ tôi xử lý" và thẻ "Việc nên làm đầu tiên" là cùng một việc, xác định theo quy tắc ưu tiên (mục Quy tắc chung).
- Dữ liệu nghiệp vụ, trạng thái hồ sơ, người được phân công và trạng thái đọc thông báo không thay đổi chỉ vì xem trang.

Thất bại:

- Khối không tải được hiển thị thông báo lỗi riêng; các khối khác vẫn hiển thị.

## Quy tắc chung của khối việc

Áp dụng cho mọi vai trò; các mục A1–A10 chỉ nêu loại hồ sơ, trạng thái và việc cần làm riêng của từng vai trò.

**Cấu trúc một dòng hồ sơ**

| Cột | Nội dung |
|---|---|
| Loại hồ sơ | Hợp đồng, Phụ lục, Thỏa thuận hủy, Biên bản chấm dứt, Đề xuất gia hạn, Đề nghị hủy hồ sơ, Bảng giá, Bảng thanh toán, Yêu cầu chỉnh sửa bảng thanh toán, Kỳ sản lượng, Đề nghị mở khóa kỳ, Khu vực, Khách hàng |
| Mã và tên | Mã, tên hồ sơ, khách hàng hoặc khu vực liên quan |
| Trạng thái | Nhãn trạng thái của hồ sơ (ví dụ Nháp, Đã trình, Yêu cầu chỉnh sửa, Đã duyệt, Đã tính tiền) |
| Bước và tình trạng bước | Bước đang xử lý (Rà soát kinh doanh, Rà soát pháp lý, Phê duyệt, Ký) kèm tình trạng Chờ phân công, Chờ tiếp nhận, Đang rà soát |
| Phân công | Giao cho tôi, Tự nhận, Giao cho <họ tên>, Chờ phân công, Tự động (Trưởng phòng Kinh doanh), hoặc "—" khi loại việc không cần phân công |
| Việc cần làm | Câu mô tả hành động tiếp theo, ví dụ "Phân công người rà soát pháp lý", "Trình duyệt", "Gửi bảng giá cho Phòng Kế toán", "Xác nhận sản lượng" |
| Chờ từ | Thời điểm hồ sơ đến người dùng kèm số ngày đã chờ; làm nổi bật khi vượt ngưỡng công ty cấu hình |
| Nút | Nút thao tác đúng với việc cần làm (Phân công, Tự nhận, Tiếp nhận, Rà soát, Phê duyệt, Chỉnh sửa, Trình duyệt, Xem...) |

**Hai nhóm việc**

- "Cần tôi xử lý": người dùng là người phải hành động (được giao, hoặc là người phân công, hoặc là người phụ trách hồ sơ bị trả về). Nhóm này được đếm trong "Hồ sơ chờ tôi xử lý".
- "Đang chờ người khác": hồ sơ do người dùng phụ trách hoặc đã trình đang ở bước của người khác. Mỗi dòng nêu bước hiện tại, người đang xử lý, số ngày đã chờ và nút "Xem tiến độ". Nhóm này không tính vào số hồ sơ chờ tôi xử lý.

**Quy tắc ưu tiên (thứ tự hiển thị, cũ nhất trước trong cùng bậc)**

1. Quá hạn hoặc sắp đến hạn theo ngưỡng công ty cấu hình: hợp đồng hoặc bảng giá sắp hết hạn, bảng giá Đã duyệt đã đến ngày bắt đầu mà chưa gửi đủ cho khách hàng và Phòng Kế toán, ngày hủy hoặc chấm dứt sắp tới, phân công khu vực sắp hết hiệu lực.
2. Chờ phân công mà người dùng là người phân công (chặn cả quy trình của hồ sơ).
3. Được giao cho tôi ở tình trạng Chờ tiếp nhận hoặc Đang xử lý.
4. Bị trả về cho tôi: Yêu cầu chỉnh sửa, Bị từ chối cần đóng hoặc lập lại, Revision.
5. Việc chủ động: hồ sơ Nháp chưa trình, dữ liệu còn thiếu thông tin, gợi ý theo dõi.

**Thứ tự bố cục từ trên xuống**

1. Cảnh báo hệ thống (nếu có, ví dụ bị chuyển về do không đủ quyền).
2. Hàng thẻ chỉ số KPI.
3. Thẻ "Việc nên làm đầu tiên".
4. Khối "Hồ sơ chờ tôi xử lý", rồi "Đang chờ người khác".
5. Các khối riêng của vai trò và truy cập nhanh.

**Hàng thẻ chỉ số KPI**

Hiển thị tối đa 5 thẻ quan trọng nhất của vai trò (danh sách ở A1–A10), mỗi thẻ gồm số đếm, nhãn và dấu hiệu cảnh báo khi có hồ sơ quá hạn hoặc sắp đến hạn. Thẻ cần hành động (Chờ phân công, Chờ tiếp nhận, Cần chỉnh sửa, Sắp hết hạn) xếp trước thẻ thống kê (Đã phê duyệt trong tháng, Tổng số). Chọn thẻ mở danh sách đã lọc đúng số đếm; thẻ số 0 vẫn hiển thị nhưng không cảnh báo. Các thẻ còn lại của vai trò nằm ở khối riêng bên dưới.

**Thẻ "Việc nên làm đầu tiên"**

Đặt ngay dưới hàng thẻ KPI, hiển thị đúng một việc có ưu tiên cao nhất kèm loại hồ sơ, trạng thái, việc cần làm, phân công và nút mở. Khi không có việc, hiển thị "Bạn không có hồ sơ chờ xử lý".

**Bộ lọc theo loại hồ sơ**

Phía trên khối có các chip loại hồ sơ kèm số lượng (ví dụ Hợp đồng 3, Bảng giá 2, Bảng thanh toán 4); chọn chip lọc danh sách theo loại hồ sơ. Chỉ hiển thị chip của loại hồ sơ vai trò được xử lý.

**Giới hạn hiển thị**

Mỗi nhóm hiển thị tối đa 8 dòng kèm "Xem tất cả" mở danh sách đầy đủ đã lọc đúng điều kiện. Việc chờ duyệt chỉ tính bước người dùng là người được giao.

**Phân công**

Người dùng chỉ thấy cột và nút Phân công ở loại hồ sơ mà vai trò của mình có quyền phân công (Trưởng phòng Pháp chế, Tổng Giám đốc, Trưởng phòng Khai thác). Hồ sơ chưa phân công hiển thị nhãn "Chờ phân công" màu cảnh báo.

## Luồng cơ bản

1. Người dùng đăng nhập thành công hoặc chọn "Bảng điều khiển".
2. Hệ thống xác định vai trò, phòng ban và danh sách quyền của tài khoản từ phiên đăng nhập.
3. Hệ thống chọn bố cục và màu phân hệ theo vai trò (Kinh doanh xanh dương, Khai thác cam, Kế toán xanh lá, Pháp chế tím, Ban Giám đốc chàm, Quản trị hệ thống xanh lơ), dựng thanh bên chỉ gồm các mục người dùng có quyền.
4. Hệ thống hiển thị lời chào kèm họ tên, tên vai trò, phòng ban và ngày hiện tại; ngay sau đăng nhập hiện thông báo "Đăng nhập thành công" kèm thời điểm lần đăng nhập trước.
5. Hệ thống hiển thị số thông báo chưa đọc trên biểu tượng chuông (UC-CHUNG-05).
6. Hệ thống hiển thị hàng thẻ chỉ số KPI quan trọng của vai trò (A1–A10) trước tiên.
7. Hệ thống hiển thị thẻ "Việc nên làm đầu tiên", khối "Hồ sơ chờ tôi xử lý", khối "Đang chờ người khác" và các khối riêng theo vai trò (A1–A10) với cấu trúc, nhóm và quy tắc ưu tiên ở mục Quy tắc chung; mỗi khối tải độc lập, khối người dùng không có quyền thì không hiển thị.
8. Người dùng chọn một dòng hồ sơ, một chip loại hồ sơ, một thẻ chỉ số (mở danh sách đã lọc tương ứng) hoặc một liên kết truy cập nhanh.
9. Hệ thống kiểm tra quyền và mở màn hình tương ứng.
10. Kết thúc use case.

## Luồng thay thế

### A1 — Nhân viên Kinh doanh (tại bước 6–7)

Vai trò SalesStaff (`demo.sales`), phạm vi là khách hàng, hợp đồng, phụ lục và bảng giá do chính người dùng phụ trách. Không có phân công.

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái hiển thị | Việc cần làm | Nút |
|---|---|---|---|
| Hợp đồng, Phụ lục | Nháp | Hoàn thiện và trình duyệt | Chỉnh sửa, Trình duyệt |
| Hợp đồng, Phụ lục | Yêu cầu chỉnh sửa | Xem yêu cầu của cấp duyệt, sửa và trình lại từ Trưởng phòng Kinh doanh | Chỉnh sửa, Trình duyệt |
| Hợp đồng, Phụ lục | Bị từ chối | Xem lý do, hủy hồ sơ hoặc lập hồ sơ mới | Xem |
| Hợp đồng, Phụ lục | Đã duyệt | Ghi nhận ký kết của doanh nghiệp và khách hàng | Cập nhật ký kết |
| Hợp đồng | Có hiệu lực, sắp hết hạn | Liên hệ khách hàng, đề xuất gia hạn hoặc ghi nhận không gia hạn | Đề xuất gia hạn |
| Hợp đồng | Có hiệu lực, khu vực bị tạm ngưng | Trao đổi khách hàng, lập phụ lục chuyển địa điểm nếu cần | Lập phụ lục |
| Đề xuất gia hạn | Trưởng phòng đã chấp thuận | Lập phụ lục gia hạn | Lập phụ lục |
| Đề nghị hủy hồ sơ, Thỏa thuận hủy, Biên bản chấm dứt | Nháp, Yêu cầu chỉnh sửa, Pháp chế ghi "chưa có điều khoản" | Hoàn thiện văn bản, đàm phán với khách hàng, trình duyệt lại | Chỉnh sửa, Trình duyệt |
| Thỏa thuận hủy, Biên bản chấm dứt | Đã duyệt | Gửi hai bên ký và theo dõi tình trạng ký | Cập nhật ký kết |
| Bảng giá | Dự thảo chưa gửi khách hàng | Gửi khách hàng và ghi nhận phản hồi | Gửi khách hàng |
| Bảng giá | Dự thảo, khách hàng đã đồng ý | Trình duyệt | Trình duyệt |
| Bảng giá | Yêu cầu chỉnh sửa, Bị từ chối | Xem lý do, sửa và gửi lại khách hàng hoặc hủy để đóng hồ sơ | Chỉnh sửa, Hủy |
| Bảng giá | Đã duyệt, chưa gửi đủ cho khách hàng và Phòng Kế toán | Gửi chính thức cho bên còn thiếu để bảng giá được áp dụng | Gửi chính thức |
| Bảng giá | Đang áp dụng, sắp hết hạn | Ghi nhận phản hồi khách hàng, lập bảng giá kỳ tiếp theo hoặc ghi nhận không tiếp tục | Lập bảng giá kế tiếp |
| Bảng giá | Đang áp dụng, phụ lục đổi đơn giá đã có hiệu lực | Tạo phiên bản mới của bảng giá | Tạo phiên bản mới |
| Bảng giá | Hết hiệu lực, hợp đồng còn hiệu lực chưa có bảng giá kế tiếp | Lập bảng giá mới để Phòng Kế toán tính phí | Lập bảng giá |

**Đang chờ người khác**: hợp đồng, phụ lục, bảng giá, thỏa thuận hủy, biên bản chấm dứt đã trình đang ở Đã trình hoặc Đang rà soát (bước hiện tại, người đang xử lý, số ngày đã chờ; nút "Xem tiến độ", và "Rút hồ sơ" khi Trưởng phòng Kinh doanh chưa rà soát); bảng giá đã gửi khách hàng chờ phản hồi; đề nghị hủy chờ Trưởng phòng Kinh doanh quyết định.

**Thẻ chỉ số**: Hợp đồng và phụ lục (Nháp, Đang duyệt, Yêu cầu chỉnh sửa, Đã duyệt); Bảng giá (Dự thảo, Chờ duyệt, Cần chỉnh sửa, Đã duyệt chưa gửi, Sắp hết hạn); Hợp đồng sắp hết hạn.

**Khối riêng**: bảng "Hợp đồng của tôi" (5 hợp đồng cập nhật gần nhất: mã, tên, khách hàng, giá trị, trạng thái; nút "Chỉnh sửa", "Trình duyệt" hoặc "Xem" theo trạng thái), tiến độ phê duyệt của hồ sơ đang duyệt gần nhất (SYS-CTR-11).

**Truy cập nhanh**: Tạo khách hàng, Tạo hợp đồng, Lập bảng giá, Danh sách khách hàng, Hợp đồng sắp hết hạn, Tra cứu khu vực. Tiếp tục bước 8.

### A2 — Trưởng phòng Kinh doanh (tại bước 6–7)

Vai trò SalesManager (`demo.sales.manager`), phạm vi là hợp đồng, phụ lục, bảng giá và khách hàng của phòng mình quản lý (SYS-CTR-02). Bước Rà soát kinh doanh được giao tự động cho người dùng khi nhân viên trình (SYS-CTR-07), cột Phân công hiển thị "Tự động" và không có nút Phân công.

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái và tình trạng bước | Việc cần làm | Nút |
|---|---|---|---|
| Hợp đồng, Phụ lục | Đã trình, Chờ tiếp nhận | Tiếp nhận để rà soát | Tiếp nhận |
| Hợp đồng, Phụ lục | Đang rà soát | Duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do | Rà soát |
| Thỏa thuận hủy, Biên bản chấm dứt | Chờ tiếp nhận, Đang rà soát | Rà soát nội dung trước khi chuyển Pháp chế | Tiếp nhận, Rà soát |
| Bảng giá | Chờ duyệt, bước Trưởng phòng Kinh doanh | Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến | Phê duyệt |
| Đề nghị hủy hồ sơ chưa ký | Chờ quyết định | Chấp thuận hoặc không chấp thuận kèm lý do; hồ sơ đã được Ban Giám đốc duyệt thì chuyển tiếp Ban Giám đốc | Xem xét |
| Yêu cầu rút hồ sơ | Chờ xác nhận | Ghi nhận việc rút và hoàn trả hồ sơ về Nháp | Xác nhận rút |
| Đề xuất gia hạn | Chờ quyết định | Chấp thuận, yêu cầu thanh toán trước hoặc không gia hạn | Xem xét |
| Hợp đồng, Bảng giá của phòng | Sắp hết hạn, chưa có xử lý kế tiếp | Theo dõi và nhắc nhân viên phụ trách | Xem |

**Đang chờ người khác**: hồ sơ của phòng đã qua bước Rà soát kinh doanh đang ở Rà soát pháp lý hoặc Phê duyệt (bước, người đang xử lý, số ngày chờ); hồ sơ Nháp hoặc Yêu cầu chỉnh sửa đang chờ nhân viên phòng hoàn thiện.

**Thẻ chỉ số**: Chờ tiếp nhận, Đang rà soát, Hồ sơ của phòng đang ở bước sau, Bảng giá chờ duyệt, Khách hàng tạm ngưng.

**Khối riêng**: số hợp đồng của phòng theo trạng thái; 5 quyết định tạm ngưng hoặc kích hoạt lại khách hàng gần nhất kèm lý do (SYS-CUS-03, SYS-CUS-04); bảng "Khách hàng tạm ngưng chờ xem xét kích hoạt lại".

**Truy cập nhanh**: Danh sách khách hàng, Danh sách hợp đồng, Bảng giá, Theo dõi tiến độ, Tra cứu khu vực. Không hiển thị "Tạo hợp đồng", "Tạo khách hàng" và "Phân công người duyệt". Tiếp tục bước 8.

### A3 — Nhân viên Khai thác (tại bước 6–7)

Vai trò OperationsStaff (`demo.operations`). Phạm vi sản lượng và khu vực là các khu vực người dùng được phân công theo thời gian hiệu lực; khu vực ngoài phân công chỉ xem. Việc của Khai thác tự đến đúng nhân viên được phân công tại khu vực nên không có nút Phân công.

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái hiển thị | Việc cần làm | Nút |
|---|---|---|---|
| Khu vực | Thiếu thông tin (diện tích hoặc sức chứa chưa có) | Cập nhật thông tin khu vực (UC-ARE-04) | Cập nhật |
| Kỳ sản lượng | Mở, chưa có dữ liệu hoặc còn dữ liệu khu vực chờ tiếp nhận | Ghi nhận và tiếp nhận sản lượng từ chứng từ vận hành và dữ liệu khu vực | Ghi nhận sản lượng |
| Kỳ sản lượng | Mở, còn bản ghi ngoại lệ, thiếu chứng từ hoặc sai lệch | Xử lý ngoại lệ, bổ sung chứng từ, điều chỉnh trước khi khóa kỳ | Xử lý |
| Kỳ sản lượng | Mở, đến cuối kỳ | Tổng hợp và trình Trưởng phòng Khai thác khóa kỳ | Tổng hợp |
| Kỳ sản lượng | Trưởng phòng yêu cầu hoàn thiện | Hoàn thiện theo lý do và trình lại | Hoàn thiện |
| Kỳ sản lượng | Đã mở khóa theo đề nghị được duyệt | Điều chỉnh bản ghi trong phạm vi được duyệt | Điều chỉnh |
| Bảng thanh toán | Đã tính tiền, chờ Khai thác xác nhận sản lượng | Đối chiếu sản lượng tính phí với dữ liệu vận hành, xác nhận hoặc ghi sai lệch | Xác nhận sản lượng |
| Bảng thanh toán | Đang chỉnh sửa do sửa sản lượng | Xác nhận lại sản lượng mới | Xác nhận lại |
| Hợp đồng | Có đề nghị hủy ngang hoặc chấm dứt, yêu cầu chốt | Chốt sản lượng hoặc chi phí chuẩn bị vận hành đến ngày hủy hoặc chấm dứt, kèm chứng từ | Chốt sản lượng |
| Khu vực | Hợp đồng đang hiệu lực tại khu vực bị tạm ngưng (thông báo) | Điều chỉnh kế hoạch vận hành | Xem |

**Đang chờ người khác**: kỳ sản lượng đã trình khóa chờ Trưởng phòng Khai thác; kỳ đã khóa chờ đề nghị mở khóa được Ban Giám đốc duyệt; sai lệch sản lượng đã chuyển Phòng Kế toán.

**Thẻ chỉ số**: Khu vực của tôi, Thiếu thông tin, Kỳ sản lượng đang mở, Chờ xác nhận sản lượng thanh toán, Yêu cầu chốt sản lượng.

**Khối riêng**: bảng "Khu vực cập nhật gần đây" (5 khu vực: mã, tên, cấp, khu vực cha, trạng thái; nút "Xem", UC-ARE-13); sơ đồ phân cấp mặt bằng tối đa 3 cấp Cảng → Bến/Bãi → Ô kèm số lượng từng cấp; bảng "Sản lượng theo kỳ" của khu vực được phân công (Mở, Đã đối soát, Đã khóa kỳ).

**Truy cập nhanh**: Ghi nhận sản lượng, Sản lượng theo khu vực, Tra cứu khu vực, Sơ đồ phân cấp, Tạo khu vực. Tiếp tục bước 8.

### A4 — Trưởng phòng Khai thác (tại bước 6–7)

Vai trò OperationsManager (`demo.operations.manager`). Hiển thị như A3 trên toàn bộ khu vực và nhân viên Khai thác của phòng, thêm quyền quản lý khu vực, khóa kỳ sản lượng và phân công nhân sự.

**Hồ sơ chờ tôi xử lý (thêm so với A3)**

| Loại hồ sơ | Trạng thái hiển thị | Phân công | Việc cần làm | Nút |
|---|---|---|---|---|
| Khu vực | Hoạt động, chưa có nhân sự phụ trách | Chờ phân công | Phân công nhân viên Khai thác vào khu vực | Phân công |
| Khu vực | Có phân công sắp hết hiệu lực (ToDate) | Giao cho <họ tên> | Gia hạn hoặc phân công người khác | Phân công |
| Kỳ sản lượng | Đã tổng hợp, chờ khóa kỳ | Nhân viên đã trình | Xem xét và khóa kỳ hoặc yêu cầu hoàn thiện kèm lý do | Khóa kỳ |
| Kỳ sản lượng | Đã khóa, phát hiện sai lệch | — | Lập đề nghị mở khóa kèm căn cứ, trình Ban Giám đốc | Lập đề nghị |
| Đề nghị mở khóa kỳ | Đã chấp thuận | — | Mở khóa trong phạm vi được duyệt, giao nhân viên điều chỉnh | Mở khóa |
| Kỳ sản lượng | Đã mở khóa, nhân viên đã điều chỉnh xong | Nhân viên điều chỉnh | Xác nhận khóa lại, tạo phiên bản sản lượng mới | Khóa lại |
| Khu vực | Tạm ngưng hoặc có quyết định đang chờ | — | Rà soát bảng giá, hợp đồng, kỳ sản lượng bị ảnh hưởng; quyết định cascade hoặc chặn với phân khu con | Xem |
| Hợp đồng | Yêu cầu chốt sản lượng khi hủy ngang hoặc chấm dứt chưa có người chốt | Chờ phân công | Giao nhân viên Khai thác phụ trách khu vực chốt | Phân công |

**Đang chờ người khác**: đề nghị mở khóa chờ Ban Giám đốc duyệt (bước, người được giao, số ngày chờ); kỳ sản lượng chờ nhân viên hoàn thiện.

**Thẻ chỉ số**: như A3 cộng Chờ khóa kỳ, Đề nghị mở khóa, Khu vực chưa có nhân sự, Khu vực tạm ngưng.

**Khối riêng**: như A3 cộng "Khu vực tạm ngưng" (khu vực Tạm ngưng kèm lý do, người và thời điểm chuyển); "Khối lượng việc theo nhân viên" gồm từng nhân viên Khai thác đang hoạt động kèm số khu vực phụ trách, số kỳ sản lượng đang mở, số bảng thanh toán chờ xác nhận sản lượng và số yêu cầu chốt chưa xong.

**Truy cập nhanh**: như A3, thêm Khóa kỳ sản lượng, Đề nghị mở khóa, Đổi khu vực cha (UC-ARE-02) và Phân công nhân sự khu vực. Tiếp tục bước 8.

### A5 — Nhân viên Kế toán (tại bước 6–7)

Vai trò Accountant (`demo.accountant`, `demo.accountant.reviewer`), phạm vi là bảng giá, sản lượng đã khóa và bảng thanh toán thuộc quyền được cấp. Tài khoản `demo.accountant.reviewer` là người được giao ở bước duyệt đầu của bảng thanh toán nên có thêm các dòng ở nhóm "Duyệt". Không có phân công của người dùng.

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái hiển thị | Việc cần làm | Nút |
|---|---|---|---|
| Kỳ sản lượng | Đã khóa, chưa lập bảng thanh toán cho hợp đồng Có hiệu lực | Tiếp nhận sản lượng đã khóa và lập bảng thanh toán | Lập bảng thanh toán |
| Kỳ sản lượng | Đã khóa, chưa có bảng giá Đang áp dụng phù hợp | Cảnh báo; báo Phòng Kinh doanh bổ sung bảng giá, chưa lập được phần dịch vụ này | Xem |
| Bảng thanh toán | Nháp hoặc Đã tính tiền | Kiểm tra, xác nhận kết quả tính tiền để chuyển Khai thác xác nhận sản lượng | Xác nhận tính tiền |
| Bảng thanh toán | Đã tính tiền, Khai thác đã xác nhận sản lượng | Đối soát đơn giá, gửi khách hàng và ghi nhận xác nhận | Đối soát |
| Bảng thanh toán | Đã đối soát | Trình duyệt | Trình duyệt |
| Bảng thanh toán | Yêu cầu sửa (Revision) hoặc phiên ký thất bại | Xem lý do và sửa, tính lại, trình lại | Chỉnh sửa |
| Bảng thanh toán | Bị từ chối | Hủy hoặc lập bảng mới nếu vẫn cần thu phí | Lập bảng mới |
| Bảng thanh toán | Đã duyệt | Thông báo khách hàng, kiểm tra người ký và gửi ký điện tử | Gửi ký |
| Bảng thanh toán | Đang ký (đã quá hạn dự kiến hoặc phiên ký thất bại) | Theo dõi phiên ký, nhận kết quả hoặc xử lý thất bại | Theo dõi ký |
| Bảng thanh toán | Ký hoàn tất | Kiểm tra chữ ký của các bên và phát hành | Phát hành |
| Bảng thanh toán | Đã duyệt, Đang ký, Ký hoàn tất, Phát hành, có sai sót | Lập yêu cầu chỉnh sửa hoặc đề nghị hủy | Lập yêu cầu |
| Yêu cầu chỉnh sửa bảng thanh toán | Ban Giám đốc đã duyệt | Hủy hoặc giữ bảng gốc và lập bảng thanh toán điều chỉnh | Lập bảng điều chỉnh |
| Bảng thanh toán | Lập theo bảng giá cũ, bảng giá mới có hiệu lực muộn | Xử lý phần chênh lệch | Xử lý chênh lệch |
| Kỳ sản lượng | Đã khóa lại sau mở khóa đặc biệt | Đối chiếu phiên bản trước và sau, xác định ảnh hưởng đến bảng thanh toán | Kiểm tra ảnh hưởng |
| Hợp đồng | Đề nghị hủy ngang hoặc chấm dứt cần xác nhận số tiền | Xác nhận chi phí hủy, thanh toán kỳ cuối, phạt, bồi thường | Xác nhận số tiền |
| Hợp đồng | Thỏa thuận hủy hoặc biên bản chấm dứt đã ký | Ghi nhận công nợ và theo dõi thanh toán | Ghi nhận công nợ |
| Khách hàng | Tạm ngưng, còn dịch vụ đã thực hiện chưa tính phí | Hoàn thiện hồ sơ tính phí, không cần kích hoạt lại khách hàng | Lập bảng thanh toán |
| Bảng thanh toán | Trình duyệt, bước Phòng Kế toán được giao cho tôi (chỉ `demo.accountant.reviewer`) | Duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến | Duyệt |
| Bảng giá | Đã duyệt, đến ngày áp dụng | Nhận thông báo bảng giá có hiệu lực hoặc bị thay thế để tính phí đúng giá | Xem |

**Đang chờ người khác**: bảng thanh toán chờ Khai thác xác nhận sản lượng, chờ khách hàng xác nhận số liệu, chờ người duyệt bước đầu hoặc Ban Giám đốc, đang ký chờ đại diện công ty hoặc khách hàng; yêu cầu chỉnh sửa hoặc đề nghị hủy chờ Ban Giám đốc.

**Thẻ chỉ số**: Chờ lập bảng, Đã tính tiền, Đã đối soát, Chờ duyệt, Đã duyệt chờ ký, Đang ký, Chờ phát hành, Cần sửa, Cảnh báo thiếu bảng giá.

**Khối riêng**: bảng "Bảng thanh toán gần đây" (mã, hợp đồng, kỳ tính phí, tổng tiền, trạng thái; tình trạng phê duyệt, ký và phát hành phân biệt rõ); tiến độ duyệt và ký của bảng đang xử lý gần nhất.

**Truy cập nhanh**: Lập bảng thanh toán, Bảng thanh toán, Tra cứu bảng giá, Sản lượng đã khóa, Tra cứu khách hàng.

Khi tài khoản chưa được cấp quyền nghiệp vụ nào, khối hồ sơ chờ xử lý hiển thị "Bạn không có hồ sơ chờ xử lý", không có thẻ chỉ số; hệ thống hiển thị thẻ "Chưa có chức năng nghiệp vụ được cấp" kèm nút "Liên hệ Quản trị hệ thống". Cả hai trường hợp đều hiển thị thẻ "Thông tin tài khoản" (họ tên, tên đăng nhập, email công ty, phòng ban, vai trò, thời điểm đổi mật khẩu gần nhất) kèm nút "Đổi mật khẩu" (UC-CHUNG-04). Tiếp tục bước 8.

### A6 — Nhân viên Pháp chế (tại bước 6–7)

Vai trò LegalStaff (`demo.legal`), phạm vi là hồ sơ có bước "Rà soát pháp lý" được giao cho người dùng (SYS-CTR-08). Bước chỉ hiển thị khi đã được Trưởng phòng Pháp chế phân công hoặc tự nhận; hồ sơ Chờ phân công không hiển thị ở nhóm "Cần tôi xử lý" mà ở "Đang chờ người khác".

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái và tình trạng bước | Phân công | Việc cần làm | Nút |
|---|---|---|---|---|
| Hợp đồng | Rà soát pháp lý, Chờ tiếp nhận | Giao cho tôi | Tiếp nhận hồ sơ | Tiếp nhận |
| Hợp đồng | Rà soát pháp lý, Đang rà soát | Giao cho tôi | Ghi kết luận: đạt và chuyển Ban Giám đốc, yêu cầu chỉnh sửa hoặc từ chối kèm lý do | Rà soát |
| Phụ lục | Rà soát pháp lý, Chờ tiếp nhận hoặc Đang rà soát | Giao cho tôi | Đối chiếu hợp đồng gốc và các phụ lục liên quan, ghi kết luận | Tiếp nhận, Rà soát |
| Thỏa thuận hủy, Biên bản chấm dứt | Rà soát pháp lý, Chờ tiếp nhận hoặc Đang rà soát | Giao cho tôi | Rà soát văn bản trước khi trình Ban Giám đốc | Tiếp nhận, Rà soát |
| Đề nghị hủy ngang, Đề nghị chấm dứt | Chưa có kết quả rà soát căn cứ và nghĩa vụ | Giao cho tôi | Xác định điều khoản áp dụng, bên vi phạm, phạt, bồi thường, miễn trừ; hoặc ghi "chưa có điều khoản" và đề xuất phương án | Rà soát căn cứ |
| Khách hàng | Đang xử lý tạm ngưng, cần rà soát điều khoản | Giao cho tôi | Rà soát điều khoản liên quan | Xem |

**Đang chờ người khác**: hồ sơ Chờ phân công ở bước Rà soát pháp lý (chờ Trưởng phòng Pháp chế); hồ sơ đã chuyển Ban Giám đốc đang chờ phê duyệt.

**Thẻ chỉ số**: Chờ tiếp nhận, Đang rà soát, Đã rà soát trong tháng, Yêu cầu chỉnh sửa hoặc từ chối trong tháng.

**Khối riêng**: bảng "Hợp đồng chờ rà soát pháp lý" (mã, tên, khách hàng, giá trị, loại hồ sơ, thời điểm giao, số ngày đã chờ; nút "Tiếp nhận" hoặc "Rà soát"); 5 kết luận pháp lý gần nhất của người dùng.

**Truy cập nhanh**: Chờ rà soát pháp lý, Đã rà soát, Danh sách hợp đồng, Tra cứu hợp đồng và phụ lục theo khách hàng, Theo dõi tiến độ. Tiếp tục bước 8.

### A7 — Trưởng phòng Pháp chế (tại bước 6–7)

Vai trò LegalManager (`demo.legal.manager`). Có đủ phần của A6 cho hồ sơ được giao cho chính người dùng, thêm phần phân công người duyệt (SYS-CTR-10). Mỗi hồ sơ đến bước Rà soát pháp lý đều ở tình trạng Chờ phân công cho đến khi người dùng phân công hoặc tự nhận.

**Hồ sơ chờ tôi xử lý (thêm so với A6, theo thứ tự ưu tiên)**

| Loại hồ sơ | Trạng thái và tình trạng bước | Phân công | Việc cần làm | Nút |
|---|---|---|---|---|
| Hợp đồng, Phụ lục | Rà soát pháp lý, Chờ phân công | Chờ phân công | Chọn nhân viên Pháp chế đang hoạt động hoặc tự nhận | Phân công, Tự nhận |
| Thỏa thuận hủy, Biên bản chấm dứt | Rà soát pháp lý, Chờ phân công | Chờ phân công | Phân công hoặc tự nhận | Phân công, Tự nhận |
| Đề nghị hủy ngang, chấm dứt | Cần rà soát căn cứ, chưa giao người | Chờ phân công | Giao người rà soát căn cứ và nghĩa vụ | Phân công, Tự nhận |
| Hồ sơ đã phân công | Chờ tiếp nhận quá ngưỡng | Giao cho <họ tên> | Nhắc hoặc xem tiến độ nhân viên | Xem tiến độ |

Các dòng Chờ phân công luôn nằm trên nhóm hồ sơ giao cho chính người dùng (quy tắc ưu tiên bậc 2). Sau khi phân công, người được giao không đổi (SYS-CTR-10); dòng chuyển từ nhóm "Cần tôi xử lý" sang "Đang chờ người khác" kèm họ tên người được giao.

**Thẻ chỉ số**: "Chờ phân công" ở vị trí đầu, rồi các thẻ của A6.

**Khối riêng**: như A6, thêm khối "Hồ sơ chờ phân công" (mã, tên, loại hồ sơ, khách hàng, thời điểm Trưởng phòng Kinh doanh chấp thuận, số ngày chờ; nút "Phân công" và "Tự nhận") và khối "Khối lượng rà soát theo người" gồm từng nhân viên Pháp chế đang hoạt động kèm số hồ sơ Chờ tiếp nhận và Đang rà soát để chọn người ít việc nhất.

**Truy cập nhanh**: như A6, thêm "Phân công người duyệt". Tiếp tục bước 8.

### A8 — Thành viên Ban Giám đốc (tại bước 6–7)

Vai trò BoardMember (`demo.board`), phạm vi là hồ sơ có bước "Phê duyệt" hoặc bước ký, đề nghị cần quyết định được giao cho người dùng (SYS-CTR-09). Bước chỉ hiển thị khi đã được Tổng Giám đốc phân công hoặc tự nhận; hồ sơ Chờ phân công nằm ở "Đang chờ người khác".

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái và tình trạng bước | Phân công | Việc cần làm | Nút |
|---|---|---|---|---|
| Hợp đồng | Phê duyệt, Chờ tiếp nhận | Giao cho tôi | Tiếp nhận hồ sơ | Tiếp nhận |
| Hợp đồng | Phê duyệt, Đang phê duyệt | Giao cho tôi | Xem kết luận pháp lý, phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do | Phê duyệt |
| Phụ lục | Phê duyệt, Chờ tiếp nhận hoặc Đang phê duyệt | Giao cho tôi | Xem phụ lục, hợp đồng gốc và kết quả rà soát, quyết định | Tiếp nhận, Phê duyệt |
| Thỏa thuận hủy, Biên bản chấm dứt | Phê duyệt, Chờ tiếp nhận hoặc Đang phê duyệt | Giao cho tôi | Quyết định sau khi có kết quả rà soát pháp lý | Tiếp nhận, Phê duyệt |
| Đề nghị hủy hồ sơ đã được Ban Giám đốc duyệt | Chờ quyết định | Giao cho tôi | Chấp thuận hoặc không chấp thuận hủy | Xem xét |
| Bảng giá | Chờ duyệt, bước Ban Giám đốc | Giao cho tôi | Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến; cảnh báo nếu trùng thời gian áp dụng | Phê duyệt |
| Bảng thanh toán | Trình duyệt, bước cuối | Giao cho tôi | Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do | Phê duyệt |
| Bảng thanh toán | Đang ký, chờ chữ ký đại diện công ty | Giao cho tôi | Ký trên dịch vụ ký điện tử | Ký |
| Yêu cầu chỉnh sửa bảng thanh toán | Chờ duyệt | Giao cho tôi | Duyệt hoặc không duyệt việc thay thế bảng gốc | Xem xét |
| Đề nghị hủy bảng thanh toán | Chờ duyệt (bảng Đã duyệt, Đang ký, Ký hoàn tất) | Giao cho tôi | Đồng ý hoặc không đồng ý hủy | Xem xét |
| Đề nghị mở khóa kỳ sản lượng | Chờ phê duyệt | Giao cho tôi | Xem sai lệch, ảnh hưởng đến bảng thanh toán; chấp thuận hoặc từ chối kèm lý do | Xem xét |

**Đang chờ người khác**: hồ sơ ở bước Phê duyệt Chờ phân công (chờ Tổng Giám đốc); hồ sơ đã quyết định đang chờ ký kết hoặc bước tiếp theo.

**Thẻ chỉ số**: Chờ tiếp nhận, Đang phê duyệt, Chờ ký, Đã phê duyệt trong tháng, Yêu cầu chỉnh sửa hoặc từ chối trong tháng; mỗi thẻ có thể lọc theo loại hồ sơ.

**Khối riêng**: bảng "Hợp đồng chờ phê duyệt" (mã, tên, khách hàng, giá trị, kết luận pháp lý tóm tắt, loại hồ sơ, thời điểm giao; nút "Tiếp nhận" hoặc "Phê duyệt"); 5 kết quả phê duyệt gần nhất của người dùng; tiến độ của hồ sơ đang phê duyệt được giao sớm nhất.

**Truy cập nhanh**: Hồ sơ chờ phê duyệt, Lịch sử phê duyệt, Danh sách hợp đồng, Bảng giá, Bảng thanh toán, Theo dõi tiến độ. Tiếp tục bước 8.

### A9 — Tổng Giám đốc (tại bước 6–7)

Vai trò BoardChair (`demo.board.chair`). Có đủ phần của A8 cho hồ sơ được giao cho chính người dùng, thêm phần phân công bước Phê duyệt (SYS-CTR-10) và tổng quan toàn công ty. Mỗi hồ sơ đến bước Phê duyệt đều ở tình trạng Chờ phân công cho đến khi người dùng phân công hoặc tự nhận.

**Hồ sơ chờ tôi xử lý (thêm so với A8, theo thứ tự ưu tiên)**

| Loại hồ sơ | Trạng thái và tình trạng bước | Phân công | Việc cần làm | Nút |
|---|---|---|---|---|
| Hợp đồng, Phụ lục | Phê duyệt, Chờ phân công | Chờ phân công | Chọn thành viên Ban Giám đốc đang hoạt động hoặc tự nhận | Phân công, Tự nhận |
| Thỏa thuận hủy, Biên bản chấm dứt | Phê duyệt, Chờ phân công | Chờ phân công | Phân công hoặc tự nhận | Phân công, Tự nhận |
| Bảng giá, Bảng thanh toán, Đề nghị mở khóa kỳ, Yêu cầu chỉnh sửa hoặc đề nghị hủy bảng thanh toán | Bước Ban Giám đốc chưa có người được giao | Chờ phân công | Phân công người xử lý hoặc tự nhận | Phân công, Tự nhận |
| Hồ sơ đã phân công | Chờ tiếp nhận quá ngưỡng | Giao cho <họ tên> | Nhắc hoặc xem tiến độ | Xem tiến độ |

Các dòng Chờ phân công luôn nằm trên nhóm hồ sơ giao cho chính người dùng (ưu tiên bậc 2). Sau khi phân công, dòng chuyển sang "Đang chờ người khác" kèm họ tên người được giao.

**Thẻ chỉ số**: "Chờ phân công" ở vị trí đầu, rồi các thẻ của A8.

**Khối riêng**: như A8, thêm khối "Hồ sơ chờ phân công" (mã, tên, loại hồ sơ, khách hàng, giá trị, thời điểm Pháp chế chấp thuận hoặc đến bước, số ngày chờ; nút "Phân công" và "Tự nhận"); khối "Khối lượng phê duyệt theo người" gồm từng thành viên Ban Giám đốc đang hoạt động kèm số hồ sơ Chờ tiếp nhận và Đang phê duyệt theo loại hồ sơ; khối tổng quan toàn công ty gồm số hợp đồng theo trạng thái, số bảng giá chờ duyệt, số bảng thanh toán chờ duyệt hoặc ký, số kỳ sản lượng đang xin mở khóa.

**Truy cập nhanh**: như A8, thêm "Phân công người duyệt". Tiếp tục bước 8.

### A10 — Quản trị hệ thống (tại bước 6–7)

Vai trò SystemAdmin (`demo.admin`), phạm vi là tài khoản, phòng ban, vai trò, quy trình, danh mục và nhật ký; không hiển thị dữ liệu hợp đồng, khách hàng, bảng giá, bảng thanh toán.

**Hồ sơ chờ tôi xử lý**

| Loại hồ sơ | Trạng thái hiển thị | Việc cần làm | Nút |
|---|---|---|---|
| Tài khoản | Tạm khóa | Mở khóa hoặc vô hiệu hóa | Xem tài khoản |
| Phòng ban | Chưa có trưởng phòng (khiến hồ sơ không trình hoặc phân công được) | Gán trưởng phòng | Xem phòng ban |
| Quy trình phê duyệt | Hợp đồng, bảng giá hoặc bảng thanh toán thiếu bước, thiếu người được giao hoặc chưa kích hoạt | Hoàn thiện cấu hình | Cấu hình |
| Thông báo | Gửi lỗi | Kiểm tra và gửi lại | Xem thông báo |

**Thẻ chỉ số**: Tài khoản đang hoạt động, Tạm khóa, Vô hiệu hóa, Thông báo gửi lỗi, Phòng ban chưa có trưởng phòng.

**Khối riêng**: bảng "Tài khoản người dùng" (5 tài khoản cập nhật gần nhất: họ tên, tên đăng nhập, phòng ban, vai trò, trạng thái); thẻ "Quy trình phê duyệt" (Hợp đồng gồm 3 bước Rà soát kinh doanh → Rà soát pháp lý → Phê duyệt kèm phòng phụ trách và trưởng phòng hiện tại; Bảng giá; Bảng thanh toán); 5 dòng nhật ký mới nhất kèm nút "Xem nhật ký" (UC-CHUNG-06).

**Truy cập nhanh**: Tài khoản người dùng, Vai trò và phân quyền, Cấu hình quy trình phê duyệt, Nhật ký hệ thống, Danh mục dùng chung. Tiếp tục bước 8.

### A11 — Không có hồ sơ chờ xử lý (tại bước 6)

Hệ thống hiển thị "Bạn không có hồ sơ chờ xử lý" trong thẻ "Việc nên làm đầu tiên" và khối "Hồ sơ chờ tôi xử lý"; khối "Đang chờ người khác" và các khối khác hiển thị bình thường. Tiếp tục bước 7.

### A12 — Bị chuyển về do không đủ quyền (tại bước 4)

Người dùng mở một trang không có quyền → hệ thống chuyển về trang làm việc, hiển thị cảnh báo "Bạn không có quyền truy cập trang đã yêu cầu" kèm tên trang, đặt trên cùng, phía trên hàng thẻ KPI, không hiện thông báo đăng nhập thành công. Tiếp tục bước 5.

### A13 — Mở từ thông báo (tại bước 8)

Người dùng chọn biểu tượng chuông và chọn một thông báo → hệ thống xử lý theo UC-CHUNG-05 từ bước 4.

### A14 — Phân công hoặc tự nhận ngay trên trang (tại bước 8, Trưởng phòng Pháp chế và Tổng Giám đốc)

Người dùng chọn "Phân công" trên một dòng Chờ phân công → hệ thống mở lựa chọn người duyệt gồm người đang hoạt động, đúng vai trò và đúng bộ phận của bước, kèm khối lượng hiện tại của từng người; người dùng xác nhận (hoặc chọn "Tự nhận") → hệ thống lưu người phân công, người được giao, thời điểm, thông báo cho người được giao, đưa dòng sang "Đang chờ người khác" (hoặc sang "Cần tôi xử lý" khi tự nhận) và cập nhật lại thẻ chỉ số, khối "Khối lượng theo người" và thẻ "Việc nên làm đầu tiên". Người không đủ điều kiện (đã nghỉ, bị khóa, thuộc bộ phận khác) không có trong danh sách chọn.

## Luồng ngoại lệ

### E1 — Lỗi tải một khối (tại bước 6–7)

Khối lỗi hiển thị "Không tải được dữ liệu" kèm nút "Tải lại"; không hiển thị số 0 hoặc "Bạn không có hồ sơ chờ xử lý" thay cho lỗi. Khi khối "Hồ sơ chờ tôi xử lý" lỗi, thẻ "Việc nên làm đầu tiên" cũng hiển thị lỗi thay vì kết luận không có việc. Các khối khác không bị ảnh hưởng.

### E2 — Phiên hết hạn (tại bước 6–9)

Hệ thống chuyển đến màn hình đăng nhập (UC-CHUNG-01); sau khi đăng nhập lại, mở lại trang làm việc.

### E3 — Hồ sơ đã được người khác xử lý (tại bước 9)

Bước đã hoàn thành, lượt duyệt đã kết thúc hoặc hồ sơ chờ phân công đã được phân công → hệ thống mở hồ sơ ở chế độ xem với trạng thái mới nhất, không cho thao tác trên bước cũ, và cập nhật lại khối tương ứng trên trang làm việc.

### E4 — Không còn quyền với hồ sơ (tại bước 9)

Hệ thống hiển thị "Bạn không có quyền truy cập nội dung này", không mở hồ sơ và ở lại trang làm việc.

### E5 — Hai người cùng phân công một hồ sơ (tại bước 8, A14)

Chỉ lần phân công đến trước được ghi nhận; người đến sau nhận thông báo "Hồ sơ đã được phân công cho <họ tên>", danh sách được tải lại và không ghi đè người đã được giao.
