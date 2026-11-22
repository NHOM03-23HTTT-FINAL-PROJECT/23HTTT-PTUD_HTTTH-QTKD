# SYS-CTR-09 — Phê duyệt hợp đồng/phụ lục

Nguồn: US-CTR-06 – Phê duyệt hợp đồng ở cấp Ban Giám đốc; US-CTR-14 – Phê duyệt phụ lục ở cấp Ban Giám đốc (gộp vào US-CTR-06).

| Mục | Nội dung |
|---|---|
| Tên UC | Phê duyệt hợp đồng/phụ lục |
| Use case ID | SYS-CTR-09 |
| Tác nhân | Thành viên Ban Giám đốc có thẩm quyền và được giao phê duyệt. |
| Mục tiêu | Cho phép thành viên Ban Giám đốc có thẩm quyền xem xét hồ sơ hợp đồng hoặc phụ lục đã hoàn thành rà soát của Trưởng phòng Kinh doanh và Phòng Pháp chế, đưa ra quyết định phê duyệt, yêu cầu chỉnh sửa hoặc từ chối, bảo đảm chỉ những hồ sơ đáp ứng đầy đủ điều kiện mới được chuyển sang quy trình ký kết. |
| Kích hoạt | Thành viên Ban Giám đốc nhận thông báo được phân công hoặc truy cập danh sách hồ sơ hợp đồng, phụ lục đã được Phòng Pháp chế kết luận đạt yêu cầu và trình lên phê duyệt. |

## Tiền điều kiện

1. Thành viên Ban Giám đốc đã đăng nhập vào hệ thống.
2. Hồ sơ (hợp đồng hoặc phụ lục) đang ở trạng thái Đang rà soát (Under Review).
3. Các bước rà soát bắt buộc trước đó, bao gồm Trưởng phòng Kinh doanh và Pháp chế, đã được chấp thuận hợp lệ trong cùng lượt duyệt.
4. Phòng Pháp chế đã ghi nhận kết luận rà soát và trình hồ sơ đạt yêu cầu lên Ban Giám đốc.
5. Người dùng là người được giao chính thức tại bước Ban Giám đốc (do Giám đốc phân công hoặc tự nhận theo SYS-CTR-10) và có thẩm quyền phê duyệt hồ sơ.
6. Hồ sơ có đầy đủ bản hợp đồng hoặc phụ lục, các tài liệu liên quan và kết quả rà soát trước đó; bước hiện tại chưa được xử lý.

## Hậu điều kiện

1. Nếu phê duyệt hợp lệ và toàn bộ các bước bắt buộc đã hoàn thành, hồ sơ chuyển sang Đã duyệt (Approved).
2. Hồ sơ Approved không được chỉnh sửa trực tiếp; phiên bản được phê duyệt và kết quả các bước rà soát được lưu để truy vết (US-CTR-14, AC-03).
3. Nhân viên Kinh doanh được thông báo kết quả để thực hiện quy trình ký kết theo UC-CTR-03 (US-CTR-07 – Quản lý quá trình ký kết hợp đồng).
4. Nếu yêu cầu chỉnh sửa, hồ sơ chuyển sang Revision Requested và phải được trình lại từ Trưởng phòng Kinh doanh sau khi chỉnh sửa.
5. Nếu từ chối, hồ sơ chuyển sang Rejected, lượt duyệt hiện tại kết thúc và không được chuyển sang ký kết.
6. Hệ thống lưu người quyết định, thời điểm, kết quả, ý kiến/lý do và phiên bản hồ sơ được xem xét.

## Dòng cơ bản

1. Thành viên Ban Giám đốc truy cập danh sách hồ sơ hợp đồng và phụ lục đang chờ phê duyệt.
2. Hệ thống hiển thị các hồ sơ được giao cho người dùng xử lý tại bước Ban Giám đốc, có cột loại hồ sơ (Hợp đồng / Phụ lục).
3. Thành viên Ban Giám đốc chọn hồ sơ cần xem xét.
4. Hệ thống kiểm tra quyền phê duyệt, bước hiện tại, tình trạng lượt duyệt và kết quả các bước rà soát bắt buộc trước đó.
5. Hệ thống hiển thị thông tin hồ sơ, khách hàng, các điều khoản, tài liệu đính kèm, kết quả rà soát của Trưởng phòng Kinh doanh và kết luận Pháp chế trong phạm vi được phép xem.
6. Thành viên Ban Giám đốc chọn **Tiếp nhận**.
7. Hệ thống ghi nhận người và thời điểm tiếp nhận; bước Phê duyệt chuyển từ Chờ tiếp nhận sang Đang rà soát.
8. Thành viên Ban Giám đốc xem xét nội dung hồ sơ cùng các ý kiến và kết luận rà soát trước đó.
9. Thành viên Ban Giám đốc chọn **Phê duyệt** và nhập ý kiến phê duyệt.
10. Hệ thống kiểm tra ý kiến bắt buộc, người được giao, thẩm quyền, bước hiện tại và phiên bản hồ sơ.
11. Hệ thống kiểm tra toàn bộ các bước phê duyệt bắt buộc đã hoàn thành hợp lệ và bước Ban Giám đốc là bước cuối cùng của tuyến duyệt.
12. Hệ thống ghi nhận quyết định phê duyệt của Ban Giám đốc, bao gồm người quyết định, thời điểm, ý kiến và phiên bản hồ sơ được duyệt.
13. Hệ thống hoàn tất lượt duyệt và cập nhật hồ sơ từ Under Review sang Approved.
14. Hệ thống khóa việc chỉnh sửa trực tiếp phiên bản hồ sơ đã duyệt, lưu kết quả phê duyệt và toàn bộ lịch sử rà soát.
15. Hệ thống thông báo kết quả phê duyệt cho Nhân viên Kinh doanh phụ trách và các bên liên quan trong phạm vi được phân quyền.
16. Nhân viên Kinh doanh tiếp nhận kết quả phê duyệt để thực hiện quy trình ký kết và lưu trữ theo UC-CTR-03 (US-CTR-07 – Quản lý quá trình ký kết hợp đồng). Người ký đại diện công ty mặc định là thành viên Ban Giám đốc đã phê duyệt hồ sơ.

## Dòng thay thế

### A1 — Ban Giám đốc yêu cầu chỉnh sửa (tại bước 9)

1. Thành viên Ban Giám đốc chọn **Yêu cầu chỉnh sửa**.
2. Hệ thống hiển thị phần nhập nội dung cần chỉnh sửa và lý do yêu cầu.
3. Thành viên Ban Giám đốc nhập nội dung cần chỉnh sửa và xác nhận.
4. Hệ thống ghi nhận yêu cầu, chuyển hồ sơ sang Revision Requested và dừng lượt duyệt hiện tại.
5. Hệ thống thông báo yêu cầu chỉnh sửa cho Nhân viên Kinh doanh và Trưởng phòng Kinh doanh.
6. Nhân viên Kinh doanh chỉnh sửa hồ sơ theo SYS-CTR-03 – Chỉnh sửa hồ sơ hợp đồng (US-CTR-16 – Chỉnh sửa hồ sơ hợp đồng hoặc phụ lục) và trình lại hồ sơ theo SYS-CTR-04 – Trình duyệt hợp đồng từ bước Trưởng phòng Kinh doanh. Kết quả duyệt trên phiên bản cũ không tự động được áp dụng cho phiên bản mới.

### A2 — Ban Giám đốc từ chối hồ sơ (tại bước 9)

1. Thành viên Ban Giám đốc chọn **Từ chối**.
2. Hệ thống yêu cầu nhập lý do từ chối.
3. Thành viên Ban Giám đốc nhập lý do và xác nhận.
4. Hệ thống ghi nhận quyết định từ chối, chuyển hồ sơ sang Rejected và kết thúc lượt duyệt hiện tại.
5. Hệ thống thông báo kết quả và lý do từ chối cho Nhân viên Kinh doanh và Trưởng phòng Kinh doanh.
6. Hồ sơ không được chuyển sang quy trình ký kết.

### A3 — Chuyển sang nghiệp vụ ký kết chưa thành công (sau bước 15)

1. Hệ thống đã ghi nhận hồ sơ Approved nhưng việc thông báo hoặc chuyển tiếp sang nghiệp vụ ký kết gặp lỗi tạm thời.
2. Hệ thống giữ nguyên kết quả phê duyệt và phiên bản đã duyệt, ghi nhận phần công việc còn chờ xử lý.
3. Hệ thống cho phép xử lý lại phần chuyển tiếp chưa thành công theo phần công việc đã ghi nhận ở A3.2 mà không yêu cầu phê duyệt lại hoặc tạo trùng lượt duyệt.

### A4 — Hồ sơ là phụ lục hợp đồng (tại bước 5 và 8)

1. Hệ thống hiển thị thêm hợp đồng gốc, nội dung điều chỉnh của phụ lục và kết quả rà soát của các bộ phận, gồm kết luận đối chiếu của Pháp chế (US-CTR-14, AC-01).
2. Thành viên Ban Giám đốc xem xét và tiếp tục từ bước 9 (phê duyệt), A1 (yêu cầu chỉnh sửa) hoặc A2 (từ chối) (US-CTR-14, AC-04, AC-05).

## Dòng ngoại lệ

### E4.1 — Người dùng không có thẩm quyền hoặc không phải người được giao chính thức (tại bước 4)

- Hệ thống từ chối thao tác phê duyệt.

### E4.2 — Hồ sơ đã được xử lý hoặc lượt duyệt đã kết thúc (tại bước 4)

- Nếu bước hiện tại đã được xử lý, hồ sơ bị trả sửa, bị từ chối hoặc lượt duyệt đã kết thúc, hệ thống không cho ghi nhận thêm quyết định trên lượt cũ.

### E10.1 — Thiếu ý kiến hoặc lý do bắt buộc (tại bước 10)

- Nếu thiếu ý kiến phê duyệt, nội dung/lý do chỉnh sửa hoặc lý do từ chối, hệ thống yêu cầu bổ sung và không ghi nhận quyết định.

### E10.2 — Phiên bản hồ sơ không khớp phiên bản được trình (tại bước 10)

- Hệ thống không ghi nhận phê duyệt và yêu cầu kiểm tra lại.

### E11 — Bước bắt buộc trước đó chưa được chấp thuận (tại bước 11)

- Nếu chưa có kết quả chấp thuận hợp lệ của Trưởng phòng Kinh doanh, Pháp chế hoặc bước bắt buộc khác, hệ thống không cho phê duyệt vượt bước.

### E12 — Có nhiều yêu cầu phê duyệt đồng thời (tại bước 12)

- Hệ thống chỉ ghi nhận một quyết định hợp lệ, không hoàn tất lượt duyệt nhiều lần.

### E13 — Không thể lưu quyết định và cập nhật trạng thái nhất quán (tại bước 13)

- Hệ thống không thông báo phê duyệt thành công và không chuyển hồ sơ sang ký kết.

### E15 — Thông báo hoặc chuyển tiếp nghiệp vụ gặp lỗi (tại bước 15)

- Phê duyệt đã ghi nhận thành công được giữ nguyên, hồ sơ giữ trạng thái Approved; hệ thống lưu phần công việc cần xử lý lại.
