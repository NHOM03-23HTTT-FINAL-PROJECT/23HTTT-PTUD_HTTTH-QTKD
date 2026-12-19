@title SYS-ARE-06 – Điều chuyển vị trí phân cấp khu vực (Re-parenting)
@note nguồn từ us-are-05
@row Tên UC
6. Điều chuyển vị trí phân cấp khu vực (Re-parenting)
@row Use case ID
SYS-ARE-06
@row Mô tả
Cho phép Trưởng phòng Khai thác hoặc Nhân viên Khai thác được phân quyền chuyển một khu vực đang có sang trực thuộc khu vực cấp cha khác khi tái quy hoạch bến bãi. Hệ thống cho xem trước cấp và đường dẫn mới của khu vực cùng toàn bộ phân khu con, chặn vòng lặp và vượt quá 3 cấp (ARE-03), kiểm tra tên không trùng trong khu vực cha mới (ARE-02), đồng bộ cấp và đường dẫn phân cấp của cả nhánh. Mã khu vực giữ nguyên nên mọi bảng giá, hợp đồng, phiếu sản lượng đã tham chiếu không bị đứt liên kết; thao tác được ghi nhật ký (ARE-11).
@row Actor
Trưởng phòng Khai thác, Nhân viên Khai thác (được phân quyền cập nhật khu vực)
@row Độ ưu tiên
Trung bình (Medium)
@row Trigger
Người dùng chọn "Chỉnh sửa" ▸ "Điều chỉnh phân cấp" tại màn hình Chi tiết khu vực (SYS-ARE-05).
@row Tiền điều kiện
Người dùng đã đăng nhập hệ thống và có quyền cập nhật khu vực. Khu vực cần điều chuyển đang tồn tại trong hệ thống. Khu vực cấp cha mới đang tồn tại và ở Cấp 1 hoặc Cấp 2.
@row Hậu điều kiện
**Thành công:** Khu vực trực thuộc khu vực cấp cha mới; khu vực cha, Cấp và Đường dẫn phân cấp của khu vực cùng toàn bộ phân khu con được cập nhật đồng bộ; phiên bản các hồ sơ bị thay đổi tăng thêm 1; mã khu vực giữ nguyên nên các bảng giá, hợp đồng, phiếu sản lượng đã tham chiếu vẫn giữ liên kết; nhật ký ghi nhận đường dẫn trước và sau. **Thất bại:** Cấu trúc phân cấp giữ nguyên, không ghi nhật ký.
@row Luồng cơ bản
Người dùng mở màn hình Chi tiết khu vực và chọn "Chỉnh sửa" ▸ "Điều chỉnh phân cấp". Hệ thống thực hiện SYS-ARE-02 – Thiết lập cấu trúc phân cấp mặt bằng cảng (hộp thoại "Chọn khu vực cấp cha") cho khu vực đang sửa; các khu vực không thể chọn được đánh dấu kèm lý do (chính khu vực đang sửa, phân khu con trực thuộc, khu vực Cấp 3, khu vực khiến phân khu con vượt quá Cấp 3, khu vực cha hiện tại). Người dùng duyệt cây hoặc tìm theo mã/tên, chọn khu vực cấp cha mới và nhấn "Chọn khu vực này". Hệ thống hiển thị hộp thoại "Lưu thay đổi cấu trúc phân cấp?" với bảng đối chiếu Cấp và Đường dẫn trước → sau của khu vực và từng phân khu con trực thuộc. Người dùng chọn "Lưu thay đổi". Hệ thống kiểm tra quyền thao tác và phiên bản hồ sơ đang xem để tránh ghi đè thay đổi của người khác. Hệ thống kiểm tra lại các ràng buộc tại máy chủ: khu vực cha mới tồn tại; không phải chính khu vực hoặc phân khu con của nó; không ở Cấp 3; độ sâu của cả nhánh sau khi chuyển không vượt quá 3 cấp (ARE-03); tên khu vực không trùng với khu vực khác trực thuộc khu vực cha mới (ARE-02). Hệ thống cập nhật khu vực cha, Cấp = Cấp của khu vực cha + 1 và Đường dẫn phân cấp mới (ví dụ: /KV-DV/KV-DV-B01); đồng bộ Cấp và Đường dẫn của toàn bộ phân khu con; tăng phiên bản các hồ sơ bị thay đổi. Mã khu vực không thay đổi. Hệ thống ghi nhật ký Audit log hành động "Điều chuyển khu vực cha" gồm người thực hiện, thời điểm, đường dẫn cũ và đường dẫn mới (ARE-11). Hệ thống thông báo điều chỉnh phân cấp thành công, làm mới màn hình Chi tiết khu vực.
@row Luồng thay thế
**A3 (Chọn đúng khu vực cha hiện tại):** Hệ thống đánh dấu "Không thay đổi" và không cho xác nhận; cấu trúc phân cấp giữ nguyên.
**A4 (Chọn lại khu vực cha):** Tại hộp thoại xác nhận, người dùng chọn "Chọn lại khu vực cha"; hệ thống quay lại bước 2.
**A5 (Hủy thao tác):** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không lưu thay đổi và giữ nguyên màn hình Chi tiết khu vực.
**A6 (Lối tắt):** Trưởng phòng Khai thác chọn menu "Đổi khu vực cha", chọn khu vực để mở thẳng thao tác này.
@row Luồng ngoại lệ
**Các ngoại lệ khi chọn khu vực cấp cha (vượt quá giới hạn 3 cấp, vòng lặp phân cấp, khu vực cha đang Tạm ngưng): xử lý theo luồng ngoại lệ của SYS-ARE-02.** **Phân khu con vượt quá 3 cấp (ARE-03):** Hệ thống từ chối và thông báo: "Khu vực đang sửa có phân khu con trực thuộc; chuyển sang khu vực cha này sẽ đẩy các phân khu con xuống quá Cấp 3 (ARE-03). Hãy chọn khu vực Cấp 1." **Khu vực cha không còn tồn tại:** Hệ thống thông báo: "Khu vực được chọn không còn trong danh mục. Vui lòng chọn lại trên sơ đồ phân cấp." **Trùng tên trong khu vực cha mới (ARE-02):** Hệ thống từ chối và thông báo: "<Khu vực cha> đã có khu vực "<Tên>" (<Mã>). Đổi tên khu vực trước hoặc chọn khu vực cấp cha khác." **Xung đột cập nhật đồng thời:** Hồ sơ đã được người khác cập nhật sau khi mở, hệ thống từ chối lưu và thông báo: "Dữ liệu khu vực đã được cập nhật bởi người khác. Vui lòng tải lại trang để xem bản mới nhất trước khi điều chỉnh khu vực cấp cha." **Không có quyền thao tác:** Tài khoản không có quyền cập nhật khu vực, hệ thống chặn xử lý và báo lỗi không có quyền.
