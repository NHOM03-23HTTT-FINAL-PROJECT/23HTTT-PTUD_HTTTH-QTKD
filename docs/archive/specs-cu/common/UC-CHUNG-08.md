# UC-CHUNG-08 — Tự động lưu nháp và khôi phục hồ sơ đang nhập dở

| Mục | Nội dung |
|---|---|
| Tên UC | Tự động lưu nháp và khôi phục hồ sơ đang nhập dở |
| Use case ID | UC-CHUNG-08 |
| Mô tả | Use case quy định cách hệ thống tự động lưu những thông tin người dùng đang nhập khi tạo hoặc chỉnh sửa hồ sơ (khách hàng, hợp đồng, bảng giá, bảng thanh toán, khu vực, sản lượng) và khôi phục lại khi người dùng mở lại đúng loại hồ sơ đó, để không mất dữ liệu khi người dùng rời màn hình, mất mạng, hết phiên hoặc máy tắt đột ngột. Bản nháp được lưu ở máy chủ, chấp nhận thiếu trường bắt buộc, và chưa phải hồ sơ chính thức cho đến khi người dùng chủ động lưu hoặc trình. |
| Actor | Nhân viên Kinh doanh (khách hàng, hợp đồng, bảng giá), Nhân viên Kế toán (bảng thanh toán), Nhân viên/Trưởng phòng Khai thác (khu vực), Nhân viên Khai thác (sản lượng); áp dụng cho mọi vai trò được quyền tạo hoặc sửa loại hồ sơ tương ứng |
| Độ ưu tiên | Cao |
| Trigger | Người dùng mở màn hình tạo mới hoặc chỉnh sửa hồ sơ và bắt đầu nhập thông tin; hoặc mở lại màn hình tạo mới khi đã có bản nháp chưa hoàn tất. |

## Phạm vi

| Loại hồ sơ | Chế độ tạo mới | Chế độ chỉnh sửa | Trạng thái của hồ sơ khi người dùng lưu |
|---|---|---|---|
| Khách hàng | Có | Có (hồ sơ còn sửa được) | Nháp |
| Hợp đồng | Có | Có (Nháp, Yêu cầu chỉnh sửa) | Nháp (Draft) |
| Bảng giá | Có | Có (Dự thảo, Yêu cầu chỉnh sửa) | Dự thảo (Draft) |
| Bảng thanh toán | Có | Có (Nháp, Đã tính tiền, Đã đối soát, Yêu cầu sửa) | Nháp |
| Sản lượng | Có (ghi nhận) | Có (điều chỉnh, kỳ chưa khóa) | Không có trạng thái Nháp; chỉ có bản nháp tự động |
| Khu vực | Có | Có (cập nhật thông tin khu vực) | Không có trạng thái Nháp; chỉ có bản nháp tự động, khu vực chỉ được tạo khi người dùng chọn "Tạo khu vực" |

Không áp dụng cho các thao tác nhập ý kiến duyệt, lý do từ chối, cập nhật ký kết, đăng nhập và các biểu mẫu tìm kiếm, lọc.

## Tiền điều kiện

1. Người dùng đã đăng nhập (UC-CHUNG-01), phiên còn hiệu lực và có quyền tạo hoặc sửa loại hồ sơ đang nhập.
2. Ở chế độ chỉnh sửa, hồ sơ đang ở trạng thái cho phép sửa theo quy định của loại hồ sơ đó.

## Hậu điều kiện

Thành công:

- Mọi trường người dùng đã nhập (kể cả trường rỗng một phần, dòng dữ liệu chưa đủ cột) được lưu vào bản nháp của người dùng sau tối đa 5 giây kể từ lần thay đổi cuối.
- Khi người dùng mở lại đúng loại hồ sơ (và đúng hồ sơ ở chế độ chỉnh sửa), biểu mẫu hiển thị lại đúng các giá trị đã lưu cùng thời điểm lưu gần nhất; người dùng chọn tiếp tục hoặc bỏ bản nháp.
- Bản nháp chỉ thuộc về chính người dùng và chưa phải hồ sơ; không kích hoạt thông báo, quy trình duyệt hay kiểm tra nghiệp vụ, và không xuất hiện trong danh sách hồ sơ.
- Khi người dùng lưu hoặc trình hồ sơ thành công, bản nháp tương ứng bị xóa.

Thất bại:

- Khi không lưu được lên máy chủ, giá trị vẫn được giữ tạm ở trình duyệt của người dùng và đồng bộ lại khi kết nối được khôi phục; người dùng thấy trạng thái "Chưa lưu được nháp".

## Quy tắc chung

**Hai lớp lưu nháp**

| Lớp | Nơi lưu | Mục đích |
|---|---|---|
| Nháp máy chủ (nguồn chính) | Cơ sở dữ liệu, gắn với người dùng | Khôi phục sau khi tắt máy, đổi máy, hết phiên |
| Nháp tạm tại trình duyệt | Bộ nhớ cục bộ của trình duyệt, khóa theo người dùng, loại hồ sơ và hồ sơ | Đệm khi mất mạng; chỉ dùng khi chưa đẩy được lên máy chủ; xóa sau khi đồng bộ thành công hoặc đăng xuất |

Khi hai lớp khác nhau, hệ thống dùng bản có thời điểm cập nhật mới hơn.

**Phạm vi bản nháp**

- Mỗi người dùng có tối đa một bản nháp cho mỗi loại hồ sơ ở chế độ tạo mới.
- Ở chế độ chỉnh sửa, mỗi người dùng có tối đa một bản nháp cho mỗi hồ sơ đang sửa; bản nháp này là các thay đổi chưa lưu chồng lên giá trị đã lưu của hồ sơ, không thay đổi hồ sơ gốc.
- Bản nháp chỉ do chính người tạo xem và khôi phục; người khác, kể cả Trưởng phòng và Quản trị hệ thống, không thấy.
- Bản nháp lưu theo biểu mẫu, không theo vai trò: nếu người dùng đổi vai trò hoặc mất quyền tạo loại hồ sơ đó thì không được khôi phục (xem E4).

**Dữ liệu được lưu**

| Loại hồ sơ | Các nhóm dữ liệu được lưu |
|---|---|
| Khách hàng | Thông tin doanh nghiệp, người đại diện, người liên hệ, nhóm dịch vụ, nhóm khách hàng, địa chỉ |
| Hợp đồng | Khách hàng đã chọn, tên, loại hợp đồng, thời hạn, giá trị, điều khoản thanh toán, nội dung, phạm vi, danh sách khu vực và dịch vụ đã thêm |
| Bảng giá | Khách hàng, hợp đồng liên quan, phạm vi áp dụng, thời gian hiệu lực, các dòng giá đã thêm (kể cả dòng chưa đủ cột), ghi chú |
| Bảng thanh toán | Hợp đồng, kỳ tính phí, các dòng điều chỉnh, ghi chú, lựa chọn đã tích |
| Sản lượng | Khách hàng, hợp đồng, kỳ, các dòng (thời điểm, dịch vụ, khu vực, số lượng, đơn vị, mã dòng chứng từ, tên tệp), lý do điều chỉnh |
| Khu vực | Mã, tên, cấp (Cảng, Bến/Bãi, Ô), khu vực cha, diện tích, sức chứa, địa chỉ đã tìm và vị trí ghim trên bản đồ, ghi chú |

Không lưu vào bản nháp: tệp đính kèm chưa tải lên xong (chỉ lưu tên và trạng thái "cần chọn lại"), mật khẩu, chữ ký, kết quả tính tiền hoặc số liệu do hệ thống tự tính (được tính lại khi mở). Giá trị chọn từ danh mục (khách hàng, hợp đồng, khu vực) được lưu theo mã; nếu đối tượng không còn hợp lệ khi khôi phục thì xóa lựa chọn đó (xem A4).

**Quy tắc về trường thiếu**

- Bản nháp không áp dụng kiểm tra trường bắt buộc, định dạng hay quy tắc nghiệp vụ; mọi trường đều được phép rỗng hoặc sai định dạng.
- Chỉ ràng buộc: dữ liệu phải thuộc đúng loại hồ sơ và đúng khách hàng, hợp đồng người dùng được phép; giá trị sai định dạng được lưu thành trống.
- Tối thiểu để tạo bản nháp: người dùng đã nhập ít nhất một trường có giá trị. Biểu mẫu mới mở, chưa nhập gì, không tạo bản nháp.

**Lưu ở cơ sở dữ liệu**

Mọi bản nháp nằm trong một bảng riêng `document_draft`, tách khỏi các bảng hồ sơ. Bảng hồ sơ (khách hàng, hợp đồng, phụ lục, bảng giá, khu vực) chỉ chứa hồ sơ chính thức và giữ đủ ràng buộc bắt buộc của mình; không có cột, trạng thái hay ngoại lệ ràng buộc nào dành cho bản nháp.

Mỗi dòng của `document_draft` là bản nháp của một người dùng cho một biểu mẫu, gồm: người dùng, khóa biểu mẫu, phiên bản hồ sơ lúc bắt đầu sửa (chỉ ở chế độ chỉnh sửa), phiên bản nháp, thời điểm lưu và nội dung biểu mẫu (JSON). Khóa biểu mẫu:

| Biểu mẫu | Khóa |
|---|---|
| Tạo khách hàng / hợp đồng / khu vực / bảng giá / ghi nhận sản lượng | `customer-new`, `contract-new`, `area-new`, `price-list-new`, `output-new` |
| Tạo phụ lục của một hợp đồng | `appendix-new:<mã hợp đồng>` |
| Sửa hợp đồng / phụ lục / khu vực / bảng giá | `contract-edit:<mã>`, `appendix-edit:<mã>`, `area-edit:<mã>`, `price-list-edit:<mã>` |
| Sửa khách hàng (thông tin, mã số thuế, thêm/sửa người liên hệ) | `customer-edit:<mã>/<biểu mẫu>` |
| Tạo phiên bản mới của bảng giá | `price-revision:<mã bảng giá nguồn>` |
| Điều chỉnh một bản ghi sản lượng | `output-edit:<id bản ghi>` |

Quyền lưu bản nháp theo quyền của màn hình tương ứng (tạo hoặc sửa loại hồ sơ đó); ở chế độ chỉnh sửa, người dùng phải còn xem và sửa được hồ sơ gốc. Ghi bản nháp không đổi phiên bản hồ sơ gốc.

Mỗi lần lưu ghi đè đúng bản nháp của biểu mẫu đó, không tạo thêm bản mới và không ghi nhật ký kiểm toán. Khi người dùng chọn nút lưu sẵn có trên biểu mẫu, hệ thống kiểm tra đầy đủ rồi tạo hoặc cập nhật hồ sơ chính thức và xóa bản nháp trong cùng lần lưu (xem A2).

**Thời điểm tự động lưu**

- Sau mỗi lần thay đổi giá trị, hệ thống chờ 2 giây không có thay đổi mới rồi gửi bản nháp (gộp nhiều thay đổi thành một lần lưu).
- Ngoài ra lưu ngay khi: rời một trường để sang bước hoặc tab khác của biểu mẫu, chuyển tab trình duyệt, đóng hoặc tải lại trang (gửi bằng cơ chế gửi nền), và mỗi 30 giây khi còn thay đổi chưa lưu.
- Tại mỗi lần lưu, hệ thống ghi đè bản nháp hiện có của người dùng, không tạo thêm bản mới, và hiển thị "Đã lưu nháp lúc <giờ>" trên biểu mẫu.

**Thời hạn giữ**

Bản nháp được giữ đến khi người dùng lưu hồ sơ hoặc chọn "Bỏ bản nháp"; xóa hết nội dung đã nhập (hoặc trả mọi trường về giá trị hiện có của hồ sơ) cũng xóa bản nháp. Bản nháp không tự hết hạn. Chỉ người lập khôi phục được bản nháp của mình.

## Luồng cơ bản

1. Người dùng mở màn hình tạo mới (hoặc chỉnh sửa) một loại hồ sơ.
2. Hệ thống kiểm tra quyền và, với chế độ chỉnh sửa, trạng thái của hồ sơ.
3. Hệ thống tìm bản nháp của người dùng theo (loại hồ sơ, chế độ, mã hồ sơ gốc) trên máy chủ và ở trình duyệt, chọn bản mới hơn còn hạn.
4. Không có bản nháp: hệ thống hiển thị biểu mẫu trống (tạo mới) hoặc điền giá trị hiện có của hồ sơ (chỉnh sửa).
5. Người dùng nhập thông tin vào biểu mẫu.
6. Hệ thống theo quy tắc "Thời điểm tự động lưu" gửi dữ liệu biểu mẫu lên máy chủ, ghi đè bản nháp và tăng phiên bản nháp.
7. Hệ thống hiển thị "Đã lưu nháp lúc <giờ>"; người dùng tiếp tục nhập, quay lại bước 6.
8. Người dùng hoàn tất và chọn "Lưu" hoặc "Trình duyệt" theo quy trình của từng loại hồ sơ; hệ thống kiểm tra đầy đủ, ghi hồ sơ chính thức rồi xóa bản nháp.
9. Kết thúc use case.

## Luồng thay thế

### A1 — Mở lại khi đã có bản nháp (tại bước 3–4)

Hệ thống điền ngay các giá trị đã lưu vào chính biểu mẫu hiện có, kèm một dòng thông báo nhỏ trên biểu mẫu: "Đã khôi phục bản nháp lưu lúc <ngày giờ>" và liên kết "Bỏ bản nháp" (sau khi xác nhận, xóa bản nháp và trả biểu mẫu về trống hoặc giá trị hiện có của hồ sơ). Không có lỗi nào được đánh dấu cho đến khi người dùng lưu hoặc trình. Bản nháp máy chủ cũng được khôi phục khi mở từ máy khác. Không thêm màn hình, tab hay thẻ danh sách mới.

### A2 — Lưu hồ sơ khi còn thiếu thông tin (tại bước 8)

Người dùng dùng nút lưu sẵn có của biểu mẫu; hệ thống kiểm tra đầy đủ theo use case của từng loại hồ sơ. Còn thiếu hoặc sai thì báo lỗi trên biểu mẫu, không tạo hồ sơ và giữ nguyên bản nháp (E6); người dùng bổ sung rồi lưu lại. Bản nháp chỉ bị xóa sau khi hồ sơ chính thức được ghi.

### A3 — Mất mạng, máy tắt đột ngột hoặc đóng trình duyệt (tại bước 6)

Hệ thống giữ giá trị ở trình duyệt, hiển thị "Chưa lưu được nháp, đang thử lại" và tự thử lại (5, 15, 30 giây rồi mỗi 60 giây); việc nhập không bị chặn. Sau khi tắt máy, lần lưu thành công gần nhất ở máy chủ cùng phần còn trong trình duyệt được khôi phục theo A1.

### A4 — Giá trị đã chọn hoặc dòng nhập không còn hợp lệ (tại bước 4)

Khách hàng, hợp đồng, khu vực (kể cả khu vực cha) hoặc bảng giá đã chọn nay bị tạm ngưng, đã hủy, không còn quyền xem hoặc không tồn tại: hệ thống bỏ riêng lựa chọn đó, giữ các trường khác và báo "Một số lựa chọn trong bản nháp không còn hợp lệ, vui lòng chọn lại" kèm tên trường. Các dòng danh sách (giá, dịch vụ, điều chỉnh) được lưu theo thứ tự kể cả dòng chưa đủ cột; dòng đã xóa không được lưu.

### A5 — Chỉnh sửa hồ sơ đã có (tại bước 3–4)

Bản nháp gồm các thay đổi chưa lưu và phiên bản hồ sơ gốc lúc bắt đầu sửa. Hồ sơ gốc không đổi thì khôi phục như A1; hồ sơ gốc đã đổi thì xem E3.

## Luồng ngoại lệ

### E1 — Phiên hết hạn khi đang nhập (tại bước 6)

Hệ thống giữ giá trị ở trình duyệt, chuyển đến đăng nhập (UC-CHUNG-01); sau khi đăng nhập lại bằng đúng tài khoản, mở lại biểu mẫu và khôi phục theo A1. Nếu đăng nhập bằng tài khoản khác, bản tạm trong trình duyệt của tài khoản cũ không được dùng và bị xóa.

### E2 — Hai tab hoặc hai máy cùng nhập một biểu mẫu (tại bước 6)

Mỗi lần lưu gửi kèm Phiên bản nháp. Nếu phiên bản trên máy chủ đã mới hơn, hệ thống không ghi đè, hiển thị "Bản nháp này đã được cập nhật ở nơi khác" kèm hai nút "Dùng bản mới nhất" và "Giữ bản của tôi" (ghi đè sau khi xác nhận).

### E3 — Hồ sơ gốc đã đổi hoặc không còn sửa được (tại A5)

Hồ sơ đã được người khác sửa, đã chuyển sang trạng thái không cho sửa (đã trình, đã duyệt, đã hủy...) hoặc không còn quyền: hệ thống không áp bản nháp lên hồ sơ, hiển thị "Hồ sơ đã thay đổi sau khi bạn lưu nháp" và cho xem các giá trị đã nhập để sao chép, kèm nút "Bỏ bản nháp". Hồ sơ gốc không bị thay đổi.

### E4 — Không còn quyền với loại hồ sơ (tại bước 2–3)

Hệ thống không mở biểu mẫu và không khôi phục; bản nháp được giữ đến hết hạn để người dùng lấy lại nếu quyền được cấp lại.

### E5 — Bản nháp hỏng hoặc sai cấu trúc (tại bước 3)

Hệ thống bỏ qua bản nháp, hiển thị biểu mẫu mặc định kèm "Không khôi phục được bản nháp" và ghi nhật ký (UC-CHUNG-06); bản nháp lỗi bị xóa khi người dùng lưu nháp mới.

### E6 — Xóa bản nháp khi lưu hồ sơ thất bại (tại bước 8)

Nếu kiểm tra khi lưu hoặc trình báo lỗi, bản nháp không bị xóa và biểu mẫu giữ nguyên giá trị đã nhập; chỉ xóa sau khi hồ sơ chính thức ghi thành công.

## Quy tắc bảo mật và dữ liệu

- Bản nháp chỉ đọc và ghi được bởi người sở hữu; mọi truy vấn kiểm tra người dùng từ phiên đăng nhập, không nhận mã người dùng từ phía máy khách.
- Dữ liệu nháp được xử lý như dữ liệu hồ sơ: không ghi nội dung nháp vào nhật ký, chỉ ghi sự kiện (tạo, khôi phục, xóa, quá hạn) kèm loại hồ sơ và mã bản nháp.
- Đăng xuất xóa bản tạm tại trình duyệt, không xóa bản nháp ở máy chủ.
- Khi tài khoản bị vô hiệu hóa, bản nháp được giữ đến hết hạn rồi dọn cùng lịch chung.
- Hệ thống không dựa vào bản nháp để quyết định quyền hay trạng thái của bất kỳ hồ sơ chính thức nào.
