# ADR 0005 — Đối soát sai lệch sau xác nhận sản lượng

- Trạng thái **Accepted** cho quyết định thiết kế.
- Ngày chốt **27/11/2026**.
- Người chốt **Minh**, người phụ trách module OUT.
- Phạm vi **US-OUT-05, US-OUT-06 và US-OUT-07**. Đặc tả luồng chính nằm ở **SYS-OUT-02 A2**. [Đặc tả SYS-OUT](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.1ujzwouwfzqx)

## Bối cảnh và phương án

Một dòng sản lượng đã xác nhận có thể bị báo sai lệch trước khi khóa kỳ. Ví dụ, biên bản ghi 100 container nhưng khách hàng báo 95 và chưa có đủ căn cứ xác định số đúng. Phiên bản hiện hành cần được giữ để truy vết, còn kỳ cần chờ kết luận đối soát trước khi được chốt.

| Phương án | Đánh đổi |
| --- | --- |
| Đối soát thủ công ngoài OUT | Ít thay đổi hệ thống và phụ thuộc người thao tác nhớ kiểm tra trước khi trình hoặc khóa. |
| Yêu cầu đối soát trên từng dòng | Backend có căn cứ chặn trình và khóa. Cần lưu yêu cầu và có thao tác mở, kết thúc theo quyền. |
| Quy trình liên phòng ban | Có thể giao việc và theo dõi phản hồi. Chi phí triển khai cao hơn vì cần phân công, thông báo và màn theo dõi. |

## Quyết định

Chọn **yêu cầu đối soát riêng trên dòng sản lượng đã xác nhận**. Nhân viên Khai thác có quyền điều chỉnh mở yêu cầu cho dòng trong phạm vi phụ trách khi kỳ chưa khóa, kể cả kỳ đã chuyển xem xét. Yêu cầu lưu lý do, người báo, người ghi nhận, thời điểm và chứng từ nếu có. Mỗi dòng có tối đa một yêu cầu đang mở.

Yêu cầu còn mở loại dòng khỏi số liệu đủ điều kiện và chặn trình hoặc khóa toàn bộ kỳ của hợp đồng. Phiên bản sản lượng đã xác nhận vẫn là phiên bản hiện hành cho đến khi có điều chỉnh hợp lệ. Lần điều chỉnh bị từ chối giữ nguyên bản ghi, phiên bản và tình trạng xác nhận. Nếu lỗi xảy ra trong lúc ghi nhận dòng mới, áp dụng [ADR 0004](0004-output-recording-and-filtering.md).

Trưởng phòng Khai thác có thẩm quyền trong phạm vi quản lý kết thúc yêu cầu khi ghi đủ kết luận và căn cứ. Có hai kết quả nghiệp vụ.

- Số liệu hiện hành đúng. Lưu kết luận và căn cứ kiểm tra phiên bản hiện hành.
- Số liệu cần sửa. Nhân viên Khai thác lưu phiên bản điều chỉnh có căn cứ. Với nội dung đã xác nhận từ UC-ARE-05, đối soát và xác nhận lại tại nguồn trước khi cập nhật OUT. Trưởng phòng kiểm tra và lưu kết luận gắn với phiên bản điều chỉnh.

Lưu điều chỉnh không tự kết thúc yêu cầu. Khi phát hiện sai lệch sau khóa, áp dụng quy trình mở khóa đặc biệt theo UC-OUT-04.

## Hệ quả kỹ thuật

- Lưu yêu cầu đối soát tách khỏi thông tin xác nhận trên dòng sản lượng. Liên kết với bản ghi nguồn OUT và phiên bản được đối chiếu. Ghi vết khi mở và kết thúc yêu cầu, gồm người thực hiện, thời điểm và kết luận.
- Kiểm tra quyền và phạm vi ở backend. Dùng ràng buộc DB để ngăn hai yêu cầu đang mở trên cùng dòng. Đồng bộ thao tác mở, kết thúc, trình và khóa bằng giao dịch sử dụng khóa của kỳ. Nếu kỳ vừa khóa, chuyển người dùng sang UC-OUT-04.
- Kiểm tra yêu cầu đang mở khi trình và khi khóa, kể cả khi yêu cầu được mở sau lúc kỳ đã chuyển xem xét. Dùng phiên bản tổng hợp hiện hành nếu có điều chỉnh sản lượng.
- Kiểm thử từ chối mở hai yêu cầu cùng dòng, từ chối kết thúc ngoài thẩm quyền, chặn khóa sau khi đã trình, giữ nguyên phiên bản khi điều chỉnh lỗi, và gỡ chặn khi yêu cầu được kết thúc hợp lệ.

ADR này ghi nhận quyết định thiết kế. Tính năng yêu cầu đối soát còn ở bước chuẩn bị triển khai.
