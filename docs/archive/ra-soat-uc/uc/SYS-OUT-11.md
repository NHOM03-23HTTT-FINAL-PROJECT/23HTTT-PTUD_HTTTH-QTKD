@title SYS-OUT-11 – Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh
@note Nguồn: US-OUT-11 (AC-01–08) và SYS-OUT-09 (bước 6–8, A6–A8). Liên kết SYS-OUT-02/04, SYS-OUT-07, SYS-ARE-15 và SYS-PAY-14 (A1, US-OUT-12).
@note Đặc tả use case SYS-OUT-11 – Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh:
@row Tên Use Case (SYS-OUT-11)
11. Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh
@row Tác nhân
Trưởng phòng Khai thác được phân quyền mở khóa và khóa lại. Nhân viên Khai thác được phân công điều chỉnh. Người phụ trách khu vực phối hợp xác nhận lại khi dữ liệu nguồn bị ảnh hưởng. Phòng Kế toán tiếp nhận kết quả sau khóa lại.
@row Mục tiêu
Cho phép sửa đúng phần sản lượng đã được duyệt, chốt phiên bản mới sau xác nhận và bảo toàn căn cứ đối chiếu của phiên bản cũ.
@row Kích hoạt
Trưởng phòng mở đề nghị Đã chấp thuận và chọn “Thực hiện mở khóa”.
@row Tiền điều kiện
Kỳ còn Đã khóa. Có đề nghị được Ban Giám đốc chấp thuận theo SYS-OUT-10, xác định đúng hợp đồng, kỳ, phiên bản gốc và phạm vi được sửa. Trưởng phòng có quyền thực hiện trên kỳ này.
@row Hậu điều kiện
Mở khóa thành công: chỉ các bản ghi trong phạm vi được duyệt có thể được điều chỉnh bởi người có quyền. Khóa lại thành công: kỳ trở về Đã khóa, có phiên bản mới và mọi dòng tiếp tục bị khóa sửa. Phiên bản cũ, phiên bản mới, hồ sơ mở khóa và lịch sử điều chỉnh được liên kết để tra cứu.
@row Dòng cơ bản
1. Hệ thống hiển thị quyết định của Ban Giám đốc, kỳ, phiên bản gốc và các bản ghi được phép điều chỉnh. Trưởng phòng kiểm tra và xác nhận mở khóa.
2. Hệ thống kiểm tra lại quyền, quyết định và phiên bản hiện hành. Trước khi cho sửa, hệ thống bảo toàn phiên bản đã khóa và liên kết với đề nghị. Hệ thống ghi người mở khóa, thời điểm và cho phép điều chỉnh đúng phạm vi đã duyệt.
3. Nhân viên Khai thác được phân quyền mở các bản ghi trong phạm vi đó, điều chỉnh theo SYS-OUT-02/04, ghi lý do và chứng từ. Mỗi thay đổi lưu giá trị trước/sau, người thực hiện, thời điểm và tham chiếu đến hồ sơ mở khóa.
4. Khi các dòng đã được xác nhận lại, Trưởng phòng xem bảng tổng hợp, đối chiếu thay đổi với phạm vi được duyệt và chọn “Khóa lại kỳ”.
5. Hệ thống kiểm tra lại điều kiện khóa theo SYS-OUT-07: mọi dòng cần khóa đủ chứng từ, được xác nhận hợp lệ và kỳ không còn yêu cầu đối soát đang mở.
6. Hệ thống chốt phiên bản mới, lưu người khóa và thời điểm, liên kết phiên bản cũ/mới với hồ sơ và lịch sử điều chỉnh. Kỳ chuyển về Đã khóa. Quyền sửa theo lần mở khóa này kết thúc. Các đề nghị mở khóa khác của kỳ dựa trên phiên bản cũ chuyển thành hết hiệu lực và người liên quan được thông báo.
7. Hệ thống cung cấp cho Kế toán phiên bản trước, phiên bản sau và các dòng thay đổi. Kế toán đối chiếu các bảng đang tham chiếu phiên bản cũ theo SYS-PAY-14, nhánh A1. Bảng đã lập vẫn giữ thông tin về phiên bản từng sử dụng.
@row Dòng thay thế
A3 – Thay đổi dữ liệu đã được xác nhận tại khu vực (bước 3). Nhân viên Khai thác phối hợp với người phụ trách khu vực đối soát và xác nhận lại dữ liệu nguồn theo SYS-ARE-15. Kết quả xác nhận là căn cứ kiểm tra tại bước 5.
A5 – Còn dòng thiếu chứng từ, chưa xác nhận hoặc còn yêu cầu đối soát đang mở (bước 5). Hệ thống nêu rõ dòng và nguyên nhân. Trưởng phòng yêu cầu hoàn thiện trong phạm vi đã duyệt rồi kiểm tra lại. Phiên bản gốc tiếp tục được bảo toàn.
@row Dòng ngoại lệ
E2 – Sai thẩm quyền, đề nghị chưa được chấp thuận, sai kỳ hoặc sai phiên bản gốc (bước 2). Hệ thống từ chối mở khóa. Quyền ghi nhận hoặc sửa sản lượng thông thường không đủ để thực hiện thao tác này.
E3 – Sửa bản ghi ngoài phạm vi được duyệt (bước 3). Hệ thống từ chối ghi. Nếu cần sửa thêm, Trưởng phòng xử lý phạm vi phát sinh theo SYS-OUT-09.
E5 – Dữ liệu hoặc kết quả xác nhận thay đổi trong lúc khóa lại (bước 5–6). Hệ thống dừng chốt, nêu phần cần rà soát và yêu cầu kiểm tra lại trước khi khóa.
E6 – Gửi lặp hoặc lỗi khi chốt phiên bản (bước 6). Nếu kỳ đã khóa lại, hệ thống trả phiên bản đã chốt. Nếu chưa lưu đủ phiên bản, trạng thái và liên kết lịch sử, hệ thống giữ nguyên trạng thái trước khi khóa lại và báo lỗi để Trưởng phòng thử lại.
