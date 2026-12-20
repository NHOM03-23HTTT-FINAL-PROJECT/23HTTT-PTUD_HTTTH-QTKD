# SYS-PRC-13 – Theo dõi tiến độ duyệt bảng giá

## Mô tả

Cho phép Nhân viên Kinh doanh có quyền xem bảng giá theo dõi bước đang xử lý, người được giao, các bước đã hoàn thành và còn lại; tra cứu lịch sử từng lượt trình, kể cả lượt bị trả sửa, từ chối hoặc rút.

## Tác nhân

Nhân viên Kinh doanh có quyền xem bảng giá đã trình.

## Độ ưu tiên

Cao

## Kích hoạt

Người dùng xem khối "Tiến độ phê duyệt" trên màn hình chi tiết một bảng giá.

## Tiền điều kiện

Đã đăng nhập, có quyền xem bảng giá và lịch sử trong phạm vi được cấp; bảng giá đã tồn tại.

## Hậu điều kiện

Hiển thị tiến độ hiện hành và lịch sử từng lượt theo quyền. Thao tác xem không làm đổi trạng thái hồ sơ, không bắt đầu rà soát, không hoàn tất bước và không đổi phân công.

## Dòng cơ bản

1. Người dùng mở chi tiết bảng giá và xem khối "Tiến độ phê duyệt" (các lượt cũ nằm trong "Lịch sử trình duyệt").

2. Hệ thống kiểm tra quyền theo hồ sơ, lượt và tài liệu liên quan.

3. Đọc trạng thái, lượt hiện hành hoặc gần nhất, các bước, phân công và lịch sử từ dữ liệu đã ghi; không dựng lại lịch sử từ cấu hình hiện tại.

4. Hiển thị bước đã xong, hiện tại và còn lại. Chờ phân công phải hiện người chịu trách nhiệm phân công; sau khi giao, hiện assignee, người giao, thời điểm và Chờ xử lý. Bảng giá giữ Chờ duyệt trong cả hai trạng thái bước.

5. Cho chọn bước hoặc lượt cũ để xem người, thời điểm, kết quả, ý kiến và đúng bản trình. Phân biệt rút theo SYS-PRC-10 với dừng lượt do hợp đồng bị hủy; không suy từ kết quả kỹ thuật Withdrawn rằng hồ sơ luôn về Draft.

6. Làm mới trả dữ liệu nhất quán của hồ sơ, lượt và bước; việc xem không bắt đầu rà soát hoặc tạo quyền duyệt.

## Dòng thay thế

A1 tại bước 3 — Chưa từng trình: hiển thị "Chưa trình duyệt". A2 tại bước 4 — Lượt đã kết thúc: hiển thị kết quả cuối; không hiển thị nhiệm vụ đang chờ của lượt đó. A3 tại bước 4 — Chờ phân công BGĐ: hiển thị Chờ phân công và người có thẩm quyền phân công theo quy ước ở SYS-PRC-11, không hiển thị assignee giả. A4 tại bước 5 — Nhiều lượt hoặc nhiều phiên bản: cho chọn đúng lượt thuộc bảng giá hoặc phiên bản đang xem, không trộn lịch sử. A5 tại bước 5 — Người dùng yêu cầu sửa hoặc xóa lịch sử: chức năng tra cứu không cho phép thực hiện; việc xem cũng không tạo quyền duyệt hoặc làm bước bắt đầu rà soát.

## Dòng ngoại lệ

E1 tại bước 2 hoặc 5 — Không có quyền: không trả dữ liệu hồ sơ hoặc tài liệu ngoài phạm vi. E2 tại bước 3 — Hồ sơ không tồn tại hoặc liên kết không hợp lệ: thông báo phù hợp, không dựng tiến độ giả. E3 tại bước 3 hoặc 6 — Không tải được dữ liệu: báo chưa tải được, cho phép thử lại; không hiển thị thất bại tải như một quyết định từ chối. E4 tại bước 5 — Thiếu dữ liệu lịch sử cũ: chỉ rõ thông tin chưa có; không suy diễn người hoặc thời điểm từ cấu hình hiện tại.
