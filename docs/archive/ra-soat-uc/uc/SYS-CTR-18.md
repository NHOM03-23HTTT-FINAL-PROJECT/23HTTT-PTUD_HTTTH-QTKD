@title SYS-CTR-18 – Lập hồ sơ chấm dứt hợp đồng trước thời hạn
@row Tên Use Case (SYS-CTR-18)
18. Lập hồ sơ chấm dứt hợp đồng trước thời hạn
@row Tác nhân
Nhân viên Kinh doanh phụ trách hợp đồng.
@row Mục tiêu
Tạo và lưu hồ sơ chấm dứt hợp đồng trước thời hạn, làm căn cứ rà soát nghĩa vụ, chốt sản lượng và lập Biên bản chấm dứt và thanh lý hợp đồng. (US-CTR-21)
@row Kích hoạt
Người dùng chọn "Chấm dứt hợp đồng" tại màn hình chi tiết hợp đồng.
@row Tiền điều kiện
- Người dùng đã đăng nhập, là người phụ trách hợp đồng và có quyền tạo hợp đồng.
- Hợp đồng Đang hiệu lực, chưa đến ngày kết thúc.
- Hợp đồng không có hồ sơ hủy ngang/chấm dứt khác đang xử lý.
@row Hậu điều kiện
- Thành công: hồ sơ mã CD-năm-số, trạng thái Nháp, gắn với hợp đồng gốc.
- Sau khi gửi yêu cầu xác nhận: Pháp chế và Khai thác xử lý; hợp đồng gốc tiếp tục hiệu lực.
@row Dòng cơ bản
1. Người dùng mở chi tiết hợp đồng và chọn "Chấm dứt hợp đồng".
2. Hệ thống hiển thị hợp đồng gốc và biểu mẫu: tên hồ sơ, bên đề nghị, ngày nhận/lập đề nghị, ngày chấm dứt dự kiến, lý do; số ngày báo trước thực tế so với mức tối thiểu của hợp đồng.
3. Người dùng nhập và chọn "Lưu nháp".
4. Hệ thống kiểm tra: ngày đề nghị không sau hôm nay; ngày chấm dứt không trước ngày đề nghị, từ ngày bắt đầu và trước ngày kết thúc hợp đồng.
5. Hệ thống tạo hồ sơ Nháp và ghi nhật ký.
6. Người dùng tải tài liệu và chọn "Gửi yêu cầu xác nhận".
7. Hệ thống tạo việc cho Pháp chế và Khai thác; khi cả hai xác nhận, tạo việc cho Kế toán.
@row Dòng thay thế
A1 – Đã có hồ sơ đang xử lý: Hệ thống hiển thị hồ sơ hiện có.
A2 – Chưa gửi: Hồ sơ giữ Nháp, sửa được.
A3 – Bộ phận yêu cầu bổ sung hoặc đàm phán: Người phụ trách bổ sung, ghi kết quả và gửi lại.
A4 – Đổi ngày hoặc lý do sau khi đã gửi: Các bộ phận đã xác nhận phải xác nhận lại.
A5 – Đủ ba xác nhận: Người phụ trách chọn "Trình Giám đốc duyệt".
@row Dòng ngoại lệ
E1 – Không phải người phụ trách: Hệ thống từ chối.
E2 – Hợp đồng không đủ điều kiện chấm dứt: Không tạo hồ sơ.
E3 – Ngày hoặc dữ liệu không hợp lệ: Hệ thống chỉ rõ lỗi.
E4 – Hợp đồng hoặc hồ sơ đã thay đổi: Yêu cầu tải lại.
E5 – Ngày chấm dứt đã qua khi trình duyệt hoặc căn cứ đã thay đổi: Hệ thống chặn trình.
