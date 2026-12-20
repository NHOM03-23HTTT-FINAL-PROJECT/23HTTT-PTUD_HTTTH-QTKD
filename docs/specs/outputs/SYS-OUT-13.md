# SYS-OUT-13 – Tra cứu danh sách và thông tin sản lượng theo quyền hạn

## Mô tả

Tra cứu danh sách, chi tiết và chứng từ sản lượng để theo dõi kỳ, đối soát và kiểm tra dữ liệu trong phạm vi được cấp.

## Tác nhân

Nhân viên Khai thác, Trưởng phòng Khai thác, Nhân viên Kế toán và người dùng từ bộ phận liên quan có quyền tra cứu.

## Độ ưu tiên

Cao

## Kích hoạt

Người dùng chọn Tra cứu sản lượng hoặc mở liên kết đến chi tiết một bản ghi.

## Tiền điều kiện

Người dùng đã đăng nhập và được cấp quyền tra cứu sản lượng. Mỗi truy vấn danh sách, chi tiết hoặc chứng từ chịu kiểm tra phạm vi theo quyền hiện hành.

## Hậu điều kiện

Hệ thống hiển thị kết quả, chi tiết và chứng từ phù hợp với phạm vi truy cập và tiêu chí đã chọn. Tra cứu giữ nguyên bản ghi, phiên bản dữ liệu và trạng thái kỳ.

## Dòng cơ bản

Hệ thống xác định phạm vi tra cứu. Nhân viên Khai thác xem theo phân công hoặc quyền được cấp. Trưởng phòng Khai thác xem trong phạm vi phòng ban quản lý. Kế toán và các bộ phận liên quan xem trong phạm vi được cấp. Người dùng chọn một hoặc nhiều bộ lọc theo khách hàng, hợp đồng, loại dịch vụ, khu vực, khoảng thời gian hoặc trạng thái khóa kỳ, sau đó chọn Tra cứu. Hệ thống áp dụng quyền và bộ lọc trước khi trả kết quả. Mỗi dòng hiển thị số lượng, đơn vị, kỳ, nguồn, tình trạng xác nhận của dòng và tình trạng khóa của kỳ. Dòng cũ thiếu xác nhận hiển thị Chưa xác nhận. Người dùng chọn bản ghi. Hệ thống kiểm tra lại quyền trước khi hiển thị thông tin chi tiết, chứng từ và yêu cầu đối soát liên quan được phép xem. Khi người dùng mở chứng từ, hệ thống kiểm tra phạm vi của bản ghi và quyền truy cập chứng từ. Người dùng có thể quay lại danh sách để tiếp tục tra cứu.

## Dòng thay thế

**A1 · Không có kết quả phù hợp (bước 3)**. Hệ thống hiển thị trạng thái không có dữ liệu và cho phép sửa hoặc xóa bộ lọc.

**A2 · Kỳ chưa khóa (bước 3–4)**. Hệ thống hiển thị rõ trạng thái chưa khóa để người dùng phân biệt số liệu đang xử lý với phiên bản đã chốt.

**A3 · Mở liên kết trực tiếp đến bản ghi hoặc chứng từ (bước 1)**. Hệ thống thực hiện kiểm tra phạm vi tương ứng ở bước 4 hoặc 5 trước khi trả dữ liệu.

**A4 · Tìm, lọc và nhóm danh sách (bước 2–3).** Bộ lọc khách hàng, hợp đồng, dịch vụ, khu vực cho chọn nhiều giá trị. Có thể tìm theo mã sản lượng. Người dùng bấm Tìm kiếm để áp dụng. Kế toán chỉ tra được sản lượng của kỳ đã khóa, không có bộ lọc khóa kỳ và có thể nhóm kết quả theo hợp đồng, khách hàng hoặc kỳ.

## Dòng ngoại lệ

**E1 · Bản ghi hoặc chứng từ ngoài phạm vi, hoặc quyền đã bị thu hồi (bước 1–5)**. Hệ thống từ chối truy cập và không tiết lộ dữ liệu vượt quyền.

**E2 · Bản ghi hoặc chứng từ không còn khả dụng (bước 4–5)**. Hệ thống thông báo không thể mở mục đã chọn và cho phép quay lại danh sách.

**E3 · Lỗi tải danh sách, chi tiết hoặc chứng từ (bước 3–5)**. Hệ thống hiển thị thông báo lỗi và cho phép thử lại.
