@title SYS-PRC-04 – Đưa bảng giá vào áp dụng theo ngày hiệu lực
@note Nguồn US-PRC-11 – Đưa bảng giá vào áp dụng theo ngày hiệu lực
@row Tên UC
4. Đưa bảng giá vào áp dụng theo ngày hiệu lực
@row Use case ID
SYS-PRC-04
@row Mô tả
Tự động đưa bảng giá đã duyệt vào áp dụng theo ngày hiệu lực và kết quả gửi chính thức. Khi có phiên bản thay thế, hệ thống xác định bảng giá áp dụng cho từng ngày phát sinh sản lượng theo quy tắc PRC-03 và PRC-04.
@row Actor
Nhân viên Kinh doanh phụ trách bảng giá.
@row Độ ưu tiên
Cao
@row Trigger
Đến ngày bắt đầu đã duyệt. Nếu ngày bắt đầu đã đến, use case được kích hoạt khi SYS-PRC-03 ghi đủ nhật ký gửi thành công cho khách hàng và Phòng Kế toán.
@row Tiền điều kiện
Bảng giá đã được Ban Giám đốc phê duyệt theo SYS-PRC-12, đang ở trạng thái Đã duyệt và có ngày bắt đầu, ngày kết thúc đã được phê duyệt. Nếu là phiên bản mới, hệ thống xác định được bảng giá cần thay thế.
@row Hậu điều kiện
Khi đủ điều kiện, bảng giá chuyển sang Đang áp dụng (Effective) hoặc Hết hiệu lực (Expired) tùy ngày xử lý. Hệ thống ghi khoảng áp dụng của các phiên bản để tra đơn giá theo ngày phát sinh sản lượng. Với mỗi hợp đồng, loại dịch vụ và khu vực thực hiện nếu có, mỗi ngày có tối đa một mức giá áp dụng. Bảng giá Bị thay thế hoặc Hết hiệu lực vẫn được dùng cho sản lượng phát sinh trong khoảng áp dụng đã ghi nhận. Khách hàng và Phòng Kế toán được thông báo khi bảng giá có hiệu lực, hết hiệu lực hoặc thay thế bảng giá cũ. Các bảng thanh toán đã lập tiếp tục dùng đơn giá đã lưu theo PAY-03 cho đến khi được xử lý theo quy trình tương ứng.
@row Dòng cơ bản
Hệ thống đọc trạng thái và các ngày hiệu lực đã duyệt của bảng giá hoặc phiên bản. Nếu đã có kết quả xử lý, thực hiện A1.2. Nếu chưa đến ngày bắt đầu, thực hiện A1.1. Hệ thống kiểm tra nhật ký gửi thành công riêng cho khách hàng và Phòng Kế toán theo SYS-PRC-03. Cả hai nhật ký phải tham chiếu đúng phiên bản đã duyệt. Nhật ký gửi thành công là căn cứ hoàn tất việc gửi. Nếu thiếu nhật ký, xử lý theo A2. Hệ thống xác định ngày xử lý có nằm trong khoảng ngày đã duyệt hay không. Nếu đã qua ngày kết thúc, thực hiện A3 sau khi hoàn tất kiểm tra ở bước 4. Hệ thống kiểm tra lại trạng thái, nhật ký gửi và các khoảng áp dụng theo hợp đồng, loại dịch vụ và khu vực thực hiện nếu có. Nếu bản liền trước trong chuỗi tạo theo SYS-PRC-05 bắt đầu sớm hơn bản mới, hệ thống kiểm tra khoảng áp dụng của bản đó. Nếu còn chờ kết quả của bản liền trước, xử lý theo A4.1. Nếu trùng với bảng giá khác ngoài các phiên bản được thay thế hợp lệ, xử lý theo A4.2. Hệ thống ghi thời điểm có đủ hai nhật ký gửi, lưu khoảng áp dụng theo ngày đã duyệt và chuyển bảng giá sang Đang áp dụng. Nếu có bảng giá bị thay thế, hệ thống chuyển bản cũ sang Bị thay thế trong cùng lần lưu. Ngày áp dụng cuối của bản cũ là mốc đến trước giữa ngày kết thúc của bản cũ và ngày liền trước ngày bắt đầu của bản mới. Trường hợp cùng ngày bắt đầu, bản cũ đã hết hiệu lực hoặc lượt xử lý khác đã ghi kết quả lần lượt xử lý theo A5.1, A5.2 hoặc A5.3. Hệ thống hiển thị trạng thái, khoảng ngày áp dụng và bảng giá bị thay thế nếu có trên màn hình chi tiết bảng giá, đồng thời gửi email thông báo kết quả cho khách hàng và gửi thông báo nội bộ cho Phòng Kế toán. Nếu việc gửi chính thức theo SYS-PRC-03 hoàn tất sau ngày bắt đầu, hệ thống rà soát các dòng thanh toán bị ảnh hưởng theo A6, kể cả khi bảng giá mới đã chuyển sang Hết hiệu lực. Nhân viên Kinh doanh mở chi tiết bảng giá để kiểm tra trạng thái đã ghi nhận, khoảng ngày áp dụng và bảng giá bị thay thế nếu có.
@row Dòng thay thế
**A1.1 – Chưa đến ngày bắt đầu** Tại bước 1, bảng giá giữ trạng thái Đã duyệt. Hệ thống kiểm tra lại theo lịch vào ngày bắt đầu.
**A1.2 – Bảng giá đã được xử lý** Tại bước 1, hệ thống dùng kết quả đã ghi nhận và kết thúc lượt kiểm tra.
**A2 – Thiếu nhật ký gửi thành công** Tại bước 2, bảng giá giữ trạng thái Đã duyệt, kể cả khi đã qua ngày kết thúc. Hệ thống báo Nhân viên Kinh doanh bên còn thiếu để tiếp tục gửi theo SYS-PRC-03. Trong thời gian chờ, Kế toán tra giá cũ cho những ngày giá đó còn áp dụng. Khi đủ hai nhật ký, hệ thống kiểm tra lại từ bước 1 theo các ngày hiệu lực đã duyệt.
**A3 – Đã qua ngày kết thúc** Khi bước 3 xác định đã qua ngày kết thúc và dữ liệu đạt kiểm tra ở bước 4, hệ thống ghi nhận khoảng áp dụng ở bước 5 và chuyển bảng giá trực tiếp sang Hết hiệu lực. Giá vẫn được dùng cho sản lượng phát sinh trong khoảng áp dụng đã ghi nhận. Tiếp tục bước 6 để thông báo và xử lý theo A6 nếu gửi muộn.
**A4.1 – Bản liền trước chưa xác định được khoảng áp dụng** Tại bước 4, nếu bản liền trước bắt đầu sớm hơn và còn chờ đủ điều kiện áp dụng, bản mới giữ trạng thái Đã duyệt. Khi khoảng áp dụng của bản liền trước được ghi nhận, hệ thống kiểm tra lại bản mới từ bước 1.
**A4.2 – Trùng thời gian áp dụng với bảng giá khác** Tại bước 4, nếu khoảng áp dụng dự kiến trùng với bảng giá cùng đối tượng ngoài các phiên bản được thay thế hợp lệ, hệ thống dừng lần xử lý. Hệ thống chỉ rõ bảng giá, dịch vụ, khu vực nếu có và khoảng ngày trùng để Phòng Kinh doanh rà soát. Nhánh này cũng áp dụng khi xử lý A3.
**A5.1 – Bản liền trước có cùng ngày bắt đầu** Tại bước 5, nếu bản liền trước đã duyệt, có cùng ngày bắt đầu và chưa từng được đưa vào áp dụng, hệ thống chuyển bản đó sang Bị thay thế và loại khỏi tra giá. Bản mới được dùng từ ngày bắt đầu chung. Nếu khoảng áp dụng của một bản cũ hơn còn kéo dài qua mốc này, hệ thống chốt ngày áp dụng cuối của bản đó theo bước 5 hoặc A5.2 tùy trạng thái.
**A5.2 – Bảng giá cũ đã hết hiệu lực** Tại bước 5, bản cũ giữ trạng thái Hết hiệu lực. Ngày áp dụng cuối trong lịch sử là mốc đến trước giữa ngày kết thúc của bản cũ và ngày liền trước ngày bắt đầu của bản mới.
**A5.3 – Lượt xử lý khác đã ghi kết quả** Tại bước 5, nếu một lượt khác đã ghi thành công việc áp dụng và thay thế bảng giá, hệ thống dùng kết quả đã lưu và kết thúc lượt hiện tại. Mỗi lần áp dụng và thay thế chỉ ghi một lần.
**A6 – Gửi muộn và có dòng thanh toán bị ảnh hưởng** Tại bước 6, hệ thống rà các dòng đã tính phí có căn cứ giá thay đổi, kể cả dòng bị thiếu giá do rút ngắn khoảng áp dụng của bản cũ. Cảnh báo nêu dòng sản lượng, ngày phát sinh, đơn giá đã lưu và kết quả tra lại. Phòng Kinh doanh bổ sung căn cứ cho dòng thiếu giá. Kế toán xử lý theo trạng thái bảng thanh toán.• Bảng còn được phép sửa đi theo UC-SYS-09 – Chỉnh sửa bảng thanh toán.• Bảng đang Chờ duyệt đi theo UC-SYS-04 A2.6 để người duyệt hiện tại yêu cầu chỉnh sửa. Sau khi bảng được trả về, Kế toán tiếp tục theo UC-SYS-09.• Bảng Đã duyệt, Đang ký, Ký hoàn tất hoặc Đã phát hành đi theo UC-SYS-07 – Lập yêu cầu chỉnh sửa.
@row Dòng ngoại lệ
**E1 – Lỗi tải bảng giá hoặc các ngày hiệu lực** Tại bước 1, hệ thống ghi nhận lỗi, dừng lần kiểm tra và thử lại từ bước 1 khi tải được dữ liệu.
**E2 – Lỗi truy xuất nhật ký gửi** Tại bước 2, hệ thống dừng kiểm tra khi chưa xác minh được kết quả gửi. Khi truy xuất được nhật ký, hệ thống kiểm tra lại từ bước 2.
**E5 – Lỗi lưu kết quả áp dụng hoặc thay thế** Tại bước 5, hệ thống hoàn tác cả lần lưu và kiểm tra lại từ bước 1 khi có thể xử lý tiếp.
**E6 – Gửi thông báo thất bại** Tại bước 6, hệ thống ghi nhận lượt gửi thất bại theo từng bên nhận và gửi lại thông báo cho bên tương ứng dựa trên kết quả áp dụng đã lưu.
