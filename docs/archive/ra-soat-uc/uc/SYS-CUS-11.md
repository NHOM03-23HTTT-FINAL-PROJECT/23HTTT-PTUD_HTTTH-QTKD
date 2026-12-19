@title SYS-CUS-11 – Đặt người liên hệ chính
@note nguồn từ us-cus-15, UI nhập vô sys-cus-02: chỉnh sửa thông tin khách hàng
@row Tên Use Case (SYS-CUS-11)
11 Đặt người liên hệ chính
@row Tác nhân
Nhân viên Kinh doanh được giao quản lý thông tin liên hệ của khách hàng.
@row Mục tiêu
Đặt người liên hệ chính lần đầu hoặc thay người đang giữ vai trò này để các bộ phận biết cần ưu tiên liên hệ ai.
@row Kích hoạt
Nhân viên chọn “Đặt người liên hệ chính” từ danh sách liên hệ, màn hình chỉnh sửa hồ sơ khách hàng hoặc biểu mẫu thêm người liên hệ theo SYS-CUS-12.
@row Tiền điều kiện
Nhân viên đã đăng nhập và được giao quản lý người liên hệ của khách hàng. Tại thời điểm ghi nhận, người được chọn thuộc danh sách liên hệ hiện hành của hồ sơ.
@row Hậu điều kiện
Khi lưu thành công, người được chọn là người liên hệ chính duy nhất của khách hàng. Người giữ vai trò trước đó vẫn thuộc danh sách hiện hành nếu còn phụ trách. Lịch sử ghi người liên hệ chính trước và sau, người thực hiện và thời điểm. Lần đặt đầu tiên được ghi nhận với tình trạng trước đó là chưa có liên hệ chính.
@row Dòng cơ bản
Nhân viên mở danh sách liên hệ hoặc màn hình chỉnh sửa hồ sơ khách hàng. Hệ thống kiểm tra quyền quản lý người liên hệ và hiển thị thao tác “Đặt người liên hệ chính” khi nhân viên có quyền. Nhân viên chọn “Đặt người liên hệ chính”. Hệ thống hiển thị danh sách người liên hệ hiện hành và người liên hệ chính đang được ghi nhận, nếu có. Nhân viên chọn một người trong danh sách. Hệ thống hiển thị người được chọn và người liên hệ chính hiện tại để nhân viên đối chiếu. Nhân viên xác nhận lựa chọn. Hệ thống kiểm tra lại quyền, tình trạng hiện hành của người được chọn và người liên hệ chính đang được ghi nhận. Hệ thống đánh dấu người mới, bỏ đánh dấu người cũ nếu có và ghi lịch sử trong cùng một lần lưu. Hệ thống hiển thị danh sách với người liên hệ chính vừa được xác nhận.
@row Dòng thay thế
**A2 – Thiếu quyền quản lý người liên hệ** Hệ thống ẩn thao tác “Đặt người liên hệ chính” và kết thúc use case.
**A3 – Đặt người mới làm liên hệ chính khi đang thêm** Từ biểu mẫu SYS-CUS-12, nhân viên chọn đặt người mới làm liên hệ chính. Hệ thống hiển thị người sẽ được bổ sung và người liên hệ chính hiện tại để nhân viên đối chiếu và xác nhận. Việc đặt liên hệ chính được ghi nhận cùng người mới tại bước 8 của SYS-CUS-12. Nếu hủy lựa chọn làm chính, nhân viên vẫn có thể lưu người mới theo SYS-CUS-12.
**A6.1 – Người được chọn đang là liên hệ chính** Hệ thống thông báo người đó đang là liên hệ chính, hiển thị danh sách hiện hành và kết thúc use case.
**A6.2 – Người được chọn không còn thuộc danh sách hiện hành** Hệ thống thông báo lựa chọn đã hết hiệu lực và tải lại danh sách ở bước 4 để nhân viên chọn lại.
**A7 – Hủy xác nhận** Nhân viên chọn “Hủy”. Hệ thống hiển thị lại danh sách đã lưu và kết thúc use case.
**A8.1 – Nhân viên không còn quyền quản lý người liên hệ** Hệ thống từ chối lưu, thông báo nguyên nhân và kết thúc use case.
**A8.2 – Người được chọn không còn hợp lệ khi xác nhận** Hệ thống từ chối xác nhận nếu người được chọn đã rời danh sách hoặc thuộc hồ sơ khác, rồi yêu cầu chọn lại theo A6.2.
**A8.3 – Người liên hệ chính thay đổi trong lúc xác nhận** Nếu người được chọn đã là liên hệ chính, hệ thống xử lý theo A6.1. Nếu người khác vừa được đặt làm liên hệ chính, hệ thống tải lại thông tin ở bước 4 để nhân viên đối chiếu và xác nhận lại.
**A9 – Tình trạng liên hệ thay đổi trong lúc lưu** Hệ thống dừng lần ghi và kiểm tra lại từ bước 8.
@row Dòng ngoại lệ
E8 **– Phiên đăng nhập hết hạn** Hệ thống từ chối lưu và yêu cầu nhân viên đăng nhập lại. Sau khi đăng nhập, nhân viên bắt đầu lại từ bước 1.
E9 **– Lỗi lưu liên hệ chính hoặc lịch sử** Hệ thống hoàn tác toàn bộ lần ghi, thông báo lỗi và hiển thị dữ liệu đã lưu. Nhân viên có thể bắt đầu lại từ bước 4.
E10 **– Mất kết nối trước khi nhận kết quả** Khi kết nối khôi phục, hệ thống tra lại kết quả của yêu cầu đã gửi. Nếu đã lưu, hệ thống hiển thị kết quả ở bước 10. Chỉ cho gửi lại từ bước 7 khi xác nhận lần trước chưa được ghi nhận.
