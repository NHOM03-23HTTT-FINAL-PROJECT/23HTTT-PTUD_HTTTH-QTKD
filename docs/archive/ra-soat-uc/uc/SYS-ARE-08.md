@title SYS-ARE-08 – Kích hoạt lại khu vực đã tạm ngưng
@note nguồn từ us-are-07
@row Tên UC
8.Kích hoạt lại khu vực đã tạm ngưng
@row Use case ID
SYS-ARE-08
@row Mô tả
Cho phép Trưởng phòng Khai thác đưa một khu vực đang Tạm ngưng trở lại Hoạt động sau khi hoàn tất sửa chữa, bảo dưỡng mặt bằng. Hệ thống bắt buộc nhập lý do, chỉ cho phép mở lại khi mọi khu vực cấp trên đang Hoạt động (ARE-06), không tự kích hoạt lại phân khu con hay các bảng giá, hợp đồng đã hết hạn trong thời gian tạm ngưng, và ghi nhật ký (ARE-11).
@row Actor
Trưởng phòng Khai thác
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn "Chỉnh sửa" ▸ "Mở lại hoạt động" tại màn hình Chi tiết của một khu vực đang Tạm ngưng (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống với vai trò Trưởng phòng Khai thác (quyền quản lý khu vực). Khu vực tồn tại và đang ở trạng thái Tạm ngưng. Mọi khu vực cấp trên của khu vực (nếu có) đang ở trạng thái Hoạt động.
@row Hậu điều kiện
**Thành công:** Khu vực chuyển sang Hoạt động, phiên bản hồ sơ tăng thêm 1; khu vực được chọn trở lại khi lập bảng giá, hợp đồng, phiếu sản lượng mới; các phân khu con giữ nguyên trạng thái hiện tại; nhật ký ghi trạng thái trước/sau, lý do, người thực hiện và thời điểm. **Thất bại:** Khu vực giữ nguyên trạng thái Tạm ngưng, không ghi nhật ký.
@row Luồng cơ bản
Người dùng mở màn hình Chi tiết khu vực đang Tạm ngưng và chọn "Chỉnh sửa" ▸ "Mở lại hoạt động". Hệ thống mở hộp thoại "Mở lại hoạt động khu vực?" nêu khu vực sẽ chuyển Tạm ngưng → Hoạt động và tăng phiên bản hồ sơ; nếu khu vực cấp cha đang Tạm ngưng, hệ thống hiển thị thêm cảnh báo "Khu vực cấp cha đang tạm ngưng". Người dùng nhập "Lý do mở lại" (bắt buộc, có thể ghi kèm số hiệu biên bản nghiệm thu) và chọn "Mở lại hoạt động". Hệ thống kiểm tra quyền thao tác, phiên bản hồ sơ đang xem, lý do không để trống và khu vực chưa ở trạng thái Hoạt động. Hệ thống kiểm tra lần lượt mọi khu vực cấp trên của khu vực: tất cả phải đang Hoạt động (ARE-06). Hệ thống chuyển khu vực sang Hoạt động và tăng phiên bản. Các phân khu con không được tự động mở lại; bảng giá, hợp đồng đã hết hạn trong thời gian tạm ngưng không được tự kích hoạt lại. Hệ thống gửi thông báo mở lại cho người phụ trách các hợp đồng có hạng mục tại khu vực (hoặc Trưởng phòng Kinh doanh) và mọi Trưởng phòng Kinh doanh đang hoạt động. Hệ thống ghi nhật ký Audit log hành động "Mở lại hoạt động" gồm trạng thái trước (Tạm ngưng) và sau (Hoạt động), lý do, người thực hiện và thời điểm (ARE-11). Hệ thống thông báo "Đã mở lại hoạt động khu vực", làm mới màn hình Chi tiết với trạng thái Hoạt động; khu vực được chọn trở lại trong các phân hệ Bảng giá, Hợp đồng và Sản lượng (ARE-04).
@row Luồng thay thế
**A3 (Hủy thao tác):** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không thay đổi trạng thái khu vực. **A6 (Mở lại phân khu con):** Sau khi khu vực cấp cha đã Hoạt động, các phân khu con vẫn Tạm ngưng; Trưởng phòng Khai thác mở lại từng phân khu con cần đưa vào khai thác theo cùng luồng này.
@row Luồng ngoại lệ
**Khu vực cấp trên đang Tạm ngưng (ARE-06):** Hệ thống từ chối mở lại và thông báo: "Khu vực cấp trên đang tạm ngưng. Mở lại khu vực cấp trên trước khi mở lại khu vực này." **Thiếu lý do mở lại:** Hệ thống chặn gửi và đánh dấu trường lý do: "Vui lòng nhập lý do." **Khu vực đã ở trạng thái Hoạt động:** Hệ thống từ chối, không ghi thêm lần chuyển đổi và thông báo: "Khu vực đã ở trạng thái này. Tải lại trang để xem thông tin mới nhất." **Xung đột cập nhật đồng thời:** Hồ sơ đã được người khác cập nhật sau khi mở, hệ thống từ chối lưu và thông báo: "Hồ sơ khu vực vừa được người khác cập nhật. Tải lại trang trước khi đổi trạng thái." **Không có quyền thao tác:** Tài khoản không phải Trưởng phòng Khai thác, hệ thống chặn xử lý và thông báo: "Tài khoản không còn quyền thực hiện thao tác này (chỉ Trưởng phòng Khai thác)." **Không gửi được thông báo:** Hệ thống không lưu việc mở lại và yêu cầu thử lại. **Hết phiên làm việc:** Hệ thống tự động đăng xuất và chuyển về trang Đăng nhập.
