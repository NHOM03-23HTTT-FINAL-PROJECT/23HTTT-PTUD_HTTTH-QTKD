@title SYS-OUT-03 – Tổng hợp và khóa kỳ sản lượng
@row Tên UC
Tổng hợp và khóa kỳ sản lượng
@row Use case ID
SYS-OUT-03
@row Mô tả
Tổng hợp, rà soát và khóa toàn bộ sản lượng của một hợp đồng trong một kỳ. Kết quả khóa cố định phiên bản dữ liệu làm căn cứ bàn giao cho Kế toán.
@row Actor
Nhân viên Khai thác được cấp quyền tổng hợp và trình kỳ.
Trưởng phòng Khai thác có thẩm quyền trong phạm vi quản lý là người xác nhận khóa (chính).
@row Độ ưu tiên
Cao
@row Trigger
Đến thời điểm chốt kỳ hoặc Nhân viên Khai thác đã hoàn tất ghi nhận, đối chiếu và chọn Chuẩn bị khóa kỳ.
@row Tiền điều kiện
Người dùng đã đăng nhập và có quyền thực hiện thao tác tương ứng trong phạm vi hợp đồng và kỳ. Kỳ của hợp đồng tồn tại và chưa khóa. Chỉ trình và khóa kỳ khi mọi dòng có đủ chứng từ, được xác nhận hợp lệ và kỳ không còn yêu cầu đối soát đang mở.
@row Hậu điều kiện
Kỳ chuyển sang Đã khóa (Locked). Hệ thống lưu người khóa, thời điểm và phiên bản dữ liệu được chốt. Toàn bộ dữ liệu thuộc hợp đồng và kỳ đã khóa bị chặn ghi mới và sửa trực tiếp. Kết quả khóa có thể được sử dụng để đối chiếu khi lập thanh toán. Nếu thiếu bảng giá Effective, cảnh báo được ghi nhận để xử lý trước khi lập bảng thanh toán.
@row Luồng cơ bản
Nhân viên Khai thác chọn khách hàng, hợp đồng và kỳ cần tổng hợp. Hệ thống hiển thị các bản ghi trong phạm vi hợp đồng và khoảng thời gian của kỳ. Hệ thống tổng hợp sản lượng theo khách hàng, hợp đồng, loại dịch vụ, đơn vị tính và khu vực nếu có. Dòng thiếu chứng từ, chưa xác nhận hoặc có yêu cầu đối soát đang mở vẫn hiển thị để xử lý và bị loại khỏi số liệu đủ điều kiện. Nhân viên đối chiếu tổng hợp với chứng từ nguồn, biên bản xác nhận và nội dung điều chỉnh. Khi đủ điều kiện, nhân viên hoàn tất bảng tổng hợp và chuyển cho Trưởng phòng Khai thác xem xét. Trưởng phòng mở bảng tổng hợp trong phạm vi quản lý. Hệ thống hiển thị trạng thái xác nhận, dữ liệu nguồn, lịch sử điều chỉnh, sai lệch và cảnh báo liên quan. Trưởng phòng rà soát và chọn Xác nhận khóa kỳ. Hệ thống kiểm tra lại thẩm quyền, trạng thái kỳ, phiên bản đang được xem xét, điều kiện của mọi dòng và các yêu cầu đối soát của kỳ. Hệ thống chốt phiên bản dữ liệu và cập nhật trạng thái Locked cùng người khóa, thời điểm khóa trong một giao dịch. Hệ thống kiểm soát thao tác ghi đồng thời để chỉ chốt dữ liệu đã được kiểm tra. Hệ thống hiển thị kết quả khóa kỳ và phiên bản được chốt. Người dùng có quyền có thể tra cứu kết quả qua SYS-OUT-05.
@row Luồng thay thế
**A1 · Kỳ còn dòng thiếu chứng từ, chưa xác nhận hoặc có yêu cầu đối soát đang mở (bước 2–5).** Hệ thống hiển thị các dòng và lý do, chặn trình và khóa toàn bộ kỳ. Nhân viên đối chiếu chứng từ hoặc nguồn SYS-ARE-15, điều chỉnh theo SYS-OUT-02 khi có căn cứ và tổng hợp lại sau khi các yêu cầu đối soát đã kết thúc.
**A2 · Trưởng phòng yêu cầu hoàn thiện (bước 5)**. Trưởng phòng nhập lý do. Hệ thống ghi nhận yêu cầu, trả kỳ về cho Nhân viên Khai thác hoàn thiện và giữ kỳ ở trạng thái chưa khóa.
**A3 · Thiếu bảng giá Effective (bước 4-7)**. Nếu dữ liệu thực tế đủ điều kiện, Trưởng phòng vẫn có thể khóa kỳ. Hệ thống ghi cảnh báo để Kinh doanh và Kế toán hoàn thiện điều kiện tính phí.
@row Luồng ngoại lệ
**E1 · Người thao tác không có thẩm quyền khóa hoặc kỳ ngoài phạm vi quản lý (bước 4-6)**. Hệ thống từ chối xác nhận.
**E2 · Kỳ đã khóa hoặc một yêu cầu khác đã khóa trước (bước 5-6)**. Hệ thống trả trạng thái hiện tại và không ghi thêm kết quả khóa. Sai lệch phát hiện sau khóa được xử lý theo SYS-OUT-09.
**E3 · Số liệu hoặc phiên bản thay đổi sau khi tổng hợp (bước 5-6)**. Hệ thống chặn khóa theo bản tổng hợp cũ, yêu cầu tổng hợp và rà soát lại.
**E4 · Lỗi lưu trạng thái hoặc phiên bản chốt (bước 6)**. Hệ thống hoàn tác giao dịch và báo chưa khóa thành công.
