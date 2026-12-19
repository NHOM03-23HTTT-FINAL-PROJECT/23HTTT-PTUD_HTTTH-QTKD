# SYS-PRC-15 – Rà soát pháp lý bảng giá

## Tác nhân

Nhân sự Pháp chế được phân công.

## Mục tiêu

Rà soát pháp lý bảng giá trước khi trình Ban Giám đốc.

## Kích hoạt

Bảng giá đã qua Rà soát kinh doanh và được phân công cho người rà soát.

## Tiền điều kiện

Người dùng đã đăng nhập, là người được giao bước Rà soát pháp lý của lượt duyệt đang chạy.

## Hậu điều kiện

Bảng giá chuyển sang bước Ban Giám đốc, hoặc trả về để chỉnh sửa, hoặc bị từ chối.

## Dòng cơ bản

1. Người rà soát mở nhiệm vụ bảng giá được giao và tiếp nhận.

2. Hệ thống hiển thị bản trình, xác nhận khách hàng, căn cứ và ý kiến bước trước.

3. Người rà soát xem xét và chọn Phê duyệt kèm ý kiến.

4. Hệ thống kiểm tra người được giao, bước hiện tại và phiên bản.

5. Hệ thống ghi quyết định và chuyển bước cho Ban Giám đốc.

## Dòng thay thế

A1 – Yêu cầu chỉnh sửa: Nhập nội dung; lượt duyệt kết thúc, bảng giá trả về người lập.

A2 – Từ chối: Nhập lý do; bảng giá Bị từ chối.

## Dòng ngoại lệ

E1 – Không phải người được giao hoặc bước đã xử lý: Hệ thống từ chối.

E2 – Thiếu ý kiến: Yêu cầu bổ sung.
