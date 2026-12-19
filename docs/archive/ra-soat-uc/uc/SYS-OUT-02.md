@title SYS-OUT-02 – Điều chỉnh sản lượng trước khóa kỳ
@row Tên UC
Điều chỉnh sản lượng trước khóa kỳ
@row Use case ID
SYS-OUT-02
@row Mô tả
Điều chỉnh bản ghi sai lệch theo chứng từ đã xác minh, xác nhận lại số liệu khi cần và lưu lịch sử để đối chiếu trước khi tổng hợp khóa kỳ.
@row Actor
Nhân viên Khai thác được cấp quyền điều chỉnh. Người phụ trách khu vực, bộ phận vận hành và các bên liên quan phối hợp xác minh.
@row Độ ưu tiên
Cao
@row Trigger
Nhân viên phát hiện sai lệch và chọn Điều chỉnh trên bản ghi sản lượng.
@row Tiền điều kiện
Bản ghi tồn tại trong phạm vi người dùng được phép điều chỉnh. Kỳ của hợp đồng đang mở hoặc đã được mở khóa hợp lệ theo SYS-OUT-09. Người thực hiện có lý do và căn cứ cho nội dung cần điều chỉnh.
@row Hậu điều kiện
Khi lưu thành công, phiên bản mới và số liệu tổng hợp kỳ chưa khóa được cập nhật. Hệ thống giữ giá trị trước/sau, lý do, người thực hiện, thời điểm và chứng từ liên quan. Khi từ chối lưu, hệ thống giữ nguyên phiên bản hiện hành và tình trạng xác nhận. Yêu cầu đối soát còn mở được hiển thị riêng và chặn trình hoặc khóa kỳ.
@row Luồng cơ bản
Nhân viên mở bản ghi và chọn Điều chỉnh. Hệ thống kiểm tra quyền, phạm vi, trạng thái kỳ rồi hiển thị phiên bản hiện hành, nguồn, chứng từ và yêu cầu đối soát liên quan. Nhân viên đối chiếu với chứng từ gốc hoặc biên bản xác nhận. Nhân viên nhập thay đổi về dịch vụ, số lượng, đơn vị, thời điểm hoặc khu vực và cung cấp lý do, căn cứ. Hệ thống kiểm tra dữ liệu sau điều chỉnh theo các điều kiện ghi nhận tại SYS-OUT-01. Khi thay đổi ảnh hưởng nội dung đã xác nhận từ SYS-ARE-15, nhân viên cần đối chiếu với dữ liệu nguồn đã được đối soát và xác nhận lại trước khi lưu. Nhân viên kiểm tra giá trị trước/sau, chứng từ và kết quả xác nhận liên quan rồi chọn Lưu điều chỉnh. Hệ thống kiểm tra lại quyền, tình trạng kỳ, phiên bản hiện hành và điều kiện lưu điều chỉnh. Hệ thống lưu phiên bản mới, giữ lịch sử phiên bản trước, ghi lý do, căn cứ, người và thời điểm thực hiện, rồi cập nhật số liệu tổng hợp của kỳ. Thao tác lưu điều chỉnh không tự kết thúc yêu cầu đối soát. Hệ thống hiển thị kết quả lưu và trạng thái xác nhận. Bản ghi đã xác nhận hợp lệ được dùng để tổng hợp theo SYS-OUT-03.
Mỗi lần điều chỉnh bắt buộc có lý do (tối đa 1000 ký tự) và một chứng từ đính kèm. Dòng nhận từ khu vực muốn đổi số liệu phải được bàn giao lại (SYS-ARE-15).
@row Luồng thay thế
**A1 · Thiếu lý do, căn cứ hoặc dữ liệu sau sửa chưa hợp lệ (bước 2-4)**. Hệ thống chỉ rõ nội dung cần bổ sung và chặn hoàn tất cho đến khi có đủ căn cứ.
**A2 · Phát hiện sai lệch sau xác nhận và chưa thống nhất kết quả đối soát (bước 2–5).** Khi kỳ còn mở, Nhân viên Khai thác có quyền trong phạm vi bản ghi mở yêu cầu đối soát tại chi tiết dòng. Yêu cầu lưu lý do, người báo, người ghi nhận, thời điểm và chứng từ nếu có. Khi yêu cầu còn mở, hệ thống chặn trình và khóa kỳ. Nếu thiếu căn cứ hoặc chưa xác nhận lại nguồn SYS-ARE-15 khi cần, hệ thống từ chối lưu điều chỉnh và giữ nguyên phiên bản hiện hành. Trưởng phòng Khai thác có thẩm quyền kết thúc yêu cầu sau khi ghi kết luận và căn cứ xác nhận số liệu hiện hành là đúng hoặc kiểm tra phiên bản điều chỉnh hợp lệ đã lưu. Nếu kỳ đã khóa, xử lý theo SYS-OUT-09.
**A3 · Hủy trước khi lưu (bước 4)**. Hệ thống giữ nguyên dữ liệu hiện hành và không tạo phiên bản điều chỉnh.
**A4 · Kỳ đã được mở khóa hợp lệ theo SYS-OUT-09 (bước 1 hoặc 5)**. Hệ thống kiểm tra phạm vi được mở khóa và liên kết phiên bản điều chỉnh với hồ sơ mở khóa đã được phê duyệt.
@row Luồng ngoại lệ
**E1 · Kỳ đã khóa hoặc bị khóa trong lúc chỉnh sửa (bước 1 hoặc 5)**. Hệ thống chặn lưu và dẫn chiếu SYS-OUT-09.
**E2 · Có phiên bản mới do người khác lưu (bước 5)**. Hệ thống từ chối ghi đè và yêu cầu tải lại, đối chiếu phiên bản hiện hành trước khi thử lại.
**E3 · Bản ghi ngoài phạm vi, quyền đã thay đổi hoặc bản ghi không còn khả dụng (bước 1 hoặc 5)**. Hệ thống từ chối yêu cầu và không cung cấp dữ liệu vượt quyền.
**E4 · Lỗi lưu phiên bản, lịch sử hoặc tổng hợp (bước 5)**. Hệ thống hoàn tác giao dịch và báo chưa lưu được điều chỉnh.
