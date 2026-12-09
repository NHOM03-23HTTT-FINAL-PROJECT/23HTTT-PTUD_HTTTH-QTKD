# SYS-ARE-15 — Tra cứu hợp đồng và khách hàng liên kết theo khu vực

| Mục | Nội dung |
|---|---|
| Tác nhân | Nhân viên Kinh doanh; Nhân viên Pháp chế. Trưởng phòng Kinh doanh, Trưởng phòng Pháp chế và Ban Giám đốc dùng cùng chức năng trong phạm vi xem hợp đồng. Nhân viên và Trưởng phòng Khai thác xem thông tin rút gọn để phối hợp. |
| Mục tiêu | Biết khu vực mặt bằng đang phục vụ hợp đồng và khách hàng nào, để nắm cam kết khai thác và phối hợp gia hạn hoặc giải phóng mặt bằng khi hợp đồng sắp hết hạn. (US-ARE-15 – Tra cứu hợp đồng và khách hàng liên kết theo khu vực) |
| Kích hoạt | Người dùng mở thẻ "Hợp đồng & Sản lượng" trên trang chi tiết khu vực, hoặc chọn một số liệu tóm tắt về hợp đồng trên trang đó. |

## Tiền điều kiện

- Người dùng đã đăng nhập và được xem khu vực.

## Hậu điều kiện

- Hệ thống chỉ trả về hợp đồng và thông tin khách hàng thuộc phạm vi và mức thông tin được phép xem.
- Không làm thay đổi khu vực, hợp đồng, phụ lục hoặc khách hàng.

## Phạm vi dữ liệu

### Hợp đồng theo người dùng

| Người dùng | Hợp đồng được xem | Mức thông tin |
|---|---|---|
| Nhân viên Kinh doanh | Hợp đồng do mình phụ trách. | Đầy đủ. |
| Trưởng phòng Kinh doanh | Hợp đồng của phòng mình quản lý. | Đầy đủ. |
| Trưởng phòng Pháp chế | Mọi hợp đồng, mở được hồ sơ ở chế độ đọc. | Đầy đủ. |
| Nhân viên Pháp chế | Hợp đồng trong phạm vi được giao duyệt hoặc theo dõi. | Đầy đủ. |
| Ban Giám đốc | Mọi hợp đồng, mở được hồ sơ ở chế độ đọc. Mở hồ sơ khách hàng ở chế độ chỉ đọc (định danh và liên hệ); Pháp chế cũng vậy. | Đầy đủ. |
| Nhân viên Khai thác | Hợp đồng Có hiệu lực tại khu vực được phân công và khu vực con của khu vực đó. | Rút gọn. |
| Trưởng phòng Khai thác | Hợp đồng Có hiệu lực tại khu vực. | Rút gọn. |

Người dùng ngoài bảng trên không được xem phần hợp đồng.

- **Đầy đủ:** mọi thông tin ở bước 5 của dòng cơ bản và liên kết theo quyền.
- **Rút gọn:** tên khách hàng, số hợp đồng, khu vực, dịch vụ tại khu vực, thời hạn hiệu lực, trạng thái, cảnh báo sắp hết hạn, tình trạng gia hạn và người phụ trách kinh doanh để liên hệ phối hợp. Không gồm mã số thuế, giá trị, điều khoản và liên kết mở hồ sơ.

Với mức đầy đủ, hệ thống hiển thị hợp đồng ở mọi trạng thái trừ Bị từ chối và Đã hủy.

### Hợp đồng ngoài phạm vi

- Với người xem ở mức đầy đủ, hệ thống cho biết **số** hợp đồng Có hiệu lực khác đang gắn với khu vực nhưng ngoài phạm vi của họ, và trong đó bao nhiêu hợp đồng sắp hết hạn.
- Hệ thống không cung cấp khách hàng, số hợp đồng, thời hạn hoặc thông tin nhận dạng nào của các hợp đồng này. Các điều kiện lọc không áp dụng cho hai số này.

### Gắn với khu vực

- Mặc định chỉ xét chỉ định đúng khu vực đang xem. Người dùng có thể chọn "Bao gồm khu vực con". Khu vực cha không được tính.
- Với hợp đồng Có hiệu lực, xét dịch vụ và khu vực **đang áp dụng** hôm nay, đã tính các phụ lục có hiệu lực. Hợp đồng đã chuyển khỏi khu vực không còn trong danh sách; hợp đồng được phụ lục đưa vào khu vực thì có trong danh sách.
- Với hợp đồng ở trạng thái khác, xét khu vực ghi trên hợp đồng.
- Mỗi hợp đồng là một dòng, kể cả khi dùng nhiều dịch vụ hoặc nhiều khu vực con. Phụ lục không là một dòng riêng.
- Nhân viên Khai thác chọn "Bao gồm khu vực con" vẫn chỉ xem khu vực thuộc phạm vi được phân công.

## Quy tắc cảnh báo sắp hết hạn

- Dùng đúng quy tắc "sắp hết hạn", cách tính ngày kết thúc hiện hành, số ngày còn lại và bảng "Tình trạng gia hạn" của SYS-CTR-18 – Theo dõi hợp đồng sắp hết hạn.
- Theo quy tắc đó, hợp đồng còn đúng 30 ngày cũng được cảnh báo.
- Chỉ hợp đồng Có hiệu lực được cảnh báo.
- Hợp đồng sắp hết hạn và có tình trạng "Chưa có phụ lục gia hạn" được đánh dấu **"Cần phối hợp"**: hai phòng cần quyết định gia hạn hay giải phóng mặt bằng trước ngày kết thúc.

## Dòng cơ bản

1. Người dùng mở trang chi tiết khu vực và chọn thẻ "Hợp đồng & Sản lượng".
2. Hệ thống kiểm tra quyền xem khu vực và xác định phạm vi, mức thông tin.
3. Hệ thống lấy các hợp đồng được phép xem có gắn với khu vực.
4. Hệ thống hiển thị số hợp đồng Có hiệu lực, số hợp đồng sắp hết hạn và số hợp đồng "Cần phối hợp" trong phạm vi được xem, kèm hai số ngoài phạm vi nếu có.
5. Hệ thống hiển thị danh sách có phân trang (10 hoặc 20 dòng), mỗi dòng gồm:
   - tên khách hàng/hãng tàu;
   - mã số thuế;
   - số hợp đồng;
   - loại hợp đồng;
   - dịch vụ tại khu vực; khi bao gồm khu vực con, kèm mã khu vực của từng dịch vụ;
   - thời hạn hiệu lực, dùng ngày kết thúc hiện hành;
   - trạng thái hợp đồng, dùng cùng tên gọi với phân hệ Hợp đồng;
   - tình trạng gia hạn, chỉ với hợp đồng Có hiệu lực;
   - người phụ trách kinh doanh.
6. Hệ thống đánh dấu hợp đồng sắp hết hạn bằng nhãn "Hết hạn sau N ngày" hoặc "Hết hạn hôm nay", kèm nhãn "Cần phối hợp" nếu đúng quy tắc.
7. Hệ thống xếp hợp đồng sắp hết hạn lên đầu, ngày kết thúc gần nhất trước; tiếp theo là hợp đồng Có hiệu lực khác theo ngày kết thúc gần nhất, rồi các trạng thái còn lại theo ngày bắt đầu mới nhất.
8. Người dùng chọn số hợp đồng để mở hồ sơ hợp đồng, hoặc chọn tên khách hàng để mở hồ sơ khách hàng.
9. Hệ thống kiểm tra lại quyền và mở trang chi tiết ở phân hệ tương ứng.
10. Người dùng dựa vào ngày kết thúc, tình trạng gia hạn và người phụ trách để trao đổi giữa Phòng Kinh doanh và Phòng Khai thác. Việc trao đổi thực hiện ngoài hệ thống.
11. Khi người dùng quay lại, hệ thống giữ điều kiện lọc và trang đang xem, đồng thời tải lại dữ liệu mới nhất. Use Case kết thúc.

## Dòng thay thế

### A1 — Tìm kiếm và lọc (bước 5)

- Người dùng tìm theo tên khách hàng hoặc số hợp đồng; mức đầy đủ còn tìm được theo mã số thuế.
- Người dùng lọc theo trạng thái, loại hợp đồng, tình trạng gia hạn; có thể chọn "Chỉ sắp hết hạn" hoặc "Bao gồm khu vực con". Các điều kiện có thể kết hợp.
- Hệ thống áp dụng điều kiện trong phạm vi được phép, cập nhật danh sách, trở về trang đầu và hiển thị điều kiện đang áp dụng.
- Số liệu ở bước 4 theo lựa chọn "Bao gồm khu vực con", không đổi theo các điều kiện còn lại.

### A2 — Chọn số liệu tóm tắt (bước 4)

- Chọn số hợp đồng sắp hết hạn: hệ thống bật "Chỉ sắp hết hạn".
- Chọn số hợp đồng "Cần phối hợp": hệ thống bật "Chỉ sắp hết hạn" và lọc "Chưa có phụ lục gia hạn".
- Hai số ngoài phạm vi không chọn được.

### A3 — Người dùng thuộc Phòng Khai thác (bước 5)

- Hệ thống hiển thị thông tin rút gọn. Số hợp đồng và tên khách hàng không có liên kết. Tiếp tục bước 6, 7, 10.

### A4 — Nhân viên Pháp chế mở hồ sơ khách hàng (bước 8)

- Pháp chế được mở hồ sơ của khách hàng có hợp đồng thuộc phạm vi mình được xem, ở chế độ chỉ xem thông tin định danh và liên hệ.
- Chế độ này không cho sửa, đổi trạng thái hoặc xem công nợ của khách hàng.

### A5 — Không được mở hồ sơ khách hàng hoặc hợp đồng (bước 8)

- Liên kết chỉ hiển thị khi người dùng được mở hồ sơ đích. Nếu không được mở, thông tin hiển thị dạng văn bản.

### A6 — Không có hợp đồng phù hợp (bước 3)

- Hệ thống thông báo "Không có hợp đồng gắn với khu vực trong phạm vi bạn được xem" và vẫn hiển thị hai số ngoài phạm vi nếu có.
- Hệ thống không kết luận khu vực đang trống. Use Case kết thúc.

### A7 — Không có kết quả theo bộ lọc (A1)

- Hệ thống thông báo "Không có hợp đồng đáp ứng điều kiện lọc" và cho phép xóa bộ lọc.

## Dòng ngoại lệ

### E1 — Không có quyền xem phần hợp đồng (bước 2)

- Thẻ ghi "Bạn không có quyền xem hợp đồng"; hệ thống không trả về dữ liệu, kể cả số lượng. Các thẻ khác của khu vực vẫn sử dụng được.

### E2 — Khu vực không tồn tại hoặc không được xem (bước 2)

- Hệ thống thông báo không tìm thấy khu vực và không cung cấp dữ liệu hợp đồng.

### E3 — Không thể tải danh sách (bước 3)

- Thẻ thông báo lỗi, giữ điều kiện lọc và cho phép tải lại; không hiển thị số 0 hoặc trạng thái danh sách trống.

### E4 — Không thể mở hồ sơ liên kết (bước 9)

- Nếu hồ sơ không còn thuộc phạm vi được xem, hệ thống thông báo không tìm thấy hoặc không đủ quyền và không cung cấp dữ liệu.
- Nếu lỗi tải, hệ thống thông báo lỗi và cho phép tải lại.

## Quy tắc đồng bộ

- Số liệu tóm tắt hợp đồng trên trang khu vực và phần hợp đồng khi xuất hồ sơ khu vực dùng cùng phạm vi, mức thông tin và quy tắc như thẻ "Hợp đồng & Sản lượng". Phần xuất không phụ thuộc trang đang xem.
- Trong cùng phạm vi, một hợp đồng được cảnh báo ở thẻ này khi và chỉ khi nó được coi là sắp hết hạn ở SYS-CTR-18.

## Phụ thuộc

- **SYS-CTR-18:** quy tắc sắp hết hạn và tình trạng gia hạn phải làm một lần, dùng chung.
- **US-CTR-21 – Chấm dứt hợp đồng trước thời hạn:** cung cấp trạng thái "Đã chấm dứt" (Terminated). Khi có, trạng thái này hiển thị trong danh sách và bộ lọc. Trước ngày chấm dứt, hợp đồng vẫn là Có hiệu lực. Chức năng này không tự suy ra Đã chấm dứt từ trạng thái Đã hủy.

## Ngoài phạm vi

- Tra cứu sản lượng theo khu vực (US-ARE-10).
- Lập đề xuất gia hạn, chấm dứt hợp đồng, lập kế hoạch giải phóng mặt bằng, gửi thông báo giữa hai phòng.
- Sửa hợp đồng, khách hàng hoặc chỉ định khu vực.

## Đối chiếu tiêu chí chấp nhận

| Tiêu chí | Nội dung đáp ứng | Mức đáp ứng |
|---|---|---|
| AC-01 | Phạm vi dữ liệu; Dòng cơ bản bước 3–5. | Đầy đủ trong phạm vi quyền; ngoài phạm vi chỉ có số lượng. |
| AC-02 | Dòng cơ bản bước 5; Phụ thuộc. | Trạng thái Terminated chỉ đạt khi có US-CTR-21. |
| AC-03 | Quy tắc cảnh báo; Dòng cơ bản bước 6–7. | Đầy đủ, theo ngưỡng của SYS-CTR-18. |
| AC-04 | Dòng cơ bản bước 8–9; A4, A5, E4. | Đầy đủ với Kinh doanh và Pháp chế theo phạm vi; liên kết khách hàng của Kinh doanh theo quyền khách hàng. |
| AC-05 | Dòng cơ bản bước 4, 6, 7, 10; A1–A3. | Cung cấp thông tin phối hợp; việc lập kế hoạch thực hiện ngoài hệ thống. |

## Cải tiến hệ thống

Làm theo thứ tự giai đoạn. Mỗi giai đoạn dùng được độc lập.

### Giai đoạn 1 — Sửa lỗi của chức năng đang chạy

| # | Hiện tại | Cần sửa | Tái sử dụng |
|---|---|---|---|
| 1 | API hợp đồng theo khu vực chỉ kiểm tra quyền xem khu vực. | Áp dụng bảng phạm vi và mức thông tin, cả cho thẻ tóm tắt và xuất hồ sơ. | Phạm vi xem hợp đồng của phân hệ Hợp đồng. |
| 2 | Trường số hợp đồng chứa tiêu đề nên liên kết sai; phụ lục lẫn trong danh sách; thiếu dữ liệu thì điền giá trị thay. | Trả số hợp đồng thật, chỉ lấy hợp đồng, bỏ giá trị thay. | API và đường dẫn hiện có. |
| 3 | Trạng thái được suy từ ngày nên hợp đồng Nháp, Đã hủy cũng hiện "Có hiệu lực". | Trả trạng thái thật. | Tên gọi, màu và nhãn trạng thái hợp đồng. |
| 4 | Sản lượng tạm luôn bằng 0. | Không hiển thị số 0 thay cho dữ liệu chưa có. | Phần dữ liệu thật thuộc US-ARE-10. |

### Giai đoạn 2 — Đáp ứng tiêu chí chấp nhận

| # | Hiện tại | Cần sửa | Tái sử dụng |
|---|---|---|---|
| 5 | Thiếu mã khách hàng, mã số thuế, loại, trạng thái, người phụ trách. | Bổ sung dữ liệu và cột. | Bảng và khung tải/lỗi/tải lại của thẻ. |
| 6 | Chỉ xét khu vực ghi trên hợp đồng và phụ lục, không xét nội dung đang áp dụng. | Xét nội dung đang áp dụng với hợp đồng Có hiệu lực. | Cách xác định nội dung đang áp dụng ở trang chi tiết hợp đồng. |
| 7 | Giao diện tự tính sắp hết hạn. | Dùng cách tính chung; thêm tình trạng gia hạn, thứ tự sắp xếp. | Phần tính của SYS-CTR-18; nhãn "Hết hạn sau N ngày". |
| 8 | Tên khách hàng chưa có liên kết; Pháp chế chưa mở được trang khu vực và hồ sơ khách hàng. | Thêm liên kết; cấp quyền xem khu vực và chế độ xem khách hàng theo A4. | Trang chi tiết hợp đồng và khách hàng. |

### Giai đoạn 3 — Hỗ trợ phối hợp

| # | Hiện tại | Cần sửa | Tái sử dụng |
|---|---|---|---|
| 9 | Thẻ tóm tắt không chọn được; không cho biết hợp đồng nào cần phối hợp. | Thêm "Cần phối hợp", số ngoài phạm vi và A2. | Thẻ tóm tắt hiện có. |
| 10 | Không có tìm kiếm, bộ lọc, phân trang; không xem gộp khu vực con. | Thêm theo A1; thêm cột dịch vụ tại khu vực. | Thành phần bộ lọc và phân trang của danh sách hợp đồng. |

## Kịch bản kiểm thử chính

| # | Tình huống | Kết quả mong đợi |
|---|---|---|
| T1 | Hợp đồng Nháp có thời hạn bao gồm hôm nay. | Trạng thái Draft, không có cảnh báo. |
| T2 | Hợp đồng Có hiệu lực còn 0, 30 và 31 ngày. | Còn 0 và 30 ngày được cảnh báo; còn 31 ngày không. |
| T3 | Phụ lục đang áp dụng chuyển dịch vụ từ khu vực A sang B. | Hợp đồng không còn ở A và có ở B. |
| T4 | Hợp đồng sắp hết hạn có phụ lục gia hạn đang soạn. | Không có nhãn "Cần phối hợp". |
| T5 | Nhân viên Kinh doanh xem khu vực có hợp đồng của người khác. | Chỉ thấy số lượng ngoài phạm vi; dữ liệu trả về không có thông tin nhận dạng. |
| T6 | Người dùng Phòng Khai thác tra cứu. | Dữ liệu trả về không có mã số thuế và giá trị. |
| T7 | Pháp chế mở hồ sơ khách hàng ngoài phạm vi bằng đường dẫn trực tiếp. | Bị từ chối. |
| T8 | Một hợp đồng dùng hai khu vực con, bật "Bao gồm khu vực con". | Chỉ có một dòng. |

## Điểm cần xác nhận

| # | Spec đang chọn | Lý do cần xác nhận |
|---|---|---|
| 1 | Người xem mức đầy đủ thấy số lượng hợp đồng ngoài phạm vi. | Giúp không hiểu nhầm khu vực trống, nhưng tiết lộ số lượng. |
| 2 | Cấp cho Pháp chế quyền xem khu vực và xem khách hàng chỉ đọc theo phạm vi. | Là quyền mới, cần để đạt AC-04. |
| 3 | Phòng Khai thác xem thông tin rút gọn. | User story không nêu Khai thác là tác nhân; đề xuất để đạt AC-05. |
| 4 | Ẩn hợp đồng Bị từ chối và Đã hủy. | AC-02 không nêu hai trạng thái này. |
| 5 | Cảnh báo khi còn từ 30 ngày trở xuống. | AC-03 ghi "dưới 30 ngày" nhưng yêu cầu đồng bộ với US-CTR-25. |
| 6 | Thêm "Cần phối hợp", bộ lọc, phân trang, cột dịch vụ, người phụ trách và gộp khu vực con. | Ngoài chữ của acceptance criteria. Người phụ trách làm ở giai đoạn 2; các mục còn lại có thể hoãn cùng giai đoạn 3 nếu thiếu thời gian. |
