# SYS-OUT-01 – Ghi nhận sản lượng thực hiện

## Mô tả

Ghi nhận sản lượng dịch vụ thực tế vào kỳ của hợp đồng từ chứng từ vận hành hoặc dữ liệu khu vực đã xác nhận. Mỗi bản ghi có nguồn truy vết và trạng thái xác nhận để phục vụ điều chỉnh và khóa kỳ.

## Tác nhân

Nhân viên Khai thác được cấp quyền ghi nhận. Bộ phận vận hành, người phụ trách khu vực, Kinh doanh và Kế toán phối hợp xử lý chứng từ hoặc cảnh báo liên quan.

## Độ ưu tiên

Cao

## Kích hoạt

Nhân viên Khai thác chọn Ghi nhận sản lượng hoặc Tiếp nhận dữ liệu khu vực đã xác nhận.

## Tiền điều kiện

Nhân viên đã đăng nhập và có quyền ghi nhận trong phạm vi phụ trách. Hoạt động dịch vụ đã phát sinh và có chứng từ vận hành hoặc dữ liệu nguồn để đối chiếu. Kỳ của hợp đồng chưa khóa. Hợp đồng đã kết thúc (hết hạn, chấm dứt hoặc hủy) vẫn ghi được sản lượng phát sinh trong thời gian còn hiệu lực, gồm cả ngày chấm dứt. Hợp đồng đã ký đủ hai bên và thời điểm thực hiện dịch vụ không sớm hơn thời điểm hoàn tất ký. Dịch vụ thuộc phạm vi hợp đồng hoặc phụ lục có hiệu lực tại thời điểm thực hiện.

## Hậu điều kiện

Bản ghi hợp lệ được ghi nhận vào đúng kỳ, kèm mã bản ghi, thông tin dịch vụ, số lượng, đơn vị, thời điểm thực hiện, nguồn và chứng từ, khu vực nếu có, người ghi nhận, thời điểm ghi nhận và trạng thái xác nhận. Dữ liệu tiếp nhận từ SYS-ARE-15 giữ liên kết với bản ghi nguồn và kết quả xác nhận. Nếu một dòng không hợp lệ, hệ thống từ chối lưu toàn bộ lô và chứng từ đính kèm.

## Dòng cơ bản

1. Nhân viên Khai thác mở màn hình ghi nhận sản lượng.

2. Nhân viên chọn khách hàng, hợp đồng và kỳ (tháng), sau đó nhập từng dòng: số chứng từ nguồn, dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện, khu vực nếu dịch vụ yêu cầu. Tối đa 20 dòng một lần.

3. Mỗi dòng đính kèm một chứng từ (PDF, Word, Excel hoặc ảnh, tối đa 20 MB).

4. Hệ thống kiểm tra quyền, hợp đồng đã ký, thời điểm ký, hiệu lực hợp đồng, phạm vi dịch vụ, khu vực, trùng số chứng từ và trạng thái kỳ.

5. Nhân viên xác nhận lưu.

6. Hệ thống kiểm tra lại và lưu toàn bộ lô; các dòng được đánh dấu đã xác nhận, lưu người ghi nhận, thời điểm, phiên bản và nhật ký.

## Dòng thay thế

**A1 · Tiếp nhận sản lượng do khu vực bàn giao.** Nhân viên tiếp nhận nguồn đã được Trưởng phòng Khai thác bàn giao (SYS-ARE-15); hệ thống tạo bản ghi từ nguồn đó. Nguồn được bàn giao lại thì nhân viên cập nhật bản ghi đã tiếp nhận.

**A2 · Dòng không đáp ứng điều kiện hợp đồng, dịch vụ hoặc khu vực.** Hệ thống chỉ rõ dòng và lý do (chưa ký, thiếu căn cứ thời điểm ký, phát sinh trước khi ký, ngoài hiệu lực, ngoài phạm vi dịch vụ, khu vực không khả dụng) và không lưu cả lô.

**A3 · Thiếu thông tin, số lượng âm hoặc chứng từ không hợp lệ.** Hệ thống chỉ rõ dòng cần sửa.

**A4 · Số chứng từ đã được ghi nhận hoặc trùng trong lô.** Hệ thống chặn tạo bản ghi mới.

**A5 · Thiếu bảng giá đang hiệu lực.** Hệ thống vẫn cho lưu và cảnh báo.

## Dòng ngoại lệ

**E1 · Quyền hoặc phạm vi truy cập thay đổi (bước 1-6)**. Hệ thống từ chối thao tác và chỉ hiển thị thông tin trong phạm vi được cấp.

**E2 · Kỳ đã khóa hoặc vừa được khóa (bước 4 hoặc 6)**. Hệ thống chặn ghi trực tiếp. Sai lệch sau khóa được chuyển sang quy trình mở khóa đặc biệt theo SYS-OUT-09.

**E3 · Không thể truy xuất nguồn hoặc lưu bản ghi và thông tin truy vết (bước 3 hoặc 6)**. Hệ thống báo lỗi, không xác nhận thành công khi dữ liệu chưa được lưu nhất quán. Khi thử lại, hệ thống kiểm tra nguồn đã ghi nhận.
