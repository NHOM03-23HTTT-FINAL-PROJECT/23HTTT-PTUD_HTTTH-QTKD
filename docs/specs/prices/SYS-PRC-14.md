# SYS-PRC-14 – Tra cứu bảng giá và lịch sử phiên bản

## Tác nhân

Nhân viên Kinh doanh (bảng giá mình phụ trách), Trưởng phòng Kinh doanh, Trưởng phòng Kế toán (bảng giá đã áp dụng), Ban Giám đốc (bảng giá đã áp dụng hoặc được giao duyệt).

## Mục tiêu

Tìm đúng phiên bản, đơn giá và thuế suất áp dụng tại một ngày hoặc một kỳ; xem chuỗi phiên bản và lịch sử xử lý của bảng giá. (US-PRC-17)

## Kích hoạt

Người dùng chọn "Bảng giá" trong phân hệ Bảng giá, hoặc chọn nhóm hồ sơ "Bảng giá" trên màn hình chi tiết khách hàng.

## Tiền điều kiện

- Người dùng đã đăng nhập (UC-CHUNG-01) và có quyền xem bảng giá.

## Hậu điều kiện

- Hệ thống chỉ hiển thị bảng giá thuộc phạm vi xem bảng giá của người dùng.

- Không tạo, sửa bảng giá; không thay đổi đơn giá đã lưu trên bảng thanh toán; lịch sử không bị sửa hoặc xóa.

## Dòng cơ bản

1. Người dùng mở danh sách bảng giá. Hệ thống kiểm tra quyền; nếu mở từ hồ sơ khách hàng, hệ thống điền sẵn khách hàng.

2. Người dùng lọc theo khách hàng, hợp đồng, nhóm hoặc loại dịch vụ, khu vực (nếu có), trạng thái và thời gian hiệu lực.

3. Hệ thống hiển thị danh sách: mã bảng giá, hợp đồng, phiên bản, phạm vi áp dụng, trạng thái và khoảng áp dụng thực tế.

4. Người dùng nhập ngày hoặc kỳ cần tra. Hệ thống xác định phiên bản áp dụng cho từng dịch vụ theo thời gian áp dụng thực tế (US-PRC-12) và hiển thị đơn giá, thuế suất, khoảng áp dụng. Phiên bản đã Bị thay thế hoặc Hết hiệu lực vẫn được hiển thị cho khoảng ngày từng áp dụng.

5. Người dùng chọn một bảng giá. Hệ thống hiển thị dòng giá, chuỗi phiên bản (từ bảng gốc tới phiên bản mới nhất, kèm khoảng áp dụng và trạng thái) và lịch sử xử lý (người thực hiện, thời điểm, hành động, trạng thái trước và sau, ghi chú) ở hai phần riêng.

6. Hệ thống liệt kê các bảng thanh toán đã dùng bảng giá này; người dùng chỉ mở được bảng mình có quyền xem. Use Case kết thúc.

## Dòng thay thế

**A1 — Khách hàng đang Tạm ngưng** - Hệ thống vẫn hiển thị các bảng giá đã có theo quyền. **A4.1 — Đổi phiên bản giữa kỳ** - Hệ thống tách kết quả thành các khoảng áp dụng, mỗi khoảng có đơn giá và thuế suất riêng. **A4.2 — Không có giá cho ngày cần tra** - Hệ thống chỉ rõ dịch vụ và khoảng ngày chưa có giá, gợi ý báo Phòng Kinh doanh. **A4.3 — Nhiều giá cùng khớp phạm vi và ngày** - Hệ thống hiển thị tất cả, đánh dấu cần Phòng Kinh doanh làm rõ và không tự chọn một bảng giá.

## Dòng ngoại lệ

**E1 — Không có quyền hoặc bảng giá ngoài phạm vi** - Hệ thống từ chối truy cập, kể cả khi người dùng mở bằng đường dẫn trực tiếp. **E3 — Không thể tải bảng giá hoặc lịch sử** - Hệ thống thông báo lỗi, giữ điều kiện lọc và cho phép tải lại.
