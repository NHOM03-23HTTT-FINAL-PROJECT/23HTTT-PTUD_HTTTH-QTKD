@title SYS-ARE-07 – Tạm ngưng hoạt động khu vực khai thác
@note nguồn từ sys-are-06
@row Tên UC
7. Tạm ngưng hoạt động khu vực khai thác
@row Use case ID
SYS-ARE-07
@row Mô tả
Cho phép Trưởng phòng Khai thác chuyển một khu vực đang Hoạt động sang Tạm ngưng khi duy tu, nạo vét luồng, nâng cấp hoặc xử lý sự cố hạ tầng. Hệ thống hiển thị tác động trước khi xác nhận, bắt buộc nhập lý do, tạm ngưng đồng bộ toàn bộ phân khu con (ARE-06), giữ nguyên bảng giá, hợp đồng và sản lượng đã phát sinh (ARE-05), chặn chọn khu vực cho giao dịch mới (ARE-04) và ghi nhật ký (ARE-11).
@row Actor
Trưởng phòng Khai thác
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn "Chỉnh sửa" ▸ "Tạm ngưng khu vực" tại màn hình Chi tiết khu vực (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống với vai trò Trưởng phòng Khai thác (quyền quản lý khu vực). Khu vực tồn tại và đang ở trạng thái Hoạt động.
@row Hậu điều kiện
**Thành công:** Khu vực và toàn bộ phân khu con trực thuộc chuyển sang Tạm ngưng, phiên bản hồ sơ tăng thêm 1; bảng giá đang hiệu lực, hợp đồng đang thực hiện và sản lượng đã ghi nhận được giữ nguyên; khu vực không được chọn khi lập bảng giá, hợp đồng, phiếu sản lượng mới; nhật ký ghi trạng thái trước/sau, lý do, người thực hiện và thời điểm. **Thất bại:** Trạng thái khu vực và các phân khu con giữ nguyên, không ghi nhật ký.
@row Luồng cơ bản
Người dùng mở màn hình Chi tiết khu vực và chọn "Chỉnh sửa" ▸ "Tạm ngưng khu vực". Hệ thống mở hộp thoại "Tạm ngưng khu vực?" nêu tác động: khu vực chuyển Hoạt động → Tạm ngưng và tăng phiên bản hồ sơ; không lập mới bảng giá, hợp đồng, phiếu sản lượng tại khu vực trong thời gian tạm ngưng; hợp đồng đang khai thác tại khu vực vẫn giữ hiệu lực; số phân khu con trực thuộc sẽ chịu hạn chế theo khu vực cha. Người dùng nhập "Lý do tạm ngưng" (bắt buộc) và chọn "Tạm ngưng khu vực". Hệ thống kiểm tra quyền thao tác, phiên bản hồ sơ đang xem, lý do không để trống và khu vực chưa ở trạng thái Tạm ngưng. Hệ thống chuyển khu vực sang Tạm ngưng và tăng phiên bản; đồng thời chuyển toàn bộ phân khu con ở mọi cấp sang Tạm ngưng và tăng phiên bản của từng phân khu con (ARE-06). Hệ thống gửi thông báo cho người phụ trách từng hợp đồng có hạng mục tại khu vực và phân khu con (nếu người này không còn hoạt động thì gửi Trưởng phòng Kinh doanh), đồng thời gửi mọi Trưởng phòng Kinh doanh đang hoạt động. Hệ thống ghi nhật ký Audit log hành động "Tạm ngưng khu vực" gồm trạng thái trước (Hoạt động) và sau (Tạm ngưng), lý do, người thực hiện và thời điểm (ARE-11). Hệ thống thông báo "Đã tạm ngưng khu vực", làm mới màn hình Chi tiết với trạng thái Tạm ngưng; nút "Tạm ngưng khu vực" được thay bằng "Mở lại hoạt động". Kể từ thời điểm này, khu vực và các phân khu con không được chấp nhận cho hợp đồng, phụ lục và ghi nhận sản lượng mới; dòng bảng giá gắn khu vực được đánh dấu khu vực không còn hoạt động (ARE-04); bảng giá, hợp đồng đang hiệu lực và sản lượng đã ghi nhận không bị thay đổi (ARE-05).
@row Luồng thay thế
**A3 (Hủy thao tác):** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không thay đổi trạng thái khu vực.
@row Luồng ngoại lệ
**Thiếu lý do tạm ngưng:** Hệ thống chặn gửi và đánh dấu trường lý do: "Vui lòng nhập lý do." **Khu vực đã ở trạng thái Tạm ngưng:** Hệ thống từ chối, không ghi thêm lần chuyển đổi và thông báo: "Khu vực đã ở trạng thái này. Tải lại trang để xem thông tin mới nhất." **Xung đột cập nhật đồng thời:** Hồ sơ đã được người khác cập nhật sau khi mở, hệ thống từ chối lưu và thông báo: "Hồ sơ khu vực vừa được người khác cập nhật. Tải lại trang trước khi đổi trạng thái." **Không có quyền thao tác:** Tài khoản không phải Trưởng phòng Khai thác, hệ thống chặn xử lý và thông báo: "Tài khoản không còn quyền thực hiện thao tác này (chỉ Trưởng phòng Khai thác)." **Khu vực không còn tồn tại:** Hệ thống thông báo: "Khu vực hoặc phân công không còn tồn tại." **Không gửi được thông báo:** Hệ thống không lưu việc tạm ngưng và thông báo: "Không gửi được thông báo cho bộ phận Kinh doanh. Việc tạm ngưng chưa được lưu, vui lòng thử lại." **Hết phiên làm việc:** Hệ thống tự động đăng xuất và chuyển về trang Đăng nhập.
