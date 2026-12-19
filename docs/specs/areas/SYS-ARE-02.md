# SYS-ARE-02 – Thiết lập cấu trúc phân cấp mặt bằng cảng

## Mô tả

Cho phép người dùng chọn khu vực cấp cha trên sơ đồ phân cấp (tối đa 3 cấp: Cấp 1 → Cấp 2 → Cấp 3). Hệ thống kiểm soát độ sâu, chặn vòng lặp và tính đường dẫn phân cấp.

## Tác nhân

Trưởng phòng Khai thác, Nhân viên Khai thác (khi điều chỉnh khu vực được phân công)

## Độ ưu tiên

Cao (High)

## Kích hoạt

Người dùng chọn ô "Khu vực cấp cha" khi tạo mới (SYS-ARE-01), khi chỉnh sửa (SYS-ARE-03) hoặc chọn "Điều chỉnh phân cấp" tại chi tiết khu vực (SYS-ARE-06).

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền tạo hoặc cập nhật khu vực.

## Hậu điều kiện

**Thành công:** Khu vực cấp cha được chọn trên biểu mẫu; quan hệ phân cấp chỉ được ghi nhận khi lưu hồ sơ. **Hủy:** Giữ nguyên lựa chọn cũ.

## Dòng cơ bản

1. Người dùng mở ô "Khu vực cấp cha".
2. Hệ thống hiển thị hộp thoại "Chọn khu vực cấp cha" dạng cây phân cấp.
3. Người dùng duyệt cây hoặc tìm theo mã, tên rồi chọn một khu vực.
4. Hệ thống kiểm tra: khu vực cha ở Cấp 1 hoặc Cấp 2; không phải chính khu vực đang sửa hay phân khu con của nó; phân khu con sau điều chỉnh không vượt Cấp 3.
5. Hệ thống hiển thị trước Cấp và Đường dẫn phân cấp nếu chọn khu vực đó.
6. Người dùng chọn "Chọn khu vực này".
7. Hệ thống điền khu vực cấp cha vào biểu mẫu.

## Dòng thay thế

**A3 (Khu vực Cấp 1):** Khi tạo mới, người dùng không chọn hoặc bỏ chọn khu vực cha; khu vực là Cấp 1.

**A6 (Hủy):** Người dùng chọn "Hủy"; hộp thoại đóng, lựa chọn không đổi.

## Dòng ngoại lệ

**Lựa chọn không hợp lệ (vượt 3 cấp, chọn chính nó, chọn phân khu con, chọn đúng cha hiện tại):** Hệ thống nêu lý do và khóa nút xác nhận.

**Khu vực cha đang Tạm ngưng:** Hệ thống cảnh báo phân khu sẽ chịu ràng buộc theo khu vực cha; nút đổi thành "Vẫn chọn khu vực này".

**Không tìm thấy:** Hệ thống báo không có khu vực khớp từ khóa.
