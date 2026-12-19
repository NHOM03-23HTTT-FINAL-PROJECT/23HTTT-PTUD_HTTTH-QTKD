@title SYS-CUS-10 – Xóa người liên hệ
@note nguồn từ us-cus-14, UI nhập vô sys-cus-02: chỉnh sửa thông tin khách hàng
@row Tên Use Case (SYS-CUS-10)
10. Xóa người liên hệ
@row Tác nhân
Nhân viên Kinh doanh được giao quản lý thông tin liên hệ của khách hàng.
@row Mục tiêu
Đưa người đã thôi phụ trách ra khỏi danh sách có thể chọn khi giao dịch với khách hàng.
@row Kích hoạt
Khách hàng thông báo một người đã thôi phụ trách và nhân viên chọn “Xóa” tại người liên hệ đó.
@row Tiền điều kiện
Nhân viên đã đăng nhập. Người cần xóa thuộc danh sách liên hệ hiện hành của khách hàng được giao.
@row Hậu điều kiện
Khi lưu thành công, người được xóa rời khỏi danh sách liên hệ hiện hành. Nếu đó là liên hệ chính, khách hàng chưa có người liên hệ chính cho đến khi nhân viên xác nhận người mới theo SYS-CUS-11. Nếu bảng giá chờ gửi đang dùng người vừa xóa, nhân viên chọn lại người liên hệ hiện hành trước khi yêu cầu gửi tại bước 4 của SYS-PRC-10. Hệ thống bảo toàn hồ sơ khách hàng, hồ sơ giao dịch đã phát sinh và lịch sử người liên hệ. Lịch sử xóa ghi người thực hiện, thời điểm, nội dung thay đổi và lý do.
@row Dòng cơ bản
Nhân viên mở danh sách liên hệ của khách hàng và chọn người cần xóa. Hệ thống kiểm tra quyền quản lý người liên hệ và hiển thị nút “Xóa” khi nhân viên có quyền. Nhân viên chọn “Xóa”. Hệ thống mở hộp thoại xác nhận, hiển thị tên hoặc mã khách hàng, họ tên, vai trò và tình trạng liên hệ chính của người được chọn. Hộp thoại có ô nhập lý do và hai nút “Xác nhận”, “Hủy”. Nhân viên đối chiếu thông tin và nhập lý do xóa. Nhân viên chọn “Xác nhận”. Hệ thống kiểm tra lại quyền, lý do và tình trạng hiện hành của người liên hệ trong hồ sơ. Hệ thống đưa người được chọn ra khỏi danh sách hiện hành, bỏ đánh dấu liên hệ chính nếu có và ghi lịch sử trong cùng một lần lưu. Hệ thống hiển thị danh sách đã cập nhật. Nếu vừa xóa người liên hệ chính, danh sách hiển thị tình trạng chưa có liên hệ chính.
@row Dòng thay thế
**A2 – Thiếu quyền quản lý người liên hệ** Hệ thống ẩn nút “Xóa” và kết thúc use case.
**A6 – Hủy xác nhận xóa** Nhân viên chọn “Hủy” hoặc đóng hộp thoại. Hệ thống hiển thị danh sách liên hệ đã lưu và kết thúc use case.
**A7.1 – Quyền quản lý đã bị thu hồi hoặc sai hồ sơ đích** Hệ thống từ chối xóa khi nhân viên mất quyền quản lý hoặc người được chọn thuộc hồ sơ khác. Hệ thống thông báo nguyên nhân và kết thúc use case.
**A7.2 – Người liên hệ đã được xóa trước đó** Hệ thống tải lại danh sách, thông báo người liên hệ đã rời danh sách hiện hành và kết thúc use case.
**A7.3 – Tình trạng liên hệ chính đã thay đổi** Hệ thống tải lại thông tin mới nhất ở bước 4 để nhân viên đối chiếu và xác nhận lại.
**A8 – Tình trạng người liên hệ thay đổi ngay trước khi lưu** Hệ thống dừng lần ghi và kiểm tra lại ở bước 7 để xử lý theo A7.2 hoặc A7.3.
@row Dòng ngoại lệ
E7.1 **– Thiếu lý do xóa** Hệ thống thông báo cần nhập lý do, giữ hộp thoại mở và đưa nhân viên về bước 5.
E7.2 **– Phiên đăng nhập hết hạn** Hệ thống từ chối xóa và yêu cầu nhân viên đăng nhập lại. Sau khi đăng nhập, nhân viên bắt đầu lại từ bước 1.
E8 **– Lỗi lưu thay đổi hoặc lịch sử xóa** Hệ thống hoàn tác toàn bộ lần ghi, thông báo lỗi và giữ lý do đã nhập. Nhân viên có thể xác nhận lại từ bước 6.
E9 **– Mất kết nối trước khi nhận kết quả** Khi kết nối khôi phục, hệ thống tra lại kết quả của yêu cầu đã gửi. Nếu đã lưu, hệ thống hiển thị kết quả ở bước 9. Chỉ cho gửi lại từ bước 6 khi xác nhận lần trước chưa được ghi nhận.
