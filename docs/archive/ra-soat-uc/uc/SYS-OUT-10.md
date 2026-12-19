@title SYS-OUT-10 – Xem xét và phê duyệt đề nghị mở khóa đặc biệt
@note Nguồn: US-OUT-10 (AC-01–06) và SYS-OUT-09 (bước 5, A5). Tham chiếu SYS-PAY-13 về quyết định trên hồ sơ đề nghị và bàn giao cho người có quyền thực hiện.
@note Đặc tả use case SYS-OUT-10 – Xem xét và phê duyệt đề nghị mở khóa đặc biệt:
@row Tên Use Case (SYS-OUT-10)
10. Xem xét và phê duyệt đề nghị mở khóa đặc biệt
@row Tác nhân
Thành viên Ban Giám đốc có thẩm quyền phê duyệt mở khóa đặc biệt.
@row Mục tiêu
Quyết định có cho phép Trưởng phòng Khai thác mở khóa đúng kỳ và phạm vi ghi trên đề nghị hay không.
@row Kích hoạt
Thành viên Ban Giám đốc mở đề nghị từ danh sách Chờ phê duyệt.
@row Tiền điều kiện
Người dùng đã đăng nhập và có thẩm quyền quyết định đối với đề nghị. Đề nghị đã trình qua SYS-OUT-09 và đang Chờ phê duyệt, kỳ liên quan đang Đã khóa.
@row Hậu điều kiện
Chấp thuận: đề nghị chuyển Đã chấp thuận, là căn cứ để Trưởng phòng thực hiện SYS-OUT-11. Từ chối: đề nghị chuyển Bị từ chối, có lý do. Ở cả hai kết quả, kỳ vẫn Đã khóa. Hồ sơ lưu người quyết định, thời điểm, kết quả và ý kiến.
@row Dòng cơ bản
1. Thành viên Ban Giám đốc chọn đề nghị cần xem xét. Hệ thống kiểm tra quyền và tình trạng hồ sơ.
2. Hệ thống hiển thị hợp đồng, kỳ, phiên bản đã khóa, bản ghi xin điều chỉnh, nội dung sai lệch, lý do, căn cứ và chứng từ giải trình. Người duyệt xem các bảng thanh toán liên quan và ảnh hưởng dự kiến đã được Trưởng phòng ghi nhận.
3. Người duyệt đối chiếu đề nghị với bản đã khóa, nhập ý kiến (bắt buộc) và chọn “Chấp thuận” đối với phạm vi đã trình.
4. Khi người duyệt xác nhận, hệ thống kiểm tra lại quyền, trạng thái Chờ phê duyệt, kỳ và phiên bản được viện dẫn. Hệ thống ghi quyết định cùng người duyệt, thời điểm, ý kiến và phạm vi được chấp thuận.
5. Hệ thống chuyển đề nghị sang Đã chấp thuận và báo kết quả cho Trưởng phòng Khai thác. Trưởng phòng thực hiện mở khóa bằng SYS-OUT-11.
@row Dòng thay thế
A3 – Không chấp thuận (bước 3). Người duyệt chọn “Từ chối”, nhập ý kiến và xác nhận. Sau khi kiểm tra như bước 4, hệ thống lưu quyết định, chuyển đề nghị sang Bị từ chối và báo Trưởng phòng. Đề nghị này không thể dùng để mở khóa.
@row Dòng ngoại lệ
E1 – Người dùng thiếu thẩm quyền (bước 1 hoặc 4). Hệ thống từ chối quyết định.
E3 – Thiếu ý kiến quyết định (bắt buộc cả khi chấp thuận và từ chối). Hệ thống yêu cầu bổ sung và giữ đề nghị ở Chờ phê duyệt.
E4.1 – Đề nghị đã được xử lý (bước 4). Hệ thống hiển thị quyết định đã ghi. Khi hai người đồng thời xác nhận, chỉ quyết định hợp lệ đầu tiên có hiệu lực.
E4.2 – Kỳ hoặc phiên bản gốc đã thay đổi (bước 4). Hệ thống dừng ghi quyết định và yêu cầu rà soát lại căn cứ. Nếu chưa lưu được quyết định và lịch sử tương ứng, đề nghị chưa có hiệu lực để mở khóa.
