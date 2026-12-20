# SYS-OUT-06 – Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ

## Mô tả

Lập bảng tổng hợp cho một hợp đồng trong một kỳ, đối chiếu nguồn và chuyển số liệu đủ điều kiện cho Trưởng phòng Khai thác xem xét.

## Tác nhân

Nhân viên Khai thác được cấp quyền tổng hợp và trình kỳ (chính).

Trưởng phòng Khai thác là người tiếp nhận để rà soát.

## Độ ưu tiên

Cao

## Kích hoạt

Nhân viên chọn Chuẩn bị khóa kỳ cho hợp đồng đã có dữ liệu sản lượng cần đối chiếu.

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền tổng hợp dữ liệu thuộc phạm vi kỳ của hợp đồng. Kỳ tồn tại và chưa khóa.

## Hậu điều kiện

Bảng tổng hợp thể hiện số lượng theo từng nhóm, chứng từ hoặc xác nhận liên quan và các dòng chưa đủ điều kiện. Khi toàn bộ dữ liệu trong phạm vi đã đủ điều kiện, hệ thống chuyển bảng tổng hợp cho Trưởng phòng Khai thác xem xét theo SYS-OUT-07. Kỳ ở trạng thái chưa khóa trong giai đoạn này.

## Dòng cơ bản

Nhân viên chọn khách hàng, hợp đồng và kỳ. Hệ thống kiểm tra phạm vi và tải các bản ghi thuộc hợp đồng trong khoảng thời gian của kỳ. Hệ thống nhóm số lượng theo khách hàng, hợp đồng, dịch vụ, đơn vị tính và khu vực nếu có. Mỗi tổng dùng cùng đơn vị tính. Nhân viên có thể mở các dòng chi tiết của từng nhóm. Hệ thống chỉ rõ các dòng thiếu chứng từ, chưa xác nhận hoặc có yêu cầu đối soát đang mở. Các dòng này vẫn hiển thị cùng lý do và bị loại khỏi tổng đủ điều kiện khóa. Nhân viên đối chiếu bảng tổng hợp với chứng từ gốc và biên bản xác nhận. Khi toàn bộ dữ liệu thuộc hợp đồng và kỳ đã hợp lệ, nhân viên chọn Hoàn tất và chuyển xem xét. Hệ thống kiểm tra lại quyền, tình trạng kỳ, số liệu hiện hành và yêu cầu đối soát. Nếu mọi dòng đủ điều kiện và kỳ không còn yêu cầu đối soát đang mở, hệ thống chuyển bảng tổng hợp và dữ liệu đối chiếu đến Trưởng phòng Khai thác.

## Dòng thay thế

**A1 · Thiếu chứng từ hoặc chưa có xác nhận hợp lệ (bước 3–5). Hệ thống hiển thị các dòng cần xử lý và chặn chuyển xem xét. Nhân viên bổ sung căn cứ trên bản ghi hiện có qua SYS-OUT-04 hoặc phối hợp hoàn tất xác nhận nguồn SYS-ARE-15 rồi tổng hợp lại.**

**A2 · Phát hiện dữ liệu trùng hoặc sai lệch (bước 3–5).** Nhân viên đối chiếu nguồn, mở yêu cầu đối soát theo SYS-OUT-02 A2 nếu dòng đã xác nhận còn sai lệch và điều chỉnh qua SYS-OUT-04 khi có căn cứ. Kỳ được chuyển xem xét sau khi xử lý xong các dòng liên quan và kết thúc các yêu cầu đối soát.

**A3 · Thiếu bảng giá Effective (bước 3–5)**. Hệ thống hiển thị cảnh báo. Nhân viên vẫn có thể chuyển xem xét nếu sản lượng thực tế đã đủ điều kiện.

**A4 · Yêu cầu khóa kỳ từ danh sách Chuẩn bị khóa kỳ.** Nhân viên chọn Yêu cầu khóa kỳ, chọn hợp đồng và kỳ chưa khóa, xem tổng hợp và điều kiện khóa trong hộp thoại rồi chọn Gửi yêu cầu khóa kỳ. Hệ thống áp dụng cùng kiểm tra như bước 5.

## Dòng ngoại lệ

**E1 · Hợp đồng hoặc kỳ ngoài phạm vi (bước 1 hoặc 5)**. Hệ thống từ chối tải hoặc chuyển bảng tổng hợp.

**E2 · Kỳ đã khóa hoặc dữ liệu thay đổi trước khi chuyển (bước 5)**. Hệ thống báo trạng thái hiện tại. Nếu kỳ còn mở, nhân viên tải lại và kiểm tra bảng tổng hợp mới.

**E3 · Lỗi tải nguồn hoặc chuyển xem xét (bước 1–5)**. Hệ thống thông báo lỗi và cho phép thử lại. Hệ thống chỉ thông báo đã chuyển khi lưu thành công.
