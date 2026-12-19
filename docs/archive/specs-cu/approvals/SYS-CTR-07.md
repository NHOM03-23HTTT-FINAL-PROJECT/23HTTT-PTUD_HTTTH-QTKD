# SYS-CTR-07 — Rà soát hợp đồng/phụ lục

| Mục | Nội dung |
|---|---|
| Tên UC | Rà soát hợp đồng/phụ lục |
| Use case ID | SYS-CTR-07 |
| Tác nhân | Trưởng phòng Kinh doanh |
| Mục tiêu | Cho phép Trưởng phòng Kinh doanh tiếp nhận và rà soát hồ sơ hợp đồng hoặc phụ lục hợp đồng đã được trình duyệt thuộc phạm vi quản lý, kiểm tra nội dung kinh doanh (với phụ lục: các nội dung điều chỉnh so với hợp đồng gốc) và đưa ra quyết định chấp thuận, yêu cầu chỉnh sửa hoặc từ chối trước khi hồ sơ được chuyển sang Phòng Pháp chế. |
| Kích hoạt | Trưởng phòng Kinh doanh lựa chọn tiếp nhận một hồ sơ hợp đồng hoặc phụ lục đã được Nhân viên Kinh doanh trình duyệt. |

## Tiền điều kiện

1. Trưởng phòng Kinh doanh đã đăng nhập vào hệ thống.
2. Hồ sơ (hợp đồng hoặc phụ lục) ở trạng thái Đã trình (Submitted) và thuộc phạm vi quản lý của Trưởng phòng.
3. Hồ sơ đã được trình duyệt hợp lệ theo US-CTR-03 – Trình duyệt hợp đồng (SYS-CTR-04 – Trình duyệt hợp đồng).
4. Người dùng là người được giao chính thức tại bước rà soát Trưởng phòng Kinh doanh trong lượt duyệt hiện tại.
5. Hồ sơ có bản hợp đồng hoặc phụ lục và các tài liệu liên quan để phục vụ rà soát; bước hiện tại chưa được xử lý.

## Hậu điều kiện

1. Hồ sơ được ghi nhận ở trạng thái Đang rà soát (Under Review) khi Trưởng phòng tiếp nhận hợp lệ.
2. Nếu chấp thuận, kết quả rà soát của Trưởng phòng được ghi nhận; bước Rà soát pháp lý chuyển sang Chờ phân công để Trưởng phòng Pháp chế phân công người rà soát (SYS-CTR-10).
3. Nếu yêu cầu chỉnh sửa, hồ sơ chuyển sang Yêu cầu chỉnh sửa (Revision Requested) và dừng luồng phê duyệt hiện tại.
4. Nếu từ chối, hồ sơ chuyển sang Bị từ chối (Rejected) và lượt duyệt hiện tại kết thúc.
5. Hệ thống lưu người thực hiện, thời điểm, kết quả, ý kiến/lý do và thông tin bước duyệt để truy vết.

## Dòng cơ bản

1. Trưởng phòng Kinh doanh truy cập danh sách hồ sơ hợp đồng và phụ lục đang chờ rà soát.
2. Hệ thống hiển thị danh sách hồ sơ đã trình thuộc phạm vi quản lý và được giao cho Trưởng phòng, có cột loại hồ sơ (Hợp đồng / Phụ lục).
3. Trưởng phòng chọn một hồ sơ cần rà soát.
4. Hệ thống kiểm tra quyền xử lý và hiển thị thông tin chi tiết hồ sơ, khách hàng, phạm vi dịch vụ, khu vực thực hiện, giá trị, điều kiện thương mại và các tài liệu đính kèm.
5. Trưởng phòng chọn **Tiếp nhận rà soát**.
6. Hệ thống chuyển trạng thái hồ sơ từ Submitted sang Under Review, ghi nhận người và thời điểm tiếp nhận.
7. Trưởng phòng kiểm tra nội dung hồ sơ, phạm vi dịch vụ, khu vực thực hiện, giá trị, điều kiện thương mại và các tài liệu liên quan.
8. Trưởng phòng chọn **Chấp thuận** và nhập ý kiến rà soát.
9. Hệ thống kiểm tra người được giao, bước hiện tại, phiên bản hồ sơ và ý kiến bắt buộc.
10. Hệ thống ghi nhận kết quả chấp thuận tại bước Trưởng phòng, bao gồm người thực hiện, thời điểm, ý kiến và phiên bản hồ sơ được rà soát.
11. Hệ thống hiển thị kết quả rà soát thành công, chuyển bước Rà soát pháp lý sang Chờ phân công và thông báo cho Trưởng phòng Pháp chế (SYS-CTR-10).
12. Hồ sơ tiếp tục ở trạng thái Under Review, chưa được ghi nhận là Approved.

## Dòng thay thế

### A1 — Yêu cầu chỉnh sửa hồ sơ (tại bước 8)

1. Trưởng phòng chọn **Yêu cầu chỉnh sửa**.
2. Hệ thống hiển thị phần nhập nội dung cần chỉnh sửa và lý do.
3. Trưởng phòng nhập rõ nội dung cần hoàn thiện, lý do và xác nhận.
4. Hệ thống ghi nhận yêu cầu, chuyển hồ sơ sang Revision Requested và dừng lượt duyệt hiện tại.
5. Hệ thống thông báo cho Nhân viên Kinh doanh phụ trách để chỉnh sửa hồ sơ theo SYS-CTR-03 – Chỉnh sửa hồ sơ hợp đồng (US-CTR-16 – Chỉnh sửa hồ sơ hợp đồng hoặc phụ lục). Sau khi chỉnh sửa, hồ sơ được trình lại theo SYS-CTR-04 – Trình duyệt hợp đồng từ bước Trưởng phòng Kinh doanh.

### A2 — Từ chối hồ sơ (tại bước 8)

1. Trưởng phòng chọn **Từ chối**.
2. Hệ thống yêu cầu nhập lý do từ chối.
3. Trưởng phòng nhập lý do và xác nhận.
4. Hệ thống ghi nhận quyết định, chuyển hồ sơ sang Rejected và kết thúc lượt duyệt hiện tại.
5. Hệ thống thông báo kết quả từ chối cho Nhân viên Kinh doanh phụ trách, không chuyển hồ sơ đến Phòng Pháp chế.

### A3 — Hồ sơ là phụ lục hợp đồng (tại bước 4 và 7)

1. Hệ thống hiển thị thêm hợp đồng gốc mà phụ lục điều chỉnh và nội dung điều chỉnh của phụ lục, đặt cạnh nội dung hiện hành của hợp đồng gốc (hạng mục dịch vụ, khu vực thực hiện, giá trị, thời gian hiệu lực, điều khoản) (US-CTR-12, AC-01).
2. Trưởng phòng kiểm tra nội dung điều chỉnh có phù hợp với nhu cầu kinh doanh hay không, sau đó tiếp tục từ bước 8 (chấp thuận), A1 (yêu cầu chỉnh sửa) hoặc A2 (từ chối) (US-CTR-12, AC-02 → AC-05).

## Dòng ngoại lệ

### E4.1 — Người dùng không có quyền hoặc không phải người được giao (tại bước 4)

- Hệ thống từ chối thao tác và giữ nguyên dữ liệu.

### E4.2 — Hồ sơ không còn ở trạng thái phù hợp hoặc bước duyệt đã hoàn thành (tại bước 4)

- Hệ thống thông báo trạng thái mới nhất và không cho xử lý lại.

### E4.3 — Không tải được hợp đồng gốc của phụ lục (tại bước 4)

- Hệ thống báo lỗi và không cho ghi nhận quyết định cho đến khi xem được hợp đồng gốc.

### E9.1 — Thiếu ý kiến hoặc lý do bắt buộc (tại bước 9)

- Nếu thiếu ý kiến chấp thuận, nội dung/lý do chỉnh sửa hoặc lý do từ chối, hệ thống yêu cầu bổ sung trước khi ghi nhận quyết định.

### E9.2 — Phiên bản hồ sơ không khớp phiên bản đã trình (tại bước 9)

- Hệ thống không ghi nhận quyết định và yêu cầu kiểm tra lại hồ sơ.

### E10.1 — Có nhiều yêu cầu quyết định đồng thời (tại bước 10)

- Hệ thống chỉ ghi nhận một quyết định hợp lệ cho bước duyệt.

### E10.2 — Không thể lưu quyết định (tại bước 10)

- Hệ thống không xác nhận thành công và không chuyển bước khi chưa lưu hợp lệ.

### E11 — Gửi thông báo thất bại (tại bước 11)

- Quyết định đã lưu thành công được giữ nguyên; hệ thống ghi nhận thông báo cần gửi lại.
