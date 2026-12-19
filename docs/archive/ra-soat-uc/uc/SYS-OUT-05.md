@title SYS-OUT-05 – Tra cứu sản lượng theo quyền
@row Tên UC
Tra cứu sản lượng theo quyền
@row Use case ID
SYS-OUT-05
@row Mô tả
Cho phép người dùng tìm và xem sản lượng, tình trạng kỳ và chứng từ liên quan trong phạm vi được cấp để theo dõi và đối soát.
@row Actor
Nhân viên Khai thác trong phạm vi được phân công hoặc được cấp quyền tra cứu. Trưởng phòng Khai thác trong phạm vi phòng ban quản lý. Kế toán và các bộ phận liên quan trong phạm vi quyền được cấp.
@row Độ ưu tiên
Cao
@row Trigger
Người dùng mở chức năng Tra cứu sản lượng hoặc mở liên kết đến chi tiết bản ghi.
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền tra cứu. Bản ghi hoặc chứng từ được yêu cầu thuộc phạm vi dữ liệu người dùng được phép xem.
@row Hậu điều kiện
Hệ thống trả danh sách hoặc chi tiết và chứng từ phù hợp với tiêu chí và quyền hiện hành. Tra cứu giữ nguyên dữ liệu, phiên bản và trạng thái kỳ.
@row Luồng cơ bản
Người dùng mở màn hình Tra cứu sản lượng. Hệ thống xác định phạm vi theo quyền tra cứu, phân công hoặc phòng ban quản lý và chỉ hiển thị các giá trị lọc phù hợp. Người dùng chọn một hoặc nhiều tiêu chí gồm khách hàng, hợp đồng, loại dịch vụ, khu vực, khoảng thời gian hoặc trạng thái khóa kỳ rồi thực hiện tra cứu. Hệ thống áp dụng phạm vi quyền và bộ lọc trước khi trả kết quả. Danh sách hiển thị số lượng, đơn vị, kỳ, nguồn, tình trạng xác nhận của dòng và tình trạng khóa của kỳ. Dòng cũ thiếu xác nhận hiển thị Chưa xác nhận. Người dùng chọn một bản ghi. Hệ thống kiểm tra lại quyền trước khi hiển thị chi tiết khách hàng, hợp đồng, dịch vụ, khu vực nếu có, số lượng, đơn vị, thời điểm phát sinh, kỳ, nguồn, chứng từ và yêu cầu đối soát liên quan trong phạm vi được xem. Người dùng quay lại danh sách để tiếp tục tra cứu.
@row Luồng thay thế
**A1 · Không có kết quả trong phạm vi và tiêu chí đã chọn (bước 3)**. Hệ thống thông báo không có dữ liệu và cho phép đổi hoặc xóa bộ lọc.
**A2 · Dữ liệu thuộc kỳ chưa khóa (bước 3-4)**. Hệ thống hiển thị rõ tình trạng chưa khóa để người dùng nhận biết số liệu chưa được chốt cho thanh toán.
**A3 · Mở chi tiết từ liên kết trực tiếp (bước 1)**. Hệ thống áp dụng kiểm tra quyền và phạm vi như bước 4 trước khi hiển thị.
@row Luồng ngoại lệ
**E1 · Bản ghi hoặc chứng từ ngoài phạm vi, hoặc quyền đã thay đổi (bước 1-4)**. Hệ thống từ chối truy cập và không tiết lộ thông tin vượt quyền.
**E2 · Bản ghi hoặc chứng từ không còn khả dụng (bước 4)**. Hệ thống thông báo không thể mở mục đã chọn và cho phép quay lại danh sách.
**E3 · Không tải được dữ liệu (bước 3-4)**. Hệ thống báo lỗi tải và cho phép thử lại với cùng tiêu chí.
