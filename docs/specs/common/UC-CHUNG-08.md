# UC-CHUNG-08 – Tự động lưu nháp và khôi phục hồ sơ đang nhập dở

## Mô tả

Use case quy định cách hệ thống tự động lưu những thông tin người dùng đang nhập khi tạo hoặc chỉnh sửa hồ sơ (khách hàng, hợp đồng, bảng giá, bảng thanh toán, khu vực) và khôi phục lại khi người dùng mở lại đúng loại hồ sơ đó, để không mất dữ liệu khi người dùng rời màn hình, mất mạng, hết phiên hoặc máy tắt đột ngột. Bản nháp được lưu ở máy chủ, chấp nhận thiếu trường bắt buộc, và chưa phải hồ sơ chính thức cho đến khi người dùng chủ động lưu hoặc trình.

## Tác nhân

Nhân viên Kinh doanh (khách hàng, hợp đồng, bảng giá), Nhân viên Kế toán (bảng thanh toán), Nhân viên/Trưởng phòng Khai thác (khu vực); áp dụng cho mọi vai trò được quyền tạo hoặc sửa loại hồ sơ tương ứng

## Độ ưu tiên

Cao

## Kích hoạt

Người dùng mở màn hình tạo mới hoặc chỉnh sửa hồ sơ và bắt đầu nhập thông tin; hoặc mở lại màn hình tạo mới khi đã có bản nháp chưa hoàn tất.

## Tiền điều kiện

Người dùng đã đăng nhập (UC-CHUNG-01), phiên còn hiệu lực và có quyền tạo hoặc sửa loại hồ sơ đang nhập. Ở chế độ chỉnh sửa, hồ sơ đang ở trạng thái cho phép sửa theo quy định của loại hồ sơ đó.

## Hậu điều kiện

Thành công: Mọi trường người dùng đã nhập (kể cả trường rỗng một phần, dòng dữ liệu chưa đủ cột) được lưu vào bản nháp của người dùng sau tối đa 5 giây kể từ lần thay đổi cuối. Khi người dùng mở lại đúng loại hồ sơ (và đúng hồ sơ ở chế độ chỉnh sửa), biểu mẫu hiển thị lại đúng các giá trị đã lưu cùng thời điểm lưu gần nhất; người dùng chọn tiếp tục hoặc bỏ bản nháp. Bản nháp không tạo mã hồ sơ chính thức, không xuất hiện trong danh sách hay danh mục chọn của hồ sơ chính thức, không kích hoạt thông báo, quy trình duyệt hay kiểm tra nghiệp vụ. Khi người dùng lưu hoặc trình hồ sơ thành công, bản nháp tương ứng bị xóa. Thất bại: Khi không lưu được lên máy chủ, giá trị vẫn được giữ tạm ở trình duyệt của người dùng và đồng bộ lại khi kết nối được khôi phục; người dùng thấy trạng thái "Chưa lưu được nháp".

## Dòng cơ bản

Người dùng mở màn hình tạo mới (hoặc chỉnh sửa) một loại hồ sơ. Hệ thống kiểm tra quyền và, với chế độ chỉnh sửa, trạng thái của hồ sơ. Hệ thống tìm bản nháp của người dùng theo (loại hồ sơ, chế độ, mã hồ sơ gốc) trên máy chủ và ở trình duyệt, chọn bản mới hơn còn hạn. Không có bản nháp: hệ thống hiển thị biểu mẫu trống (tạo mới) hoặc điền giá trị hiện có của hồ sơ (chỉnh sửa). Người dùng nhập thông tin vào biểu mẫu. Hệ thống theo quy tắc "Thời điểm tự động lưu" gửi dữ liệu biểu mẫu lên máy chủ, ghi đè bản nháp và tăng phiên bản nháp. Hệ thống hiển thị "Đã lưu nháp lúc <giờ>"; người dùng tiếp tục nhập, quay lại bước 6. Người dùng hoàn tất và chọn "Lưu" hoặc "Trình duyệt" theo quy trình của từng loại hồ sơ; hệ thống kiểm tra đầy đủ, ghi hồ sơ chính thức rồi xóa bản nháp. Kết thúc use case.

## Dòng thay thế

A1 — Mở lại khi đã có bản nháp (tại bước 3–4) Hệ thống điền ngay các giá trị đã lưu vào chính biểu mẫu hiện có, kèm một dòng thông báo nhỏ trên biểu mẫu: "Đã khôi phục bản nháp lưu lúc <ngày giờ>" và liên kết "Bỏ bản nháp" (sau khi xác nhận, xóa bản nháp và trả biểu mẫu về trống hoặc giá trị hiện có của hồ sơ). Không có lỗi nào được đánh dấu cho đến khi người dùng lưu hoặc trình. Bản nháp máy chủ cũng được khôi phục khi mở từ máy khác. Không thêm màn hình, tab hay thẻ danh sách mới. A2 — Lưu hồ sơ khi còn thiếu thông tin (tại bước 8) Người dùng dùng nút lưu sẵn có của biểu mẫu tạo mới; hệ thống chỉ kiểm tra các trường tối thiểu để định danh hồ sơ theo quy định của từng loại (khách hàng: tên; hợp đồng: khách hàng; bảng giá: khách hàng; bảng thanh toán: hợp đồng; khu vực: các trường bắt buộc hiện có), cấp mã, tạo hồ sơ chính thức, lưu các trường còn lại kể cả khi rỗng và xóa bản nháp tự động. Khu vực không có trạng thái Nháp nên vẫn phải đủ trường bắt buộc khi tạo. Các kiểm tra còn lại thực hiện khi trình duyệt hoặc chuyển bước nghiệp vụ tiếp theo. A3 — Mất mạng, máy tắt đột ngột hoặc đóng trình duyệt (tại bước 6) Hệ thống giữ giá trị ở trình duyệt, hiển thị "Chưa lưu được nháp, đang thử lại" và tự thử lại (5, 15, 30 giây rồi mỗi 60 giây); việc nhập không bị chặn. Sau khi tắt máy, lần lưu thành công gần nhất ở máy chủ cùng phần còn trong trình duyệt được khôi phục theo A1. A4 — Giá trị đã chọn hoặc dòng nhập không còn hợp lệ (tại bước 4) Khách hàng, hợp đồng, khu vực (kể cả khu vực cha) hoặc bảng giá đã chọn nay bị tạm ngưng, đã hủy, không còn quyền xem hoặc không tồn tại: hệ thống bỏ riêng lựa chọn đó, giữ các trường khác và báo "Một số lựa chọn trong bản nháp không còn hợp lệ, vui lòng chọn lại" kèm tên trường. Các dòng danh sách (giá, dịch vụ, điều chỉnh) được lưu theo thứ tự kể cả dòng chưa đủ cột; dòng đã xóa không được lưu. A5 — Chỉnh sửa hồ sơ đã có (tại bước 3–4) Bản nháp gồm các thay đổi chưa lưu và phiên bản hồ sơ gốc lúc bắt đầu sửa. Hồ sơ gốc không đổi thì khôi phục như A1; hồ sơ gốc đã đổi thì xem E3.

## Dòng ngoại lệ

E1 — Phiên hết hạn khi đang nhập (tại bước 6) Hệ thống giữ giá trị ở trình duyệt, chuyển đến đăng nhập (UC-CHUNG-01); sau khi đăng nhập lại bằng đúng tài khoản, mở lại biểu mẫu và khôi phục theo A1. Nếu đăng nhập bằng tài khoản khác, bản tạm trong trình duyệt của tài khoản cũ không được dùng và bị xóa. E2 — Hai tab hoặc hai máy cùng nhập một biểu mẫu (tại bước 6) Mỗi lần lưu gửi kèm Phiên bản nháp. Nếu phiên bản trên máy chủ đã mới hơn, hệ thống không ghi đè, hiển thị "Bản nháp này đã được cập nhật ở nơi khác" kèm hai nút "Dùng bản mới nhất" và "Giữ bản của tôi" (ghi đè sau khi xác nhận). E3 — Hồ sơ gốc đã đổi hoặc không còn sửa được (tại A5) Hồ sơ đã được người khác sửa, đã chuyển sang trạng thái không cho sửa (đã trình, đã duyệt, đã hủy...) hoặc không còn quyền: hệ thống không áp bản nháp lên hồ sơ, hiển thị "Hồ sơ đã thay đổi sau khi bạn lưu nháp" và cho xem các giá trị đã nhập để sao chép, kèm nút "Bỏ bản nháp". Hồ sơ gốc không bị thay đổi. E4 — Không còn quyền với loại hồ sơ (tại bước 2–3) Hệ thống không mở biểu mẫu và không khôi phục; bản nháp được giữ đến hết hạn để người dùng lấy lại nếu quyền được cấp lại. E5 — Bản nháp vượt giới hạn (tại bước 6) Vượt 1 MB hoặc có trường vượt giới hạn: hệ thống không lưu lần đó, hiển thị "Dữ liệu nháp quá lớn, không thể tự động lưu" và giữ bản nháp cuối cùng đã lưu; người dùng vẫn nhập và lưu hồ sơ bình thường. E6 — Bản nháp hỏng hoặc sai cấu trúc (tại bước 3) Hệ thống bỏ qua bản nháp, hiển thị biểu mẫu mặc định kèm "Không khôi phục được bản nháp" và ghi nhật ký (UC-CHUNG-06); bản nháp lỗi bị xóa khi người dùng lưu nháp mới. E7 — Đã đạt giới hạn số bản nháp (tại bước 6) Mỗi người dùng có tối đa 20 bản nháp chỉnh sửa còn hạn (không tính tạo mới). Khi vượt, hệ thống xóa bản có thời điểm cập nhật cũ nhất; không chặn nhập. E8 — Xóa bản nháp khi lưu hồ sơ thất bại (tại bước 8) Nếu kiểm tra khi lưu hoặc trình báo lỗi, bản nháp không bị xóa và biểu mẫu giữ nguyên giá trị đã nhập; chỉ xóa sau khi hồ sơ chính thức ghi thành công.
