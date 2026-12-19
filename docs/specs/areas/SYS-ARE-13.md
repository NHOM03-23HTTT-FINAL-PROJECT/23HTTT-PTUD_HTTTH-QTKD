# SYS-ARE-13 – Nhập danh mục khu vực từ tập tin bảng tính

## Tác nhân

Trưởng phòng Khai thác.

## Mục tiêu

Nhập hàng loạt khu vực từ tập tin bảng tính theo biểu mẫu chuẩn để thiết lập nhanh danh mục mặt bằng khi đưa cảng hoặc phân khu mới vào khai thác; các dòng lỗi được báo rõ mà không chặn các dòng hợp lệ. (US-ARE-03 – Nhập danh mục khu vực ban đầu từ file bảng tính)

## Kích hoạt

Người dùng chọn "Nhập từ tập tin" trên màn hình Tra cứu khu vực.

## Tiền điều kiện

Người dùng đã đăng nhập và có quyền tạo khu vực. Địa chỉ chỉ dùng để tra tọa độ, không lưu vào hồ sơ khu vực.

## Hậu điều kiện

Thành công: mỗi dòng hợp lệ tạo một khu vực ở trạng thái Hoạt động với cấp và đường dẫn phân cấp đúng; dòng lỗi không tạo dữ liệu. Hệ thống lưu một bản ghi lượt nhập gồm tập tin nguồn, người thực hiện, thời điểm, số dòng thành công, số dòng lỗi và báo cáo kết quả; mỗi khu vực được tạo có nhật ký "Tạo mới" ghi nguồn là lượt nhập. Thất bại hoặc hủy: danh mục khu vực giữ nguyên, không ghi lượt nhập.

## Dòng cơ bản

Người dùng chọn "Nhập từ tập tin". Hệ thống kiểm tra quyền và hiển thị hộp thoại nhập, gồm nút "Tải biểu mẫu", vùng chọn tập tin và hướng dẫn ngắn. Người dùng chọn "Tải biểu mẫu" và nhận tập tin .xlsx gồm: trang Khu vực với các cột: Mã khu vực*, Tên khu vực*, Mã loại mặt bằng*, Mã khu vực cha, Vĩ độ, Kinh độ, Địa chỉ, Diện tích (m²)*, Sức chứa thiết kế*, Mô tả kỹ thuật; cột bắt buộc có dấu *; trang Hướng dẫn nêu định dạng từng cột và quy tắc mã, tên, phân cấp; trang Loại mặt bằng liệt kê các mã loại mặt bằng được phép. Người dùng điền dữ liệu, chọn tập tin và chọn "Kiểm tra dữ liệu". Hệ thống kiểm tra cấu trúc tập tin: đúng định dạng .xlsx, không quá 5 MB, có trang Khu vực với đủ tiêu đề cột của biểu mẫu và không quá 500 dòng dữ liệu. Hệ thống sắp các dòng theo cấp phân cấp: dòng không có khu vực cha hoặc có khu vực cha đã tồn tại trong danh mục được xử lý trước, sau đó đến dòng có khu vực cha nằm trong tập tin, lần lượt cấp 1, cấp 2, cấp 3. Hệ thống kiểm tra từng dòng theo cùng quy tắc với tạo mới khu vực (SYS-ARE-01): đủ trường bắt buộc, đúng định dạng số và tọa độ, mã tối đa 50 ký tự, tên tối đa 200 ký tự, mã loại mặt bằng thuộc danh mục; mã khu vực không trùng với danh mục hiện có và không trùng dòng khác trong tập tin (ARE-01); tên không trùng với khu vực khác cùng khu vực cha, kể cả dòng khác trong tập tin (ARE-02); khu vực cha tồn tại trong danh mục hoặc là dòng hợp lệ trong tập tin, đang Hoạt động và không làm cây vượt quá 3 cấp hoặc tạo vòng lặp (ARE-03). Hệ thống hiển thị bảng xem trước gồm số dòng, mã, tên, khu vực cha, cấp dự kiến và kết quả Hợp lệ hoặc Lỗi kèm ghi chú nguyên nhân; phía trên ghi tổng số dòng hợp lệ và số dòng lỗi. Người dùng chọn "Nhập các dòng hợp lệ". Dòng có Địa chỉ mà không có vĩ độ, kinh độ được hệ thống tra tọa độ từ địa chỉ (tối đa 60 địa chỉ khác nhau mỗi lượt); không tra được thì khu vực vẫn được tạo kèm ghi chú. Hệ thống kiểm tra lại các dòng hợp lệ với dữ liệu mới nhất, tạo các khu vực theo thứ tự ở bước 6, lưu bản ghi lượt nhập kèm tập tin nguồn và báo cáo kết quả, và ghi nhật ký (ARE-11). Hệ thống thông báo "Đã nhập N khu vực, M dòng lỗi", cho phép tải báo cáo kết quả (tập tin gốc thêm cột Kết quả và Ghi chú) và làm mới danh sách khu vực. Use Case kết thúc.

## Dòng thay thế

**A1 — Dòng có khu vực cha bị lỗi (bước 7)** Dòng con của một dòng lỗi được đánh dấu Lỗi với ghi chú "Khu vực cha ở dòng N không hợp lệ". Người dùng sửa tập tin và chọn lại tập tin để kiểm tra lại từ bước 4. **A2 — Không có dòng hợp lệ (bước 8)** Hệ thống không cho chọn "Nhập các dòng hợp lệ", chỉ cho tải báo cáo lỗi. Use Case kết thúc. **A3 — Người dùng sửa và kiểm tra lại (bước 8)** Người dùng chọn "Chọn tập tin khác"; hệ thống bỏ kết quả kiểm tra cũ và quay lại bước 4. **A4 — Người dùng hủy (bước 2 đến 9)** Người dùng chọn "Hủy" hoặc đóng hộp thoại; hệ thống không tạo khu vực và không lưu tập tin. Use Case kết thúc. **A5 — Dòng trở nên không hợp lệ khi lưu (bước 10)** Nếu từ lúc kiểm tra đến lúc lưu, mã hoặc tên đã bị người khác dùng, hoặc khu vực cha bị tạm ngưng, hệ thống chuyển dòng đó và các dòng con sang Lỗi kèm nguyên nhân và vẫn tạo các dòng còn hợp lệ.

## Dòng ngoại lệ

**E1 — Không có quyền (bước 2, 10)** Hệ thống từ chối và thông báo "Bạn không có quyền tạo khu vực". Use Case kết thúc. **E2 — Tập tin sai định dạng hoặc cấu trúc (bước 5)** Hệ thống dừng xử lý và nêu lỗi: không phải .xlsx, vượt 5 MB, thiếu trang Khu vực, thiếu hoặc sai tiêu đề cột, quá 500 dòng hoặc không có dòng dữ liệu. Danh mục khu vực giữ nguyên; người dùng chọn tập tin khác và quay lại bước 4. **E3 — Không thể đọc tập tin (bước 5)** Hệ thống thông báo tập tin bị hỏng hoặc được bảo vệ bằng mật khẩu và không xử lý tiếp. **E4 — Không thể lưu (bước 10)** Hệ thống hủy toàn bộ lượt lưu, không tạo khu vực nào, không ghi lượt nhập và thông báo lỗi; người dùng có thể thử lại từ bước 9.
