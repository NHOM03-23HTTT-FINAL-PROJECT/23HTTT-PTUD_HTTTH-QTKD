---
name: qtkd-enterprise-ui
description: Thiết kế, triển khai hoặc rà soát giao diện ERP Logistics QTKD theo quy chuẩn Graphite và Ocean Blue. Dùng khi sửa màn hình, component, điều hướng, bố cục nghiệp vụ hoặc bản refine Figma của QTKD.
---

# Giao diện Enterprise QTKD

Áp dụng yêu cầu mới nhất của người dùng cho đúng màn hình và vai trò. Dùng quy chuẩn dưới đây cho các quyết định còn mở. Đọc màn hình, component và token hiện hành trước khi sửa. Giữ nguyên quyền truy cập, dữ liệu và chuyển trạng thái nghiệp vụ khi phạm vi chỉ là giao diện.

## Màu, chữ và kích thước

- Dùng Graphite `#202C3B` cho nút chính và chữ hoặc viền nút phụ. Nút chính dùng chữ và icon trắng. Dùng Ocean Blue `#2563A6` cho liên kết hồ sơ, tab hoạt động, focus và tiến độ. Dùng `#EDF3F9` cho dòng hoặc mục điều hướng được chọn.
- Workspace trung tính `#F5F6F8`, section trắng `#FFFFFF`, chữ chính `#171C22`, divider 1 px `#E7E8EA`. Dùng token chữ phụ hiện hành đạt tương phản trên nền thực tế.
- Tô màu chữ và icon trạng thái theo ngữ nghĩa. Dùng Ocean Blue cho thông tin, `#267B65` cho thành công, `#94651F` cho cảnh báo và `#A33E36` cho lỗi. Tránh tô nền cả dòng, viền màu trạng thái, gradient và hiệu ứng trang trí.
- Dùng typography hiện hành của dự án. Roboto là mặc định thiết kế khi chưa có kiểu chữ sẵn. Tiêu đề trang 22–24 px, tiêu đề section 14–16 px medium, nội dung 14 px, nhãn và metadata 12 px.
- Dùng lưới 4 px, padding section 16 px, khoảng cách section 16 px, bo góc section 8 px và shadow nhẹ theo token. Header và phần nội dung dùng cùng nền. Chỉ dùng divider giữa các nhóm có ý nghĩa. Trình bày dữ liệu chỉ đọc bằng chữ và lưới trường.
- Nút pill theo cỡ 28, 36 hoặc 40 px. Input và filter mặc định 36 px. Dùng cùng kích thước cho các control cùng cấp. Nội dung dài có thể xuống dòng, rút gọn kèm tooltip hoặc mở chi tiết. Giữ cỡ control ổn định và focus rõ khi dùng bàn phím.

## Danh sách và điều hướng

- Đặt tiêu đề và nút tạo được phép ở đầu trang. Dùng icon làm mới ở góc phải trên, kèm nhãn truy cập. Sidebar dùng nhãn ngắn, nhóm theo nghiệp vụ, divider giữa nhóm và icon có tooltip khi thu gọn. Ưu tiên tab trong màn hình cho các luồng chung một nghiệp vụ.
- Thanh công cụ gọn trên một hàng, tách khỏi vùng kết quả khi mẫu màn hình yêu cầu. Dùng tìm kiếm tự động cho dữ liệu đã tải hoặc tìm kiếm có debounce khi gọi API. Dùng bộ lọc nhiều lựa chọn khi nghiệp vụ hỗ trợ. Khi hẹp, giữ kích thước control và cho thanh công cụ cuộn ngang hoặc đưa điều kiện phụ vào bộ lọc nâng cao.
- Ưu tiên mã, tên, khách hàng và thông tin nhận diện trước ngày và trạng thái. Mỗi cột thể hiện một thuộc tính. Bỏ dữ liệu trùng với phần chi tiết. Danh sách hồ sơ hợp đồng chung bỏ cột hợp đồng gốc và bước phê duyệt. Danh sách phụ lục chuyên biệt có thể giữ hợp đồng gốc nếu cần tra cứu.
- Bỏ cột thao tác ở danh sách hồ sơ. Bấm dòng để mở chi tiết. Với màn hình có Quick Preview, bấm dòng để chọn và xem nhanh, còn bấm mã hoặc nút **Chi tiết** để mở hồ sơ. Giữ liên kết dùng được bằng bàn phím. Đặt các thao tác nghiệp vụ trong trang chi tiết.
- Phân trang 10 mục, dùng đúng một lớp phân trang và đặt lại trang khi đổi điều kiện. Với API phân trang, lọc và sắp xếp trên toàn tập dữ liệu ở phía máy chủ. Giữ chiều cao dòng đồng nhất với bảng hợp đồng và cho cuộn ngang khi cột cần thêm chỗ.
- Dùng Statistic Tabs khi có số đếm đáng tin cậy. Ghi rõ nếu số đếm, tổng tiền hoặc nhóm chỉ áp dụng cho trang đang xem. Dùng Grouped Table cho dữ liệu cần đối chiếu theo khách hàng, hợp đồng hoặc kỳ. Dùng Tree Table cho phân cấp khu vực. Dùng Kanban để theo dõi các trạng thái nghiệp vụ hiện có. Thao tác chuyển trạng thái vẫn đi qua luồng nghiệp vụ chính thức.

## Chi tiết và biểu mẫu

- Hợp đồng, phụ lục và các hồ sơ tương tự dùng bố cục chính/phụ khoảng 70/30 khi màn hình đủ rộng. Header gọn với tiêu đề, thông tin định danh cần thiết và hành động theo quyền. Dùng breadcrumb hoặc icon quay lại. Đặt nút thêm ở góc phải header của nhóm liên quan. Khi có nhiều hành động vòng đời, dùng một menu theo trạng thái.
- Các bước nội dung là từng section riêng, có số thẳng hàng với tiêu đề và đường nối dọc. Ưu tiên mở/thu gọn. Khi thu gọn biểu mẫu, hiển thị tóm tắt chỉ đọc và giữ dữ liệu đã nhập. Tô số bước và tăng shadow khi người dùng rê chuột, focus hoặc thao tác trong section. Cuộn trang không tự đổi highlight.
- Dùng cùng cấu trúc ở chế độ xem và sửa. Tách mã khỏi tên, người khỏi thời điểm, ngày bắt đầu khỏi ngày kết thúc khi chúng là các trường độc lập. Ô bắt buộc có dấu sao và lỗi tại trường. Nút hủy/lưu nằm cuối form.
- Các nhóm Bảng giá, Phụ lục, Sản lượng, Thanh toán và Tệp đính kèm chỉ xuất hiện khi phù hợp với màn hình và quyền. Hiển thị bản ghi liên quan và dùng hành động thêm hoặc mở danh sách ở header nhóm. Trong form tạo hợp đồng, ưu tiên Bảng giá và Tệp đính kèm theo điều kiện nghiệp vụ hiện hành.
- Dùng toast cho kết quả thao tác với icon ngữ nghĩa, nền nhẹ, viền trái và shadow. Giữ thông tin cần tham chiếu lâu dài trong nội dung, lỗi tại trường và xác nhận thao tác hệ trọng trong dialog. Viết ngắn, gọi đúng đối tượng và nói rõ việc cần làm.

## Phê duyệt, ký kết và lịch sử

- Đặt panel tiến độ phê duyệt đầu cột phải khi màn hình có duyệt. Dùng stepper dọc theo lượt thực tế, ghi tên bước, người xử lý và thời gian ở các dòng riêng. Dùng nhãn **Hoàn thành**, **Đang xử lý** và các trạng thái chờ có thật. Hiển thị người trình, thời điểm trình, nội dung đã trình và lịch sử từng lượt khi API cung cấp. Mở snapshot dài trong dialog rộng.
- Dùng chỉ báo phân đoạn khi API trả về từng bước. Tính thời hạn, sức chứa và tỷ trọng từ dữ liệu thực. Chỉ dùng màu theo SLA khi có ngưỡng nghiệp vụ. Tách thống kê sản lượng theo đơn vị trước khi cộng.
- Với hồ sơ có ký, dùng bố cục theo dõi ký kết với tiến độ tổng thể, kết quả từng bên, phiên ký, tài liệu gửi ký và đã ký, lịch sử và hồ sơ liên quan. Hiển thị hành động theo điều kiện hiện hành. Trạng thái hồ sơ và trạng thái ký là hai dữ liệu riêng. Thứ tự ký theo nghiệp vụ từng module.
- Lịch sử dùng timeline có node và đường nối dọc, tách thời gian, hoạt động và người thực hiện. Nội dung phụ và chứng từ nằm trong sự kiện tương ứng. Dùng nhãn **Hệ thống** khi dữ liệu xác định tác nhân tự động.

## Áp dụng trong code và Figma

- Trong code QTKD, bắt đầu từ `frontend/src/styles/tokens.css`, `frontend/src/components/data-table/` và `frontend/src/components/feedback/`. Tái sử dụng `DataTable`, `ListFilters`, `Pagination`, `StatisticTabs`, `QuickPreview`, `ApprovalProgressCard` và `SigningMilestones` theo chức năng. Kiểm tra mọi điểm vào liên quan, các vai trò và biến thể màn hình trong phạm vi yêu cầu.
- Khi được yêu cầu sửa Figma, làm trên page refine. Nếu cần tạo page, đặt tên `refine -<page cũ>`. Gom component dùng chung và cập nhật các instance liên quan trên các page refine. Giữ page nguồn để đối chiếu.
- Sau khi triển khai, rà các selector, component và nhánh cũ đã được thay thế. Giữ đường dẫn chuyển tiếp còn người dùng. Chạy build và test phù hợp. Khi có thể, kiểm tra trực tiếp trạng thái trống, lỗi, dữ liệu dài, màn hình hẹp và quyền theo vai trò. Báo rõ phần đã kiểm tra.
