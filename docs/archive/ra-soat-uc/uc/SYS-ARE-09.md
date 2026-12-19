@title SYS-ARE-09 – Gán danh mục dịch vụ được phép khai thác tại khu vực
@note nguồn từ sys-are-08
@row Tên UC
9.Gán danh mục dịch vụ được phép khai thác tại khu vực
@row Use case ID
SYS-ARE-09
@row Mô tả
Cho phép Trưởng phòng Khai thác quy định các dịch vụ cảng được phép cung cấp tại một khu vực bằng cách chọn từ danh mục dịch vụ chuẩn của công ty. Hệ thống chỉ chấp nhận dịch vụ thuộc danh mục chuẩn, cảnh báo khi gỡ dịch vụ, giữ nguyên bảng giá và hợp đồng đã phát sinh, và ghi nhật ký (ARE-11). Danh mục dịch vụ của khu vực là căn cứ để phân hệ Bảng giá (US-PRC-01) và Sản lượng (US-OUT-01) giới hạn dịch vụ được chọn theo khu vực (ARE-12).
@row Actor
Trưởng phòng Khai thác
@row Độ ưu tiên
Trung bình (Medium)
@row Trigger
Người dùng chọn "Chỉnh sửa" ▸ "Gán dịch vụ" hoặc nút "Gán dịch vụ" tại tab Dịch vụ khai thác của màn hình Chi tiết khu vực (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống với vai trò Trưởng phòng Khai thác (quyền quản lý khu vực). Khu vực tồn tại trong hệ thống. Danh mục dịch vụ chuẩn của công ty đã được khai báo.
@row Hậu điều kiện
**Thành công:** Danh sách dịch vụ được phép tại khu vực khớp đúng lựa chọn mới (thêm các dịch vụ được chọn, gỡ các dịch vụ bị bỏ chọn); bảng giá và hợp đồng đã phát sinh với dịch vụ bị gỡ được giữ nguyên; nhật ký ghi nhận thao tác cập nhật dịch vụ. **Thất bại:** Danh sách dịch vụ của khu vực giữ nguyên, không ghi nhật ký.
@row Luồng cơ bản
Người dùng mở màn hình Chi tiết khu vực và chọn "Gán dịch vụ". Hệ thống tải danh mục dịch vụ chuẩn, hiển thị theo nhóm dịch vụ và đánh dấu sẵn các dịch vụ đang được phép tại khu vực. Người dùng chọn thêm hoặc bỏ chọn dịch vụ, Hộp thoại có trường "Áp dụng từ ngày (dịch vụ thêm mới)" và "Ghi chú", nhưng hai giá trị này không được gửi lên hay lưu lại. Nếu có dịch vụ bị bỏ chọn, hệ thống hiển thị cảnh báo "Gỡ <N> dịch vụ khỏi khu vực": bảng giá, hợp đồng đã phát sinh với dịch vụ bị gỡ giữ nguyên; chỉ chặn chọn dịch vụ này cho giao dịch mới. Người dùng chọn "Lưu danh mục dịch vụ" (nút chỉ bật khi có thay đổi so với hiện tại). Hệ thống kiểm tra quyền thao tác và kiểm tra mọi dịch vụ được chọn đều thuộc danh mục dịch vụ chuẩn. Hệ thống cập nhật danh sách dịch vụ được phép tại khu vực: thêm các dịch vụ mới chọn, gỡ các dịch vụ bị bỏ chọn; không thay đổi phiên bản hồ sơ khu vực và không làm thay đổi bảng giá, hợp đồng đã phát sinh. Hệ thống ghi nhật ký Audit log hành động "Cập nhật dịch vụ khai thác" kèm số dịch vụ được phép sau cập nhật, người thực hiện và thời điểm (ARE-11). Hệ thống thông báo cập nhật thành công và làm mới tab Dịch vụ khai thác với danh sách mới.
@row Luồng thay thế
**A3 (Hủy thao tác):** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không thay đổi danh sách dịch vụ.
@row Luồng ngoại lệ
**Dịch vụ không thuộc danh mục chuẩn (ARE-12):** Có dịch vụ được gửi lên không tồn tại trong danh mục dịch vụ chuẩn, hệ thống từ chối toàn bộ thao tác và thông báo: "Thông tin chưa hợp lệ, vui lòng kiểm tra lại các trường bắt buộc." **Không có quyền thao tác:** Tài khoản không phải Trưởng phòng Khai thác, hệ thống chặn xử lý và thông báo: "Tài khoản không còn quyền thực hiện thao tác này (chỉ Trưởng phòng Khai thác)." **Khu vực không còn tồn tại:** Hệ thống thông báo: "Khu vực hoặc phân công không còn tồn tại."
