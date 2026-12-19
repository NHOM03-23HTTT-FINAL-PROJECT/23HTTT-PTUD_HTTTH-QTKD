@title SYS-ARE-10 – Phân công nhân sự phụ trách khu vực khai thác
@note nguồn từ us-are-09
@row Tên UC
10.Phân công nhân sự phụ trách khu vực khai thác
@row Use case ID
SYS-ARE-10
@row Mô tả
Cho phép Trưởng phòng Khai thác phân công Nhân viên Khai thác phụ trách một khu vực kể từ ngày được chọn, kết thúc phân công khi điều chuyển, hoặc hủy phân công chưa đến ngày bắt đầu. Hệ thống chỉ chấp nhận tài khoản Khai thác đang hoạt động, chặn phân công trùng, bắt buộc lý do khi kết thúc và ghi nhật ký (ARE-11). Danh sách phân công đang hiệu lực là căn cứ để phân hệ Sản lượng kiểm tra thẩm quyền ghi nhận, ký xác nhận sản lượng theo địa bàn (ARE-10).
@row Actor
Trưởng phòng Khai thác
@row Độ ưu tiên
Cao (High)
@row Trigger
Người dùng chọn "Chỉnh sửa" ▸ "Phân công nhân sự" hoặc nút "Phân công nhân sự" tại tab Nhân sự phụ trách của màn hình Chi tiết khu vực (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống với vai trò Trưởng phòng Khai thác (quyền quản lý khu vực). Khu vực tồn tại trong hệ thống. Nhân sự được phân công có tài khoản đang hoạt động với vai trò Nhân viên Khai thác.
@row Hậu điều kiện
**Thành công:** Phân công mới được lưu với khu vực, nhân viên và ngày bắt đầu phụ trách; nhân viên xuất hiện trong tab Nhân sự phụ trách; phiên bản hồ sơ khu vực không thay đổi; nhật ký ghi nhận người được phân công, người thực hiện và thời điểm. **Thất bại:** Không có phân công mới, danh sách nhân sự phụ trách giữ nguyên.
@row Luồng cơ bản
Người dùng mở màn hình Chi tiết khu vực và chọn "Phân công nhân sự". Hệ thống mở hộp thoại "Phân công nhân sự phụ trách" và tải danh mục Nhân viên Khai thác đang hoạt động, loại trừ những người đang phụ trách khu vực. Người dùng chọn "Nhân viên Khai thác", chọn "Phụ trách từ ngày" (mặc định là ngày hiện tại) và chọn "Phân công". Hệ thống kiểm tra quyền thao tác; kiểm tra tài khoản được chọn tồn tại, đang hoạt động và có vai trò Nhân viên Khai thác; kiểm tra nhân viên chưa có phân công còn hiệu lực tại khu vực. Hệ thống lưu phân công gồm khu vực, nhân viên và thời điểm bắt đầu phụ trách (00:00 ngày đã chọn theo giờ địa phương); không thay đổi phiên bản hồ sơ khu vực. Hệ thống ghi nhật ký Audit log hành động "Phân công nhân sự" gồm họ tên và tài khoản của nhân viên, người thực hiện và thời điểm (ARE-11). Hệ thống thông báo "Đã phân công nhân sự" và cập nhật danh sách tại tab Nhân sự phụ trách.
@row Luồng thay thế
**A2 (Lối tắt):** Trưởng phòng Khai thác chọn menu "Phân công nhân sự", chọn khu vực để mở thẳng hộp thoại. **A3 (Hủy thao tác):** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không lưu phân công. **A8a (Kết thúc phân công):** Tại tab Nhân sự phụ trách, người dùng chọn "Kết thúc" ở dòng nhân viên; hệ thống mở hộp thoại "Kết thúc phân công?" yêu cầu nhập "Lý do" (bắt buộc). Người dùng xác nhận "Kết thúc phân công"; hệ thống kiểm tra phân công thuộc đúng khu vực và còn hiệu lực, ghi ngày kết thúc là thời điểm hiện tại, gỡ nhân viên khỏi danh sách phụ trách và ghi nhật ký "Kết thúc phân công <Họ tên> (<Tài khoản>). Lý do: …" (ARE-11). **A8b (Hủy phân công chưa đến ngày bắt đầu):** Tại A8a, nếu ngày bắt đầu phụ trách vẫn ở sau thời điểm hiện tại, phân công chưa có hiệu lực nên hệ thống hủy bản ghi phân công thay vì ghi ngày kết thúc, gỡ nhân viên khỏi danh sách và ghi nhật ký "Hủy phân công <Họ tên> (<Tài khoản>) (chưa đến ngày bắt đầu …). Lý do: …" (ARE-11). **A8c (Hết hiệu lực phân công):** Phân công đã có ngày kết thúc không còn hiển thị trong danh sách đang phụ trách và không còn được tính là nhân sự phụ trách địa bàn, không cần thao tác thu hồi thêm.
@row Luồng ngoại lệ
**Thiếu thông tin bắt buộc:** Chưa chọn nhân viên hoặc ngày bắt đầu, hệ thống chặn gửi và thông báo: "Vui lòng chọn nhân viên." / "Vui lòng chọn ngày bắt đầu phụ trách." **Nhân viên đã được phân công:** Nhân viên đang có phân công còn hiệu lực tại khu vực, hệ thống từ chối và thông báo: "Nhân viên này đang phụ trách khu vực. Chọn nhân viên khác hoặc kết thúc phân công hiện tại trước." **Tài khoản không hợp lệ:** Tài khoản không tồn tại, không còn hoạt động hoặc không phải Nhân viên Khai thác, hệ thống từ chối phân công và thông báo lỗi tương ứng. **Thiếu lý do kết thúc:** Hệ thống chặn gửi và đánh dấu trường lý do: "Vui lòng nhập lý do kết thúc phân công." **Phân công không còn hiệu lực:** Phân công đã kết thúc hoặc không thuộc khu vực đang xem, hệ thống thông báo: "Khu vực hoặc phân công không còn tồn tại." **Không có quyền thao tác:** Tài khoản không phải Trưởng phòng Khai thác, hệ thống chặn xử lý và thông báo: "Tài khoản không còn quyền thực hiện thao tác này (chỉ Trưởng phòng Khai thác)." **Hết phiên làm việc:** Hệ thống tự động đăng xuất và chuyển về trang Đăng nhập.
