@title SYS-OUT-09 – Lập và trình đề nghị mở khóa kỳ sản lượng
@note Nguồn: US-OUT-09 (AC-01–07) và SYS-OUT-09 (bước 1–4, A2–A4). Tham chiếu SYS-PAY-12, nhánh gửi đề nghị để Ban Giám đốc xem xét.
@note Đặc tả use case SYS-OUT-09 – Lập và trình đề nghị mở khóa kỳ sản lượng:
@row Tên Use Case (SYS-OUT-09)
9. Lập và trình đề nghị mở khóa kỳ sản lượng
@row Tác nhân
Trưởng phòng Khai thác phụ trách kỳ sản lượng.
@row Mục tiêu
Trình Ban Giám đốc một đề nghị xác định rõ số liệu đã khóa nào cần sửa, căn cứ sửa và ảnh hưởng dự kiến đến các bảng thanh toán.
@row Kích hoạt
Trưởng phòng nhận thông tin sai lệch sau khóa kỳ, mở chi tiết kỳ và chọn “Lập đề nghị mở khóa”.
@row Tiền điều kiện
Trưởng phòng đã đăng nhập và có quyền lập đề nghị trong phạm vi hợp đồng và kỳ đã chọn. Kỳ ở trạng thái Đã khóa (Locked), có phiên bản sản lượng đã chốt để đối chiếu.
@row Hậu điều kiện
Đề nghị chuyển sang Chờ phê duyệt và được gửi đến Ban Giám đốc. Hồ sơ lưu người trình, thời điểm, phiên bản gốc, phạm vi, căn cứ và đánh giá ảnh hưởng. Kỳ vẫn Đã khóa.
@row Dòng cơ bản
1. Trưởng phòng chọn hợp đồng và kỳ. Hệ thống kiểm tra quyền, trạng thái kỳ rồi hiển thị phiên bản đã khóa, các dòng sản lượng và chứng từ nguồn được phép xem.
2. Trưởng phòng chọn các bản ghi cần sửa, nêu nội dung sai lệch, lý do, căn cứ và phạm vi dự kiến thay đổi. Trưởng phòng có thể đính kèm chứng từ, biên bản xác nhận hoặc tài liệu giải trình.
3. Hệ thống xác định các bảng thanh toán đã dùng dữ liệu của kỳ, hiển thị phiên bản từng bảng đang tham chiếu và các dòng liên quan đến phạm vi đề nghị. Trưởng phòng ghi nhận ảnh hưởng dự kiến trước khi trình.
4. Trưởng phòng rà soát phiếu giải trình và chọn “Trình Ban Giám đốc”. Hệ thống kiểm tra lại quyền, trạng thái kỳ, phiên bản gốc, nội dung bắt buộc và phạm vi của các đề nghị đang xử lý trong cùng kỳ.
5. Hệ thống lưu một đề nghị Chờ phê duyệt, gắn hồ sơ với phiên bản gốc, chuyển đến Ban Giám đốc và hiển thị mã đề nghị để theo dõi tại SYS-OUT-10.
@row Dòng thay thế
A2 – Sai lệch chưa đủ căn cứ (bước 2). Trưởng phòng yêu cầu đơn vị phát hiện bổ sung bằng chứng trước khi trình. Kỳ tiếp tục bị khóa.
A3.1 – Chưa có bảng thanh toán dùng dữ liệu của kỳ (bước 3). Hệ thống hiển thị kết quả này để Trưởng phòng ghi nhận và tiếp tục trình.
A3.2 – Đã có bảng thanh toán được duyệt hoặc ký (bước 3). Trưởng phòng ghi rõ bảng và ảnh hưởng dự kiến. Hồ sơ vẫn có thể trình. Kế toán đánh giá chênh lệch thực tế sau khi khóa lại theo SYS-PAY-14, nhánh A1.
A4 – Đã có đề nghị đang xử lý trùng phạm vi (bước 4). Hệ thống chỉ rõ phạm vi trùng và mở hồ sơ hiện có theo quyền để Trưởng phòng theo dõi hoặc bổ sung khi được phép. Hệ thống không lập thêm đề nghị cho phần trùng.
@row Dòng ngoại lệ
E1 – Sai quyền hoặc kỳ chưa khóa (bước 1 hoặc 4). Hệ thống từ chối lập hoặc trình đề nghị và hiển thị nguyên nhân.
E2 – Thiếu bản ghi cần sửa, nội dung sai lệch, lý do, căn cứ hoặc phạm vi (bước 2 hoặc 4). Hệ thống chỉ rõ mục cần bổ sung trước khi trình.
E3 – Chưa tra được dữ liệu tham chiếu thanh toán (bước 3). Hệ thống báo việc tra cứu chưa hoàn tất và cho thử lại trước khi xác nhận ảnh hưởng.
E4 – Phiên bản gốc hoặc trạng thái kỳ thay đổi trước khi trình (bước 4). Hệ thống yêu cầu tải lại kỳ và rà soát phạm vi, ảnh hưởng. Hai lần gửi đồng thời có phạm vi trùng chỉ ghi nhận một đề nghị đang xử lý.
