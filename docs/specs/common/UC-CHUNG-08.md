# UC-CHUNG-08 — Tự động lưu nháp và khôi phục hồ sơ đang nhập dở

| Mục | Nội dung |
|---|---|
| Tên UC | Tự động lưu nháp và khôi phục hồ sơ đang nhập dở |
| Use case ID | UC-CHUNG-08 |
| Mô tả | Use case quy định cách hệ thống tự động lưu những thông tin người dùng đang nhập khi tạo hoặc chỉnh sửa hồ sơ (khách hàng, hợp đồng, bảng giá, bảng thanh toán, khu vực) và khôi phục lại khi người dùng mở lại đúng loại hồ sơ đó, để không mất dữ liệu khi người dùng rời màn hình, mất mạng, hết phiên hoặc máy tắt đột ngột. Bản nháp được lưu ở máy chủ, chấp nhận thiếu trường bắt buộc, và chưa phải hồ sơ chính thức cho đến khi người dùng chủ động lưu hoặc trình. |
| Actor | Nhân viên Kinh doanh (khách hàng, hợp đồng, bảng giá), Nhân viên Kế toán (bảng thanh toán), Nhân viên/Trưởng phòng Khai thác (khu vực); áp dụng cho mọi vai trò được quyền tạo hoặc sửa loại hồ sơ tương ứng |
| Độ ưu tiên | Cao |
| Trigger | Người dùng mở màn hình tạo mới hoặc chỉnh sửa hồ sơ và bắt đầu nhập thông tin; hoặc mở lại màn hình tạo mới khi đã có bản nháp chưa hoàn tất. |

## Phạm vi

| Loại hồ sơ | Chế độ tạo mới | Chế độ chỉnh sửa | Trạng thái nghiệp vụ của hồ sơ nháp |
|---|---|---|---|
| Khách hàng | Có | Có (hồ sơ còn sửa được) | Nháp |
| Hợp đồng | Có | Có (Nháp, Yêu cầu chỉnh sửa) | Nháp (Draft) |
| Bảng giá | Có | Có (Dự thảo, Yêu cầu chỉnh sửa) | Dự thảo (Draft) |
| Bảng thanh toán | Có | Có (Nháp, Đã tính tiền, Đã đối soát, Yêu cầu sửa) | Nháp |
| Khu vực | Có | Có (cập nhật thông tin khu vực) | Không có trạng thái Nháp; chỉ có bản nháp tự động, khu vực chỉ được tạo khi người dùng chọn "Tạo khu vực" |

Không áp dụng cho các thao tác nhập ý kiến duyệt, lý do từ chối, cập nhật ký kết, đăng nhập và các biểu mẫu tìm kiếm, lọc.

## Tiền điều kiện

1. Người dùng đã đăng nhập (UC-CHUNG-01), phiên còn hiệu lực và có quyền tạo hoặc sửa loại hồ sơ đang nhập.
2. Ở chế độ chỉnh sửa, hồ sơ đang ở trạng thái cho phép sửa theo quy định của loại hồ sơ đó.

## Hậu điều kiện

Thành công:

- Mọi trường người dùng đã nhập (kể cả trường rỗng một phần, dòng dữ liệu chưa đủ cột) được lưu vào bản nháp của người dùng sau tối đa 5 giây kể từ lần thay đổi cuối.
- Khi người dùng mở lại đúng loại hồ sơ (và đúng hồ sơ ở chế độ chỉnh sửa), biểu mẫu hiển thị lại đúng các giá trị đã lưu cùng thời điểm lưu gần nhất; người dùng chọn tiếp tục hoặc bỏ bản nháp.
- Bản nháp không tạo mã hồ sơ chính thức, không xuất hiện trong danh sách hay danh mục chọn của hồ sơ chính thức, không kích hoạt thông báo, quy trình duyệt hay kiểm tra nghiệp vụ.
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
| Khu vực | Mã, tên, cấp (Cảng, Bến/Bãi, Ô), khu vực cha, diện tích, sức chứa, địa chỉ đã tìm và vị trí ghim trên bản đồ, ghi chú |

Không lưu vào bản nháp: tệp đính kèm chưa tải lên xong (chỉ lưu tên và trạng thái "cần chọn lại"), mật khẩu, chữ ký, kết quả tính tiền hoặc số liệu do hệ thống tự tính (được tính lại khi mở). Giá trị chọn từ danh mục (khách hàng, hợp đồng, khu vực) được lưu theo mã; nếu đối tượng không còn hợp lệ khi khôi phục thì xóa lựa chọn đó (xem A4).

**Quy tắc về trường thiếu**

- Bản nháp không áp dụng kiểm tra trường bắt buộc, định dạng hay quy tắc nghiệp vụ; mọi trường đều được phép rỗng hoặc sai định dạng.
- Chỉ ràng buộc: tổng kích thước bản nháp không quá 1 MB, mỗi trường văn bản không vượt giới hạn chung của hệ thống, và dữ liệu phải thuộc đúng loại hồ sơ (không chứa trường lạ).
- Tối thiểu để tạo bản nháp: người dùng đã nhập ít nhất một trường có giá trị. Biểu mẫu mới mở, chưa nhập gì, không tạo bản nháp.

**Lưu ở cơ sở dữ liệu**

Bản nháp được lưu trong một bảng riêng, tách khỏi bảng hồ sơ chính để các bảng chính vẫn giữ nguyên ràng buộc bắt buộc:

| Cột | Ý nghĩa |
|---|---|
| Mã bản nháp | Khóa chính |
| Người dùng | Người sở hữu |
| Loại hồ sơ | Customer, Contract, PriceList, PaymentSheet, Area |
| Chế độ | Tạo mới hoặc Chỉnh sửa |
| Mã hồ sơ gốc | Chỉ có khi chỉnh sửa; rỗng khi tạo mới |
| Dữ liệu biểu mẫu | Nội dung các trường dạng JSON, cho phép trường thiếu |
| Phiên bản hồ sơ gốc | Dấu phiên bản của hồ sơ khi bắt đầu sửa, dùng phát hiện xung đột |
| Phiên bản nháp | Số tăng dần mỗi lần lưu, dùng chống ghi đè do nhiều tab |
| Thời điểm tạo, cập nhật, hết hạn | Phục vụ khôi phục và dọn dẹp |

Ràng buộc duy nhất: (Người dùng, Loại hồ sơ, Mã hồ sơ gốc), với tạo mới thì Mã hồ sơ gốc rỗng.

Khi người dùng chọn nút lưu sẵn có trên biểu mẫu tạo mới, hệ thống tạo hồ sơ chính thức trạng thái Nháp theo đúng quy định của loại hồ sơ (UC-CTR-01, UC-PRC-01 và tương đương), lúc đó mới áp dụng các kiểm tra tối thiểu để cấp mã; xem A2.

**Thời điểm tự động lưu**

- Sau mỗi lần thay đổi giá trị, hệ thống chờ 2 giây không có thay đổi mới rồi gửi bản nháp (gộp nhiều thay đổi thành một lần lưu).
- Ngoài ra lưu ngay khi: rời một trường để sang bước hoặc tab khác của biểu mẫu, chuyển tab trình duyệt, đóng hoặc tải lại trang (gửi bằng cơ chế gửi nền), và mỗi 30 giây khi còn thay đổi chưa lưu.
- Tại mỗi lần lưu, hệ thống ghi đè bản nháp hiện có của người dùng, không tạo thêm bản mới, và hiển thị "Đã lưu nháp lúc <giờ>" trên biểu mẫu.

**Thời hạn giữ**

- Bản nháp tạo mới giữ 30 ngày kể từ lần cập nhật cuối; bản nháp chỉnh sửa giữ 14 ngày; mỗi lần lưu làm mới thời hạn.
- Hệ thống dọn các bản nháp quá hạn theo lịch hằng ngày; trước khi xóa không thông báo. Khi mở lại một bản nháp đã quá hạn mà chưa được dọn, vẫn coi là hết hạn và không khôi phục.

**Phân biệt với hồ sơ ở trạng thái Nháp**

| | Bản nháp tự động (UC này) | Hồ sơ trạng thái Nháp |
|---|---|---|
| Có mã hồ sơ | Không | Có |
| Có trong danh sách, tìm kiếm, báo cáo | Không | Có |
| Người khác thấy | Không | Theo phạm vi quyền của hồ sơ |
| Kiểm tra bắt buộc | Không | Theo từng loại hồ sơ tại thời điểm lưu |
| Hiện ở "Hồ sơ chờ tôi xử lý" | Không | Có (UC-CHUNG-07) |
| Tạo thông báo hoặc quy trình | Không | Không, đến khi trình |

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

Người dùng dùng nút lưu sẵn có của biểu mẫu tạo mới; hệ thống chỉ kiểm tra các trường tối thiểu để định danh hồ sơ theo quy định của từng loại (khách hàng: tên; hợp đồng: khách hàng; bảng giá: khách hàng; bảng thanh toán: hợp đồng; khu vực: các trường bắt buộc hiện có), cấp mã, tạo hồ sơ chính thức, lưu các trường còn lại kể cả khi rỗng và xóa bản nháp tự động. Khu vực không có trạng thái Nháp nên vẫn phải đủ trường bắt buộc khi tạo. Các kiểm tra còn lại thực hiện khi trình duyệt hoặc chuyển bước nghiệp vụ tiếp theo.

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

### E5 — Bản nháp vượt giới hạn (tại bước 6)

Vượt 1 MB hoặc có trường vượt giới hạn: hệ thống không lưu lần đó, hiển thị "Dữ liệu nháp quá lớn, không thể tự động lưu" và giữ bản nháp cuối cùng đã lưu; người dùng vẫn nhập và lưu hồ sơ bình thường.

### E6 — Bản nháp hỏng hoặc sai cấu trúc (tại bước 3)

Hệ thống bỏ qua bản nháp, hiển thị biểu mẫu mặc định kèm "Không khôi phục được bản nháp" và ghi nhật ký (UC-CHUNG-06); bản nháp lỗi bị xóa khi người dùng lưu nháp mới.

### E7 — Đã đạt giới hạn số bản nháp (tại bước 6)

Mỗi người dùng có tối đa 20 bản nháp chỉnh sửa còn hạn (không tính tạo mới). Khi vượt, hệ thống xóa bản có thời điểm cập nhật cũ nhất; không chặn nhập.

### E8 — Xóa bản nháp khi lưu hồ sơ thất bại (tại bước 8)

Nếu kiểm tra khi lưu hoặc trình báo lỗi, bản nháp không bị xóa và biểu mẫu giữ nguyên giá trị đã nhập; chỉ xóa sau khi hồ sơ chính thức ghi thành công.

## Quy tắc bảo mật và dữ liệu

- Bản nháp chỉ đọc và ghi được bởi người sở hữu; mọi truy vấn kiểm tra người dùng từ phiên đăng nhập, không nhận mã người dùng từ phía máy khách.
- Dữ liệu nháp được xử lý như dữ liệu hồ sơ: không ghi nội dung nháp vào nhật ký, chỉ ghi sự kiện (tạo, khôi phục, xóa, quá hạn) kèm loại hồ sơ và mã bản nháp.
- Đăng xuất xóa bản tạm tại trình duyệt, không xóa bản nháp ở máy chủ.
- Khi tài khoản bị vô hiệu hóa, bản nháp được giữ đến hết hạn rồi dọn cùng lịch chung.
- Hệ thống không dựa vào bản nháp để quyết định quyền hay trạng thái của bất kỳ hồ sơ chính thức nào.
