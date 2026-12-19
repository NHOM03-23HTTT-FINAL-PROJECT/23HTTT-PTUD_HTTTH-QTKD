@title SYS-OUT-07 – Xem xét và xác nhận khóa kỳ sản lượng
@row Tên UC
Xem xét và xác nhận khóa kỳ sản lượng
@row Use case ID
SYS-OUT-07
@row Mô tả
Kiểm tra và khóa toàn bộ sản lượng theo một hợp đồng và một kỳ, lưu phiên bản dữ liệu tại thời điểm khóa để truy vết và phục vụ thanh toán.
@row Actor
Trưởng phòng Khai thác có thẩm quyền trong phạm vi hợp đồng và kỳ. Nhân viên Khai thác tiếp nhận yêu cầu hoàn thiện khi có.
@row Độ ưu tiên
Cao
@row Trigger
Trưởng phòng Khai thác mở bảng tổng hợp được chuyển xem xét từ SYS-OUT-06.
@row Tiền điều kiện
Trưởng phòng đã đăng nhập, có thẩm quyền khóa kỳ và được phép truy cập kỳ của hợp đồng. Kỳ chưa khóa và có bảng tổng hợp đã được chuyển xem xét. Tại thời điểm khóa, mọi dòng trong phạm vi phải đủ chứng từ, đã xác nhận hợp lệ và kỳ không còn yêu cầu đối soát đang mở.
@row Hậu điều kiện
Kỳ chuyển sang Đã khóa (Locked). Hệ thống lưu người khóa, thời điểm khóa và phiên bản dữ liệu đã chốt trong cùng giao dịch. Toàn bộ bản ghi trong phạm vi bị chặn ghi mới và sửa trực tiếp. Sai lệch phát hiện sau khóa chuyển sang SYS-OUT-09.
@row Luồng cơ bản
Trưởng phòng mở kỳ cần xem xét. Hệ thống kiểm tra thẩm quyền và hiển thị tổng hợp, trạng thái xác nhận, nguồn, chứng từ, các lần điều chỉnh và cảnh báo trong phạm vi hợp đồng và kỳ. Trưởng phòng đối chiếu các nhóm tổng hợp với dữ liệu nguồn, kiểm tra các dòng chưa đạt và chọn Xác nhận khóa kỳ khi dữ liệu đủ điều kiện. Hệ thống kiểm tra lại quyền, trạng thái kỳ, phiên bản được xem xét, điều kiện của mọi dòng và yêu cầu đối soát. Yêu cầu đối soát mở sau khi kỳ đã chuyển xem xét vẫn chặn xác nhận khóa. Hệ thống thực hiện chuyển trạng thái sang Locked, lưu phiên bản dữ liệu đã chốt, người khóa và thời điểm. Nếu đồng thời có yêu cầu ghi hoặc khóa khác, hệ thống kiểm tra lại tính nhất quán trước khi chốt. Hệ thống hiển thị kết quả khóa và phiên bản được chốt để người dùng có quyền tra cứu theo SYS-OUT-13.
@row Luồng thay thế
**A1 · Kỳ còn dòng thiếu chứng từ, chưa xác nhận hoặc có yêu cầu đối soát đang mở (bước 2–3).** Hệ thống hiển thị dòng và nguyên nhân, chặn khóa toàn bộ kỳ. Trưởng phòng có thể chọn Yêu cầu hoàn thiện và nhập lý do để chuyển lại cho Nhân viên Khai thác.
**A2 · Có dịch vụ thiếu bảng giá Effective (bước 1–5)**. Trưởng phòng vẫn có thể khóa nếu sản lượng thực tế hợp lệ. Hệ thống ghi cảnh báo cho Kinh doanh và Kế toán xử lý trước khi lập bảng thanh toán.
@row Luồng ngoại lệ
**E1 · Thiếu thẩm quyền hoặc ngoài phạm vi quản lý (bước 1 hoặc 3)**. Hệ thống từ chối xác nhận.
**E2 · Kỳ đã khóa hoặc yêu cầu khác đã khóa trước (bước 3–4)**. Hệ thống hiển thị trạng thái hiện tại và chặn khóa lặp.
**E3 · Bảng tổng hợp hoặc bản ghi đã đổi trong lúc rà soát (bước 3–4)**. Hệ thống chặn khóa theo dữ liệu cũ, yêu cầu tải và xem xét lại.
**E4 · Lỗi lưu phiên bản hoặc trạng thái (bước 4)**. Hệ thống hoàn tác giao dịch và báo khóa chưa thành công.
