# ADR 0004 — Điều kiện ghi nhận và bộ lọc sản lượng

- Ngày chốt **27/11/2026**.
- Người chốt quy tắc ghi nhận: Minh.
- Phạm vi **US-OUT-01, US-OUT-03, US-OUT-13**. Điều chỉnh và khóa kỳ liên quan đến **US-OUT-04 đến US-OUT-07**.

## Bối cảnh

Hiện tại API kiểm tra hợp đồng đã ký tại lúc xử lý và đối chiếu ngày phát sinh với khoảng hiệu lực. API chưa so sánh thời điểm phát sinh với thời điểm hoàn tất ký. Hợp đồng chưa ký cũng có thể đi qua nhánh `OUTPUT_OUTSIDE_TERM` rồi lưu khi gửi `acceptExceptions=true`. Màn tra cứu, ghi nhận và điều chỉnh dùng chung danh sách lựa chọn, nên có thể hiện dịch vụ và khu vực không phù hợp với khách hàng hoặc hợp đồng đã chọn. [API sản lượng hiện tại](../specs/outputs/list_api-output.md)

## Quyết định đã chốt

**Từ chối ghi nhận dịch vụ phát sinh trước thời điểm hợp đồng hoàn tất ký đủ hai bên.** Quy tắc áp dụng cả khi hợp đồng đã ký xong vào lúc nhập, kể cả khi ngày bắt đầu hiệu lực ghi trên hợp đồng sớm hơn thời điểm ký đủ. Khi hợp đồng chưa hoàn tất ký, API từ chối ghi. Cả thao tác ghi nhận và điều chỉnh đều kiểm tra ở backend. `acceptExceptions` không vượt qua điều kiện này. Yêu cầu bị từ chối không tạo dòng sản lượng, phiên bản điều chỉnh hoặc chứng từ gắn với dòng đó.

Đã xem xét phương án lưu chứng từ phát sinh trước khi ký dưới dạng ngoại lệ để đối soát. Người giao việc chọn từ chối lưu trường hợp này để bảo đảm điều kiện ký được áp dụng ngay tại bước ghi nhận.

**Quyết định bổ sung về A2.** Từ chối ghi nhận hoặc điều chỉnh nếu hợp đồng ngoài hiệu lực, dịch vụ ngoài phạm vi hoặc khu vực chưa đáp ứng điều kiện. Quyết định này thay thế nhánh lưu ngoại lệ của SYS-OUT-01 A2. Bỏ trạng thái `Exception`, cột `exception_code` và lựa chọn lưu ngoại lệ. Với dòng đã lưu, giữ bản ghi, chứng từ và lịch sử, lưu lý do cũ vào audit và chuyển giá trị xác nhận thành trống. Dòng chỉ được tính vào kỳ sau khi điều chỉnh hợp lệ.

## Quy tắc đối chiếu từ đặc tả

- Luồng ghi nhận thông thường chọn kỳ theo thời điểm thực hiện dịch vụ, kiểm tra hiệu lực và phạm vi dịch vụ tại thời điểm đó, rồi ghi vào kỳ đang mở. Kỳ đã khóa đi qua quy trình mở khóa đặc biệt theo UC-OUT-04. [US-OUT-01 AC-04/05/07](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.9s5tpq78ib37)
- Đặc tả ban đầu cho phép lưu chứng từ ngoại lệ chưa đủ điều kiện khóa kỳ hoặc tính phí. Quyết định bổ sung ở trên chặn lưu ngay tại bước kiểm tra. [UC-OUT-01 A3](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.gwcbdujwn9pi) · [SYS-OUT-01 A2](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.1ujzwouwfzqx) · [US-OUT-03 AC-03/04](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.9s5tpq78ib37)
- Thiếu bảng giá Effective vẫn cho xác nhận sản lượng đã đủ các điều kiện khác, đồng thời cảnh báo để xử lý trước khi lập bảng thanh toán. [US-OUT-03 AC-05](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.9s5tpq78ib37)

## Đề xuất cần chốt về nhập bù

Cho nhập bù vào **kỳ gốc còn mở** sau khi hợp đồng hết hạn nếu tại thời điểm thực hiện dịch vụ hợp đồng đã ký đủ, còn hiệu lực, dịch vụ đúng phạm vi và chứng từ hợp lệ. Nếu kỳ gốc đã khóa, xử lý qua quy trình mở khóa đặc biệt. Đề xuất làm rõ cụm “ngừng ghi nhận sản lượng” trong UC-CTR-10 A2 là ngừng ghi nhận dịch vụ **phát sinh sau khi hết hiệu lực**. Cách hiểu này cần được chốt trước khi thay đổi hành vi nhập bù. [UC-CTR-10 A2](https://docs.google.com/document/d/1I_IshVHK8r2lkjtv5ekD5JQV4SRdI44MbvJ8ouGZlis/edit?tab=t.1y4d9bjf08mo)

## Kế hoạch triển khai

1. **Backend và kiểm thử hồi quy.** Lấy thời điểm ký đủ từ bằng chứng ký của đúng hợp đồng và bản đã ký. Với phiên ký thành công, dùng thời điểm muộn hơn giữa hai chữ ký. So sánh với thời điểm phát sinh ở cả bước kiểm tra và khi ghi trong giao dịch. Tách lỗi chưa ký đủ hoặc phát sinh trước khi ký khỏi lỗi ngoài thời hạn hiệu lực. Nếu hồ sơ cũ thiếu bằng chứng về mốc ký, báo rõ thiếu căn cứ để đối soát. Chặn cả lô nếu có dòng vi phạm điều kiện ký. Sửa test hiện kỳ vọng lưu thành công với hợp đồng `Submitted` và `acceptExceptions=true`.
2. **Frontend và bộ lọc.** Cho tra cứu lấy lựa chọn từ các dòng người dùng được phép xem. Chọn khách hàng thu hẹp hợp đồng, dịch vụ, khu vực và trạng thái khóa có dữ liệu phù hợp. Chọn hợp đồng xác định khách hàng và thu hẹp các lựa chọn còn lại. Áp dụng khoảng ngày phát sinh theo giờ Việt Nam, bỏ giá trị đã chọn khi hết phù hợp và đặt lại trang khi tra cứu hoặc xóa bộ lọc. Form ghi nhận và điều chỉnh lấy danh sách từ phạm vi thực hiện của hợp đồng và phụ lục áp dụng tại thời điểm phát sinh. Màn ghi nhận loại hợp đồng chưa ký đủ và hiển thị lỗi rõ khi API từ chối. Kiểm tra cả quyền Kế toán đối với lựa chọn trạng thái khóa.
3. **Dữ liệu đã lưu.** Thống kê chỉ đọc các dòng `Exception` và các dòng đã xác nhận có thời điểm phát sinh trước mốc ký, nếu đủ bằng chứng để đối chiếu. Ghi nhận kỳ, mã dòng, mã lỗi và tình trạng khóa để nhóm quyết định xử lý. Bảo toàn chứng từ, lịch sử phiên bản và snapshot khóa kỳ khi lập phương án dữ liệu. Rà soát mọi thay đổi ràng buộc DB qua migration mới nếu có nhu cầu thực tế.
4. **Nghiệm thu.** Kiểm tra hợp đồng chưa ký, chỉ ký một bên, ký đủ sau lúc phát sinh, phát sinh đúng mốc ký, ngoài hiệu lực, lô có dòng lỗi và điều chỉnh về thời điểm trước ký. Kiểm tra API từ chối lưu các trường hợp A2 và dòng cũ chưa xác nhận tiếp tục chặn khóa kỳ. Kiểm tra bộ lọc với ít nhất hai khách hàng, quyền theo vai trò, biên ngày, xóa lọc và phân trang. Kiểm tra nhập bù và kỳ khóa theo quy tắc cuối cùng được chốt. Chạy build backend, typecheck frontend và `npm run test:outputs --prefix DB`.
