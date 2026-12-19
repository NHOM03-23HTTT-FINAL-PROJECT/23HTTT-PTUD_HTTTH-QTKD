# SYS-CTR-08 — Rà soát pháp lý hợp đồng/phụ lục

Nguồn: US-CTR-05 – Rà soát pháp lý hợp đồng; US-CTR-13 – Rà soát pháp lý phụ lục hợp đồng (gộp vào US-CTR-05).

| Mục | Nội dung |
|---|---|
| Tên UC | Rà soát pháp lý hợp đồng/phụ lục |
| Use case ID | SYS-CTR-08 |
| Tác nhân | Chính: Nhân viên Pháp chế. Phối hợp: Các phòng ban chuyên môn có liên quan. |
| Mục tiêu | Cho phép Nhân viên Pháp chế rà soát hồ sơ hợp đồng hoặc phụ lục đã được Trưởng phòng Kinh doanh chấp thuận và được Trưởng phòng Pháp chế phân công rà soát (SYS-CTR-10), kiểm tra tính đầy đủ, hợp lệ và pháp lý của hồ sơ (với phụ lục: đối chiếu với hợp đồng gốc và các phụ lục liên quan để bảo đảm không mâu thuẫn, không chồng lấn hiệu lực), phối hợp với các phòng ban chuyên môn khi cần, ghi nhận kết luận rà soát và trình hồ sơ đạt yêu cầu lên Ban Giám đốc. |
| Kích hoạt | Nhân viên Pháp chế nhận thông báo được phân công hoặc truy cập danh sách hồ sơ hợp đồng, phụ lục được giao rà soát sau khi đã có kết quả chấp thuận của Trưởng phòng Kinh doanh. |

## Tiền điều kiện

1. Nhân viên Pháp chế đã đăng nhập vào hệ thống.
2. Hồ sơ (hợp đồng hoặc phụ lục) đang ở trạng thái Đang rà soát (Under Review).
3. Bước rà soát Trưởng phòng Kinh doanh đã được chấp thuận hợp lệ trong lượt duyệt hiện tại.
4. Người dùng là người được giao chính thức tại bước Rà soát pháp lý của lượt duyệt hiện tại, do Trưởng phòng Pháp chế phân công hoặc tự nhận (SYS-CTR-10).
5. Hồ sơ có bản hợp đồng hoặc phụ lục, tài liệu liên quan và kết quả rà soát của Trưởng phòng Kinh doanh; bước Pháp chế chưa được xử lý.

## Hậu điều kiện

1. Nếu đạt yêu cầu, kết luận rà soát pháp lý được lưu cùng hồ sơ và bước Pháp chế được ghi nhận chấp thuận; với phụ lục, kết luận ghi rõ kết quả đối chiếu với hợp đồng gốc và các phụ lục liên quan.
2. Hồ sơ đạt yêu cầu được trình lên Ban Giám đốc ngay trong thao tác chấp thuận; bước Phê duyệt chuyển sang Chờ phân công (SYS-CTR-10); hồ sơ vẫn ở trạng thái Under Review.
3. Nếu yêu cầu chỉnh sửa hoặc bổ sung, hồ sơ chuyển sang Revision Requested và dừng lượt duyệt hiện tại.
4. Nếu từ chối, hồ sơ chuyển sang Rejected, quy trình phê duyệt hiện tại kết thúc.
5. Hệ thống lưu kết luận, ý kiến/lý do, người thực hiện, thời điểm và phiên bản hồ sơ được rà soát.

## Dòng cơ bản

1. Nhân viên Pháp chế truy cập danh sách hồ sơ hợp đồng và phụ lục được giao rà soát.
2. Hệ thống hiển thị danh sách hồ sơ đang chờ xử lý tại bước Pháp chế, có cột loại hồ sơ (Hợp đồng / Phụ lục).
3. Nhân viên Pháp chế chọn một hồ sơ cần rà soát.
4. Hệ thống kiểm tra quyền truy cập, người được giao, kết quả chấp thuận của Trưởng phòng Kinh doanh và tình trạng lượt duyệt hiện tại.
5. Hệ thống hiển thị nội dung hồ sơ, thông tin khách hàng, các điều khoản, tài liệu đính kèm và kết quả rà soát kinh doanh trước đó trong phạm vi được phép xem.
6. Nhân viên Pháp chế chọn **Tiếp nhận rà soát**.
7. Hệ thống ghi nhận người và thời điểm tiếp nhận; bước Pháp chế chuyển từ Chờ tiếp nhận sang Đang rà soát.
8. Nhân viên Pháp chế kiểm tra tính đầy đủ, hợp lệ và pháp lý của hồ sơ, bao gồm các điều khoản và tài liệu liên quan.
9. Nhân viên Pháp chế xác định hồ sơ đáp ứng yêu cầu pháp lý và chọn **Chấp thuận và trình Ban Giám đốc**.
10. Hệ thống hiển thị phần nhập kết luận và ý kiến rà soát pháp lý.
11. Nhân viên Pháp chế nhập kết luận rà soát và xác nhận.
12. Hệ thống kiểm tra ý kiến bắt buộc, quyền quyết định, bước hiện tại và phiên bản hồ sơ.
13. Trong cùng một lần lưu, hệ thống ghi nhận kết quả chấp thuận của bước Pháp chế (kết luận, người thực hiện, thời điểm, phiên bản hồ sơ), chuyển bước Phê duyệt sang Chờ phân công trong cùng lượt duyệt và thông báo cho Giám đốc phân công người duyệt (SYS-CTR-10). Không có thao tác trình riêng.
14. Hệ thống hiển thị kết quả trình hồ sơ thành công. Hồ sơ vẫn ở trạng thái Under Review.

## Dòng thay thế

### A1 — Phối hợp với phòng ban chuyên môn (tại bước 8)

1. Nhân viên Pháp chế xác định nội dung cần xác minh với phòng ban chuyên môn liên quan.
2. Nhân viên Pháp chế thực hiện yêu cầu phối hợp, nêu rõ nội dung cần xác minh và tài liệu liên quan.
3. Phòng ban chuyên môn xem xét và cung cấp thông tin hoặc ý kiến phản hồi.
4. Nhân viên Pháp chế tiếp nhận, đối chiếu thông tin phản hồi và tiếp tục thực hiện bước 9 nếu hồ sơ đáp ứng yêu cầu.

### A2 — Yêu cầu chỉnh sửa hoặc bổ sung hồ sơ (tại bước 9)

1. Nhân viên Pháp chế chọn **Yêu cầu chỉnh sửa**.
2. Hệ thống hiển thị phần nhập nội dung cần chỉnh sửa/bổ sung và lý do.
3. Nhân viên Pháp chế nhập yêu cầu cụ thể và xác nhận.
4. Hệ thống kiểm tra nội dung bắt buộc, lưu yêu cầu và chuyển hồ sơ sang Revision Requested.
5. Hệ thống dừng lượt duyệt hiện tại và thông báo cho Nhân viên Kinh doanh cùng Trưởng phòng Kinh doanh.
6. Nhân viên Kinh doanh chỉnh sửa hồ sơ theo SYS-CTR-03 – Chỉnh sửa hồ sơ hợp đồng (US-CTR-16 – Chỉnh sửa hồ sơ hợp đồng hoặc phụ lục), sau đó trình lại hồ sơ theo SYS-CTR-04 – Trình duyệt hợp đồng từ bước Trưởng phòng Kinh doanh.

### A3 — Từ chối hồ sơ vì không đáp ứng yêu cầu pháp lý (tại bước 9)

1. Nhân viên Pháp chế chọn **Từ chối**.
2. Hệ thống yêu cầu nhập lý do từ chối.
3. Nhân viên Pháp chế nhập lý do và xác nhận.
4. Hệ thống ghi nhận kết luận từ chối, chuyển hồ sơ sang Rejected và kết thúc lượt duyệt hiện tại.
5. Hệ thống thông báo kết quả và lý do từ chối cho Nhân viên Kinh doanh và Trưởng phòng Kinh doanh; hồ sơ không được trình Ban Giám đốc.

### A4 — Giám đốc chưa phân công người duyệt (sau bước 13)

1. Hệ thống giữ nguyên kết quả rà soát hợp lệ của Pháp chế.
2. Bước Phê duyệt giữ tình trạng Chờ phân công, không bị bỏ qua.
3. Hồ sơ chỉ được phê duyệt sau khi Giám đốc phân công hoặc tự nhận (SYS-CTR-10).

### A5 — Hồ sơ là phụ lục hợp đồng (tại bước 5 và 8)

1. Hệ thống hiển thị thêm hợp đồng gốc và các phụ lục liên quan của hợp đồng đó (đã ký hoặc đang xử lý), kèm loại điều chỉnh, trạng thái và thời gian áp dụng của từng phụ lục (US-CTR-13, AC-01).
2. Hệ thống đánh dấu các phụ lục có thời gian áp dụng chồng lấn với phụ lục đang rà soát.
3. Nhân viên Pháp chế đối chiếu nội dung điều chỉnh với điều khoản hiện hành của hợp đồng gốc và các phụ lục đã ký.
4. Nếu nội dung không phù hợp, mâu thuẫn với điều khoản hiện có hoặc chồng lấn hiệu lực gây xung đột, Nhân viên Pháp chế yêu cầu chỉnh sửa theo A2, ghi rõ nội dung và lý do (US-CTR-13, AC-03), hoặc từ chối theo A3 (AC-04).
5. Nếu không có vấn đề, tiếp tục từ bước 9; kết luận ở bước 11 ghi rõ kết quả đối chiếu (AC-05).

## Dòng ngoại lệ

### E4.1 — Người dùng không có quyền hoặc không phải người được giao của bước Pháp chế (tại bước 4)

- Hệ thống từ chối thao tác quyết định.

### E4.2 — Bước Trưởng phòng Kinh doanh chưa hoàn thành hợp lệ (tại bước 4)

- Nếu bước Trưởng phòng Kinh doanh chưa được chấp thuận hoặc hồ sơ chưa được chuyển đến Pháp chế theo quy trình, hệ thống không cho thực hiện quyết định duyệt trước bước.
- Bước Rà soát pháp lý là bắt buộc với cả hợp đồng và phụ lục; hồ sơ không được trình Ban Giám đốc khi bước này chưa được chấp thuận (US-CTR-13, AC-06).

### E5 — Không tải được hợp đồng gốc hoặc phụ lục liên quan (tại bước 5)

- Với phụ lục, nếu không tải được hợp đồng gốc hoặc danh sách phụ lục liên quan, hệ thống báo lỗi và không cho ghi nhận kết luận đạt yêu cầu khi chưa đối chiếu được.

### E12.1 — Thiếu kết luận hoặc lý do bắt buộc (tại bước 12)

- Nếu thiếu kết luận/ý kiến khi chấp thuận hoặc thiếu nội dung/lý do khi yêu cầu chỉnh sửa hay từ chối, hệ thống không ghi nhận quyết định.

### E12.2 — Phiên bản hồ sơ không khớp bản được trình (tại bước 12)

- Hệ thống yêu cầu kiểm tra lại trước khi ghi nhận kết quả.

### E13.1 — Bước đã hoàn thành, lượt duyệt đã kết thúc hoặc quyết định đồng thời (tại bước 13)

- Hệ thống không ghi nhận thêm quyết định có hiệu lực.

### E13.2 — Không thể ghi nhận kết luận (tại bước 13)

- Nếu không thể ghi nhận kết luận hoặc chuyển bước nhất quán, hệ thống hoàn tác cả lần lưu, không xác nhận xử lý thành công và không chuyển hồ sơ lên Ban Giám đốc.

### E13.3 — Thông báo đến Giám đốc thất bại (tại bước 13)

- Việc chuyển bước đã ghi nhận thành công được giữ nguyên; hệ thống lưu tác vụ thông báo cần gửi lại.
