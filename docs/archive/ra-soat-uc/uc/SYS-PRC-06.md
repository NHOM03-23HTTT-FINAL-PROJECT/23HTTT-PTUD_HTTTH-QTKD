@title SYS-PRC-06 – Xác định ngày bắt đầu của phiên bản mới
@note Nguồn US-PRC-14 – Xác định ngày bắt đầu của phiên bản mới (CÁI NÀY KO CÓ UI, NÊN LÚC LÀM THÊM VÔ VÌ NÓ CHỈ DÙNG LẠI CÁC UI MÀ THÊM THÔNG BÁO THÔI)
@row Tên UC (SYS-PRC-06)
6. Xác định ngày bắt đầu của phiên bản mới
@row Mô tả
Xác định và lưu ngày bắt đầu hợp lệ của phiên bản mới dựa trên ngày bắt đầu của bảng giá gốc, kỳ tính phí gần nhất đã lập bảng thanh toán, ngày hiệu lực của phụ lục nếu có và thời hạn hợp đồng.
@row Actor
Nhân viên Kinh doanh phụ trách bảng giá.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên Kinh doanh nhập ngày bắt đầu khi tạo phiên bản mới theo SYS-PRC-05.
@row Tiền điều kiện
Nhân viên Kinh doanh đã đăng nhập và có quyền xử lý bảng giá được chọn. Hệ thống xác định được bảng giá gốc, thời hạn hợp đồng và phụ lục liên quan nếu có.
@row Hậu điều kiện
Ngày bắt đầu hợp lệ được lưu cùng phiên bản mới. Nếu điều kiện ngày chưa đạt, thao tác lưu dừng và hệ thống chỉ rõ điều kiện cần xử lý. Nếu khách hàng đề nghị áp giá mới cho kỳ đã tính phí, Nhân viên Kinh doanh ghi nhận và chuyển đề nghị cho Phòng Kế toán theo A3.
@row Dòng cơ bản
Hệ thống tải ngày bắt đầu của bảng giá gốc, thời hạn hợp đồng và ngày hiệu lực của phụ lục liên quan nếu có. Hệ thống tra mã phiên bản giá, đơn giá và ngày hoặc khoảng ngày phát sinh trên các dòng thanh toán để xác định kỳ gần nhất có dòng dùng bảng giá gốc. Hệ thống loại bảng Bị từ chối, Đã hủy và bản nháp chưa có dòng dùng phiên bản cần đối chiếu. Hệ thống hiển thị kỳ tính phí và ngày cuối kỳ. Nếu chưa có kỳ đủ điều kiện, xử lý theo A2. Nhân viên Kinh doanh nhập ngày bắt đầu dự kiến. Nếu khách hàng đề nghị áp giá mới cho kỳ đã tính phí, xử lý theo A3. Nếu ngày nhập bị bỏ trống hoặc sai định dạng, xử lý theo E4. Nếu ngày dự kiến rút ngắn khoảng áp dụng của một phiên bản cũ hơn, hệ thống kiểm tra cả các kỳ đã dùng phiên bản đó theo bước 2. Hệ thống hiển thị ngày bắt đầu sớm nhất là mốc muộn nhất trong các mốc sau.• Ngày bắt đầu của bảng giá gốc.• Ngày liền sau ngày cuối kỳ tính phí gần nhất đã xác định, nếu có.• Ngày hiệu lực của phụ lục liên quan, nếu có.• Ngày bắt đầu của hợp đồng.Ngày dự kiến phải từ mốc này đến hết thời hạn hợp đồng. Nếu ngày đã nhập nằm ngoài khoảng cho phép, xử lý theo A4. Hệ thống lưu ngày bắt đầu hợp lệ cùng phiên bản mới tại bước 5 của SYS-PRC-05.
@row Dòng thay thế
**A2 – Chưa có kỳ tính phí đã lập bảng thanh toán** Tại bước 2, hệ thống hiển thị chưa có kỳ đủ điều kiện và tiếp tục bước 3. Ở bước 4, hệ thống xác định khoảng ngày cho phép dựa trên ngày bắt đầu của bảng giá gốc, ngày hiệu lực phụ lục nếu có và thời hạn hợp đồng.
**A3 – Khách hàng đề nghị áp giá mới cho kỳ đã tính phí** Tại bước 3, Nhân viên Kinh doanh ghi nhận kỳ tính phí, dịch vụ, lý do và căn cứ của đề nghị rồi chuyển cho Phòng Kế toán. Cách xử lý theo từng trạng thái bảng thanh toán được nêu tại SYS-PRC-04 A6. Nhân viên Kinh doanh tiếp tục chọn ngày bắt đầu thỏa điều kiện ở bước 4 và quay lại bước 3 nếu cần sửa ngày dự kiến.
**A4 – Ngày bắt đầu nằm ngoài khoảng cho phép** Tại bước 4, hệ thống dừng lưu, hiển thị điều kiện chưa đạt và khoảng ngày được phép chọn. Nhân viên Kinh doanh quay lại bước 3 để nhập ngày phù hợp.
@row Dòng ngoại lệ
**E1 – Lỗi tải dữ liệu bảng giá gốc, hợp đồng hoặc phụ lục** Tại bước 1, hệ thống dừng kiểm tra và chỉ rõ dữ liệu chưa tải được. Thực hiện lại bước 1 khi dữ liệu sẵn sàng.
**E2 – Lỗi truy xuất dữ liệu kỳ tính phí** Tại bước 2, hệ thống thông báo chưa xác minh được kỳ tính phí và dừng xác định mốc ngày. Thực hiện lại bước 2 khi truy xuất được dữ liệu.
**E4 – Ngày bắt đầu bị bỏ trống hoặc sai định dạng** Tại bước 4, hệ thống chỉ rõ lỗi tại ô ngày bắt đầu, giữ dữ liệu đã nhập và yêu cầu Nhân viên Kinh doanh quay lại bước 3 để sửa.
**E5 – Lỗi lưu ngày bắt đầu cùng phiên bản** Tại bước 5, hệ thống thông báo lưu thất bại và giữ dữ liệu trên biểu mẫu để Nhân viên Kinh doanh thử lưu lại theo SYS-PRC-05.
