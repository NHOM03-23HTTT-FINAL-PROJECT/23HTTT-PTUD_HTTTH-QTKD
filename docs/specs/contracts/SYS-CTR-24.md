# SYS-CTR-24 – Xử lý hợp đồng không được gia hạn

## Tác nhân

Nhân viên Kinh doanh phụ trách hợp đồng. Hệ thống (tác vụ xét hết hiệu lực hằng ngày). Phòng Khai thác và Phòng Kế toán nhận thông báo.

## Mục tiêu

Ghi nhận việc hợp đồng không được gia hạn và chuyển hợp đồng sang Hết hiệu lực đúng ngày kết thúc, để các bộ phận liên quan ngừng áp dụng hợp đồng đúng thời điểm. (US-CTR-27 – Xử lý hợp đồng không được gia hạn)

## Kích hoạt

Người dùng chọn "Ghi nhận không gia hạn" trên trang chi tiết hợp đồng; hoặc Trưởng phòng không chấp thuận đề xuất gia hạn (SYS-CTR-23 A3); hoặc tác vụ hằng ngày phát hiện hợp đồng đã qua ngày kết thúc.

## Tiền điều kiện

Người dùng đã đăng nhập và là người phụ trách hợp đồng. Hợp đồng đang Có hiệu lực.

## Hậu điều kiện

Tình trạng gia hạn của hợp đồng là Không gia hạn, kèm lý do, ngày ghi nhận và người ghi nhận. Phòng Khai thác và Phòng Kế toán nhận thông báo kết thúc hợp đồng; hệ thống lưu người nhận và thời điểm gửi. Từ ngày sau ngày kết thúc, hợp đồng chưa có phụ lục gia hạn Có hiệu lực chuyển Hết hiệu lực. Hệ thống không kéo dài hiệu lực hợp đồng dựa trên đề xuất gia hạn hoặc phụ lục chưa ký xong.

## Dòng cơ bản

Người dùng chọn "Ghi nhận không gia hạn". Hệ thống kiểm tra quyền và trạng thái hợp đồng. Hệ thống hiển thị hộp thoại gồm lý do (Khách hàng không có nhu cầu gia hạn hoặc Khác), ngày khách hàng thông báo, ghi chú và danh sách bộ phận sẽ được thông báo. Người dùng nhập thông tin và chọn "Xác nhận". Hệ thống kiểm tra thông tin; nếu có đề xuất gia hạn đang xử lý, hệ thống đóng đề xuất đó với lý do tương ứng. Hệ thống lưu tình trạng Không gia hạn, ghi lịch sử hợp đồng. Hệ thống gửi thông báo kết thúc hợp đồng cho Trưởng phòng Khai thác, nhân viên Khai thác đang phụ trách các khu vực của hợp đồng và Phòng Kế toán. Nội dung gồm hợp đồng, khách hàng, ngày kết thúc, các khu vực và dịch vụ, yêu cầu ngừng ghi nhận sản lượng sau ngày kết thúc và chốt thanh toán kỳ cuối. Hệ thống lưu người nhận và thời điểm gửi. Hệ thống thông báo "Đã ghi nhận không gia hạn" và hiển thị tình trạng trên trang chi tiết hợp đồng. Hằng ngày lúc 00:00, hệ thống xét các hợp đồng Có hiệu lực có ngày kết thúc hiện hành trước ngày hiện tại và chưa có phụ lục gia hạn Có hiệu lực. Hệ thống chuyển các hợp đồng đó sang Hết hiệu lực, ghi lịch sử với người thực hiện là Hệ thống và thông báo cho người phụ trách và Trưởng phòng Kinh doanh. Nếu hợp đồng chưa có thông báo kết thúc ở bước 7, hệ thống gửi thông báo đó. Từ thời điểm này, hợp đồng chỉ xem; không ghi nhận được sản lượng có ngày thực hiện sau ngày kết thúc và không chọn được hợp đồng cho giao dịch mới. Use Case kết thúc.

## Dòng thay thế

**A1 — Trưởng phòng không chấp thuận gia hạn (bước 1)** Từ SYS-CTR-23 A3, hệ thống tự ghi nhận lý do "Trưởng phòng không chấp thuận gia hạn" kèm ý kiến của Trưởng phòng, rồi tiếp tục bước 6. **A2 — Khách hàng đổi ý trước ngày kết thúc (sau bước 8)** Người phụ trách có thể lập đề xuất gia hạn mới (SYS-CTR-23). Khi đề xuất được gửi, tình trạng Không gia hạn được thay bằng Đang đề xuất và lịch sử vẫn giữ lần ghi nhận trước. **A3 — Phụ lục gia hạn chưa ký xong khi đến hạn (bước 9)** Hệ thống vẫn chuyển hợp đồng sang Hết hiệu lực; phụ lục chưa có hiệu lực không làm kéo dài hợp đồng. Người phụ trách được thông báo để báo cáo Trưởng phòng hướng xử lý. **A4 — Tiếp tục hợp tác sau khi hết hiệu lực (sau bước 11)** Người phụ trách chọn "Lập hợp đồng mới" trên hợp đồng Hết hiệu lực. Hệ thống thực hiện chức năng tạo hợp đồng (SYS-CTR-01) với khách hàng, dịch vụ và khu vực sao chép từ hợp đồng cũ, ghi liên kết "Tiếp nối hợp đồng <mã>". Hợp đồng cũ giữ nguyên Hết hiệu lực. **A5 — Gửi lại thông báo kết thúc (sau bước 8)** Người phụ trách chọn "Gửi lại thông báo"; hệ thống gửi lại và lưu thêm một lần gửi.

## Dòng ngoại lệ

**E1 — Không có quyền (bước 2)** Hệ thống từ chối và thông báo không đủ quyền. Use Case kết thúc. **E2 — Hợp đồng không ở trạng thái Có hiệu lực (bước 2)** Hệ thống hiển thị trạng thái hiện tại và không ghi nhận. **E3 — Đã có phụ lục gia hạn Có hiệu lực (bước 2, 9)** Hệ thống không cho ghi nhận không gia hạn và không chuyển Hết hiệu lực; hợp đồng dùng ngày kết thúc mới. **E4 — Thiếu thông tin (bước 4)** Hệ thống chỉ rõ trường còn thiếu; người dùng bổ sung và xác nhận lại. **E5 — Không thể gửi thông báo (bước 7)** Hệ thống vẫn lưu tình trạng Không gia hạn, đánh dấu thông báo chưa gửi được và cho phép "Gửi lại thông báo". **E6 — Tác vụ hằng ngày lỗi (bước 9, 10)** Hệ thống ghi lỗi, không chuyển dở dang hợp đồng nào và chạy lại ở lần kế tiếp; hợp đồng vẫn được xét theo ngày kết thúc thực tế.
