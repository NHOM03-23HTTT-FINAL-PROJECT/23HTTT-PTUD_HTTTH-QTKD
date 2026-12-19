# SYS-CTR-23 – Đề xuất gia hạn hợp đồng

## Tác nhân

Nhân viên Kinh doanh phụ trách hợp đồng (lập đề xuất). Trưởng phòng Kinh doanh của phòng sở hữu hợp đồng (quyết định).

## Mục tiêu

Ghi nhận phương án gia hạn hợp đồng để Trưởng phòng Kinh doanh quyết định trước khi lập phụ lục gia hạn. (US-CTR-26 – Đề xuất gia hạn hợp đồng)

## Kích hoạt

Người dùng chọn "Đề xuất gia hạn" trên trang chi tiết hợp đồng, hoặc từ một dòng trong danh sách hợp đồng sắp hết hạn (SYS-CTR-22).

## Tiền điều kiện

Người dùng đã đăng nhập và là người phụ trách hợp đồng. Hợp đồng đã ký và đang Có hiệu lực. Hợp đồng không có đề xuất gia hạn khác đang ở trạng thái Nháp, Chờ quyết định, Chờ khách hàng thanh toán hoặc Được chấp thuận chưa có phụ lục gia hạn.

## Hậu điều kiện

Thành công: đề xuất được lưu với mã duy nhất, liên kết hợp đồng; khi gửi, đề xuất chuyển Chờ quyết định và Trưởng phòng nhận thông báo. Quyết định của Trưởng phòng được lưu với người quyết định, thời điểm và ý kiến; tình trạng gia hạn của hợp đồng cập nhật theo bảng trên. Hợp đồng gốc giữ nguyên ngày kết thúc và trạng thái; việc chấp thuận không tự gia hạn hợp đồng. Thất bại: không tạo hoặc không thay đổi đề xuất.

## Dòng cơ bản

Người dùng chọn "Đề xuất gia hạn". Hệ thống kiểm tra quyền, trạng thái hợp đồng và đề xuất đang xử lý. Hệ thống hiển thị biểu mẫu đề xuất gồm: thông tin hợp đồng: mã, tiêu đề, khách hàng, ngày bắt đầu, ngày kết thúc hiện hành, số ngày còn lại; ngày kết thúc mới dự kiến; nội dung điều chỉnh kèm theo: không điều chỉnh, điều chỉnh đơn giá, điều chỉnh điều khoản khác, kèm mô tả; kết quả trao đổi với khách hàng: ngày trao đổi, người liên hệ, nội dung; tình hình công nợ: khách hàng có công nợ quá hạn hay không theo xác nhận của Phòng Kế toán, kèm ghi chú; tài liệu đính kèm (không bắt buộc); các nút "Lưu nháp", "Gửi Trưởng phòng" và "Hủy". Người dùng nhập thông tin và chọn "Gửi Trưởng phòng". Hệ thống kiểm tra: trường bắt buộc; ngày kết thúc mới sau ngày kết thúc hiện hành; hợp đồng vẫn Có hiệu lực và chưa có đề xuất khác đang xử lý. Hệ thống lưu đề xuất ở trạng thái Chờ quyết định, ghi lịch sử và gửi thông báo cho Trưởng phòng Kinh doanh. Trưởng phòng mở đề xuất từ thông báo hoặc trang làm việc; hệ thống hiển thị nội dung đề xuất, thông tin hợp đồng và tình hình thực hiện được phép xem. Trưởng phòng chọn "Chấp thuận gia hạn" và nhập ý kiến (không bắt buộc). Hệ thống kiểm tra quyền và phiên bản đề xuất, lưu quyết định, chuyển đề xuất sang Được chấp thuận và thông báo cho người phụ trách. Người phụ trách chọn "Lập phụ lục gia hạn" trên đề xuất. Hệ thống thực hiện chức năng tạo phụ lục hợp đồng (SYS-CTR-13) với loại điều chỉnh Gia hạn hợp đồng, mốc ngày kết thúc cũ và ngày kết thúc mới lấy từ đề xuất; phụ lục được liên kết với hợp đồng gốc và đề xuất. Nếu đề xuất có điều chỉnh đơn giá hoặc điều khoản khác, các loại điều chỉnh này được chọn sẵn trong cùng phụ lục. Phụ lục đi qua quy trình trình duyệt, phê duyệt và ký như phụ lục khác. Chỉ khi phụ lục ký xong và Có hiệu lực, ngày kết thúc của hợp đồng mới được cập nhật và đề xuất đóng ở trạng thái Đã gia hạn. Use Case kết thúc.

## Dòng thay thế

**A1 — Lưu nháp (bước 4)** Hệ thống lưu đề xuất ở trạng thái Nháp mà không thông báo Trưởng phòng. Người dùng có thể sửa, gửi hoặc hủy nháp sau. **A2 — Khách hàng có công nợ quá hạn (bước 7, 8)** Hệ thống hiển thị cảnh báo công nợ quá hạn và cho Trưởng phòng chọn một trong ba quyết định: tiếp tục gia hạn, yêu cầu thanh toán trước hoặc không gia hạn; ý kiến là bắt buộc. Tiếp tục gia hạn: xử lý như bước 9. Yêu cầu thanh toán trước: đề xuất chuyển Chờ khách hàng thanh toán, kèm hạn thanh toán. Khi Phòng Kế toán xác nhận khách hàng đã thanh toán, người phụ trách ghi nhận và gửi lại; đề xuất trở về Chờ quyết định. Không gia hạn: xử lý như A3. **A3 — Trưởng phòng không chấp thuận (bước 8)** Trưởng phòng chọn "Không chấp thuận" và nhập lý do (bắt buộc). Hệ thống chuyển đề xuất sang Không chấp thuận, thông báo người phụ trách và thực hiện ghi nhận không gia hạn (SYS-CTR-24) với lý do Trưởng phòng không chấp thuận. **A4 — Trưởng phòng trả lại để bổ sung (bước 8)** Trưởng phòng chọn "Yêu cầu bổ sung" và nhập nội dung. Đề xuất trở về Nháp; người phụ trách sửa và gửi lại từ bước 4. **A5 — Người phụ trách rút hoặc hủy đề xuất (trước bước 9)** Người phụ trách chọn "Hủy đề xuất" và nhập lý do; đề xuất đóng ở trạng thái Đã hủy, tình trạng gia hạn trở về Chưa có đề xuất. **A6 — Phụ lục gia hạn không hoàn tất (bước 12)** Nếu phụ lục bị từ chối, bị hủy hoặc chưa ký xong trước ngày kết thúc, hệ thống không coi hợp đồng đã gia hạn; hợp đồng được xử lý theo SYS-CTR-24 khi đến ngày kết thúc.

## Dòng ngoại lệ

**E1 — Không có quyền (bước 2, 9)** Hệ thống từ chối và thông báo không đủ quyền. Trưởng phòng chỉ quyết định đề xuất của phòng mình quản lý. **E2 — Hợp đồng không đủ điều kiện (bước 2, 5)** Hệ thống hiển thị trạng thái hiện tại của hợp đồng; nếu đã có đề xuất đang xử lý, hệ thống hiển thị mã và trạng thái đề xuất đó. Không tạo đề xuất mới. **E3 — Thông tin không hợp lệ (bước 5)** Hệ thống chỉ rõ trường còn thiếu hoặc sai, gồm ngày kết thúc mới không sau ngày kết thúc hiện hành. Người dùng sửa và quay lại bước 4. **E4 — Đề xuất đã thay đổi (bước 9)** Nếu đề xuất đã được quyết định, rút hoặc cập nhật bởi người khác, hệ thống từ chối lưu và yêu cầu tải lại. **E5 — Không thể lưu (bước 6, 9)** Hệ thống thông báo lỗi, giữ nguyên trạng thái trước đó và cho phép thử lại.
