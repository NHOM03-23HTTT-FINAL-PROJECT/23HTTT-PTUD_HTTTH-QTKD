## SYS-OUT-01 \- Ghi nhận sản lượng thực hiện

| Tên UC | Ghi nhận sản lượng thực hiện |
| :---- | :---- |
| Use case ID | SYS-OUT-01 |
| Mô tả | Ghi nhận sản lượng dịch vụ thực tế vào kỳ của hợp đồng từ chứng từ vận hành hoặc dữ liệu khu vực đã xác nhận. Mỗi bản ghi có nguồn truy vết và trạng thái xác nhận để phục vụ điều chỉnh và khóa kỳ. |
| Actor | Nhân viên Khai thác được cấp quyền ghi nhận. Bộ phận vận hành, người phụ trách khu vực, Kinh doanh và Kế toán phối hợp xử lý chứng từ hoặc cảnh báo liên quan. |
| Độ ưu tiên | Cao |
| Trigger | Nhân viên Khai thác chọn Ghi nhận sản lượng hoặc Tiếp nhận dữ liệu khu vực đã xác nhận. |
| Tiền điều kiện | Nhân viên đã đăng nhập và có quyền ghi nhận trong phạm vi phụ trách. Hoạt động dịch vụ đã phát sinh và có chứng từ vận hành hoặc dữ liệu nguồn để đối chiếu. Kỳ của hợp đồng chưa khóa. Với luồng xác nhận thông thường, hợp đồng hoặc phụ lục áp dụng có hiệu lực tại thời điểm thực hiện dịch vụ. |
| Hậu điều kiện | Bản ghi hợp lệ được ghi nhận vào đúng kỳ, kèm mã bản ghi, thông tin dịch vụ, số lượng, đơn vị, thời điểm thực hiện, nguồn và chứng từ, khu vực nếu có, người ghi nhận, thời điểm ghi nhận và trạng thái xác nhận. Dữ liệu tiếp nhận từ UC-ARE-05 giữ liên kết với bản ghi nguồn và kết quả xác nhận. Chứng từ lưu dưới dạng ngoại lệ chờ xử lý chưa đủ điều kiện khóa kỳ. |
| Luồng cơ bản  | Nhân viên mở màn hình ghi nhận. Hệ thống hiển thị khách hàng, hợp đồng, kỳ và danh mục dịch vụ trong phạm vi người dùng được phép xử lý. Nhân viên chọn khách hàng, hợp đồng, kỳ và nguồn. Với chứng từ vận hành, nhân viên nhập dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện, khu vực nếu có và đính kèm chứng từ như phiếu cân, phiếu giao nhận, nhật ký vận chuyển hoặc phiếu xuất/nhập kho. Màn hình hỗ trợ nhập nhiều dòng. Với dữ liệu khu vực, hệ thống hiển thị các bản ghi UC-ARE-05 đã xác nhận trong phạm vi được phép. Khi nhân viên chọn nguồn, hệ thống lấy khu vực, dịch vụ, số lượng, đơn vị tính, thời điểm phát sinh và chứng từ xác nhận liên quan. Hệ thống kiểm tra quyền trên hợp đồng, kỳ và nguồn. Với dòng có khu vực, hệ thống kiểm tra phân công có hiệu lực, điều kiện hoạt động của khu vực và dịch vụ được phép tại đó. Hệ thống đối chiếu thời điểm thực hiện với kỳ và hiệu lực hợp đồng hoặc phụ lục, kiểm tra phạm vi dịch vụ, chứng từ, dữ liệu bắt buộc, số lượng và nguồn đã ghi nhận. Hệ thống hiển thị kết quả kiểm tra theo từng dòng. Nhân viên rà soát chứng từ và chọn Xác nhận ghi nhận. Với dữ liệu đã được khách hàng xác nhận qua UC-ARE-05, hệ thống dùng kết quả xác nhận đã có khi nội dung không phát sinh sai lệch cần đối soát lại. Trước khi lưu, hệ thống kiểm tra lại quyền, tình trạng kỳ và nguồn trùng. Hệ thống lưu bản ghi, chứng từ và thông tin xác nhận. Nếu có khu vực, hệ thống lưu mã và tên khu vực tại thời điểm phát sinh để truy vết. Hệ thống hiển thị bản ghi và trạng thái ghi nhận. Nhân viên có thể mở chi tiết qua SYS-OUT-05, điều chỉnh qua SYS-OUT-02 hoặc tiếp tục tổng hợp qua SYS-OUT-03. |
| Luồng thay thế | **A1 · Nguồn khu vực chưa xác nhận (bước 3\)**. Hệ thống loại nguồn khỏi tập đủ điều kiện tiếp nhận và hướng dẫn hoàn tất UC-ARE-05 trước khi chọn lại. **A2 · Hợp đồng ngoài hiệu lực, dịch vụ ngoài phạm vi hoặc khu vực chưa đáp ứng điều kiện khai thác (bước 4\)**. Trong phạm vi được phép, nhân viên có thể lưu chứng từ dưới dạng ngoại lệ chờ xử lý và thông báo bộ phận liên quan. Hệ thống hiển thị lý do và đánh dấu dữ liệu chưa đủ điều kiện khóa. **A3 · Thiếu thông tin, số lượng âm hoặc chứng từ chưa hợp lệ (bước 4-5)**. Hệ thống chỉ rõ dòng và trường cần sửa hoặc bổ sung, chặn xác nhận dữ liệu lỗi và cho phép kiểm tra lại. **A4 · Nguồn đã được ghi nhận (bước 4 hoặc 6\)**. Hệ thống cảnh báo trùng, chặn tạo bản ghi mới và cho phép mở bản ghi hiện có nếu người dùng có quyền xem. Nếu cần sửa trong kỳ chưa khóa, chuyển sang SYS-OUT-02. **A5 · Thiếu bảng giá Effective phù hợp (bước 4-7)**. Hệ thống vẫn cho xác nhận sản lượng thực tế hợp lệ và cảnh báo để Kinh doanh, Kế toán xử lý trước khi lập bảng thanh toán. |
| Luồng ngoại lệ | **E1 · Quyền hoặc phạm vi truy cập thay đổi (bước 1-6)**. Hệ thống từ chối thao tác và chỉ hiển thị thông tin trong phạm vi được cấp. **E2 · Kỳ đã khóa hoặc vừa được khóa (bước 4 hoặc 6\)**. Hệ thống chặn ghi trực tiếp. Sai lệch sau khóa được chuyển sang quy trình mở khóa đặc biệt theo UC-OUT-04. **E3 · Không thể truy xuất nguồn hoặc lưu bản ghi và thông tin truy vết (bước 3 hoặc 6\)**. Hệ thống báo lỗi, không xác nhận thành công khi dữ liệu chưa được lưu nhất quán. Khi thử lại, hệ thống kiểm tra nguồn đã ghi nhận. |

## SYS-OUT-02 \- Điều chỉnh sản lượng trước khóa kỳ

| Tên UC | Điều chỉnh sản lượng trước khóa kỳ |
| :---- | :---- |
| **Use case ID** | SYS-OUT-02 |
| **Mô tả** | Điều chỉnh bản ghi sai lệch theo chứng từ đã xác minh, xác nhận lại số liệu khi cần và lưu lịch sử để đối chiếu trước khi tổng hợp khóa kỳ. |
| **Actor** | Nhân viên Khai thác được cấp quyền điều chỉnh. Người phụ trách khu vực, bộ phận vận hành và các bên liên quan phối hợp xác minh. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Nhân viên phát hiện sai lệch và chọn Điều chỉnh trên bản ghi sản lượng. |
| **Tiền điều kiện** | Bản ghi tồn tại trong phạm vi người dùng được phép điều chỉnh. Kỳ của hợp đồng đang mở hoặc đã được mở khóa hợp lệ theo UC-OUT-04. Người thực hiện có lý do và căn cứ cho nội dung cần điều chỉnh. |
| **Hậu điều kiện** | Khi lưu thành công, phiên bản mới và số liệu tổng hợp kỳ chưa khóa được cập nhật. Hệ thống giữ giá trị trước/sau, lý do, người thực hiện, thời điểm và chứng từ liên quan. Trạng thái xác nhận phản ánh kết quả đối chiếu. Dữ liệu chưa thống nhất vẫn chờ xử lý và chưa đủ điều kiện khóa kỳ. |
| **Luồng cơ bản** | Nhân viên mở bản ghi và chọn Điều chỉnh. Hệ thống kiểm tra quyền, phạm vi, trạng thái kỳ rồi hiển thị phiên bản hiện hành, nguồn và chứng từ liên quan. Nhân viên đối chiếu với chứng từ gốc hoặc biên bản xác nhận. Nhân viên nhập thay đổi về dịch vụ, số lượng, đơn vị, thời điểm hoặc khu vực và cung cấp lý do, căn cứ. Hệ thống kiểm tra dữ liệu sau điều chỉnh theo quy tắc ghi nhận. Nếu thay đổi ảnh hưởng nội dung đã xác nhận từ UC-ARE-05, hệ thống yêu cầu đối chiếu với dữ liệu nguồn đã được đối soát và xác nhận lại. Nhân viên kiểm tra giá trị trước/sau, chứng từ và kết quả xác nhận liên quan rồi chọn Lưu điều chỉnh. Hệ thống kiểm tra lại quyền, tình trạng kỳ và phiên bản hiện hành. Hệ thống lưu phiên bản mới, giữ vết phiên bản trước, ghi lý do, căn cứ, người và thời điểm thực hiện, rồi cập nhật số liệu tổng hợp của kỳ trong cùng giao dịch. Hệ thống hiển thị kết quả lưu và trạng thái xác nhận. Bản ghi đã xác nhận hợp lệ được dùng để tổng hợp theo SYS-OUT-03. |
| **Luồng thay thế** | **A1 · Thiếu lý do, căn cứ hoặc dữ liệu sau sửa chưa hợp lệ (bước 2-4)**. Hệ thống chỉ rõ nội dung cần bổ sung và chặn hoàn tất cho đến khi có đủ căn cứ. **A2 · Chưa xác nhận lại dữ liệu khu vực hoặc các bên chưa thống nhất (bước 3-4)**. Hệ thống hiển thị trạng thái chờ xử lý và đánh dấu chưa đủ điều kiện khóa. Nhân viên tiếp tục đối chiếu với bên liên quan, sau đó quay lại bước 2\. **A3 · Hủy trước khi lưu (bước 4\)**. Hệ thống giữ nguyên dữ liệu hiện hành và không tạo phiên bản điều chỉnh. **A4 · Kỳ đã được mở khóa hợp lệ theo UC-OUT-04 (bước 1 hoặc 5\)**. Hệ thống kiểm tra phạm vi được mở khóa và liên kết phiên bản điều chỉnh với hồ sơ mở khóa đã được phê duyệt. |
| **Luồng ngoại lệ** | **E1 · Kỳ đã khóa hoặc bị khóa trong lúc chỉnh sửa (bước 1 hoặc 5\)**. Hệ thống chặn lưu và dẫn chiếu UC-OUT-04. **E2 · Có phiên bản mới do người khác lưu (bước 5\)**. Hệ thống từ chối ghi đè và yêu cầu tải lại, đối chiếu phiên bản hiện hành trước khi thử lại. **E3 · Bản ghi ngoài phạm vi, quyền đã thay đổi hoặc bản ghi không còn khả dụng (bước 1 hoặc 5\)**. Hệ thống từ chối yêu cầu và không cung cấp dữ liệu vượt quyền. **E4 · Lỗi lưu phiên bản, lịch sử hoặc tổng hợp (bước 5\)**. Hệ thống hoàn tác giao dịch và báo chưa lưu được điều chỉnh. |

## 

## SYS-OUT-03 \- Tổng hợp và khóa kỳ sản lượng

| Tên UC | Tổng hợp và khóa kỳ sản lượng |
| :---- | :---- |
| **Use case ID** | SYS-OUT-03 |
| **Mô tả** | Tổng hợp, rà soát và khóa toàn bộ sản lượng của một hợp đồng trong một kỳ. Kết quả khóa cố định phiên bản dữ liệu làm căn cứ bàn giao cho Kế toán. |
| **Actor** | Nhân viên Khai thác được cấp quyền tổng hợp và trình kỳ. Trưởng phòng Khai thác có thẩm quyền trong phạm vi quản lý là người xác nhận khóa. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Đến thời điểm chốt kỳ hoặc Nhân viên Khai thác đã hoàn tất ghi nhận, đối chiếu và chọn Chuẩn bị khóa kỳ. |
| **Tiền điều kiện** | Người dùng đã đăng nhập và có quyền thực hiện thao tác tương ứng trong phạm vi hợp đồng và kỳ. Kỳ của hợp đồng tồn tại và chưa khóa. Trước khi khóa, mọi dữ liệu thuộc phạm vi kỳ phải đủ chứng từ, được xác nhận hợp lệ và đã xử lý xong sai lệch. |
| **Hậu điều kiện** | Kỳ chuyển sang Đã khóa (Locked). Hệ thống lưu người khóa, thời điểm và phiên bản dữ liệu được chốt. Toàn bộ dữ liệu thuộc hợp đồng và kỳ đã khóa bị chặn ghi mới và sửa trực tiếp. Kết quả khóa có thể được sử dụng để đối chiếu khi lập thanh toán. Nếu thiếu bảng giá Effective, cảnh báo được ghi nhận để xử lý trước khi lập bảng thanh toán. |
| **Luồng cơ bản** | Nhân viên Khai thác chọn khách hàng, hợp đồng và kỳ cần tổng hợp. Hệ thống hiển thị các bản ghi trong phạm vi hợp đồng và khoảng thời gian của kỳ. Hệ thống tổng hợp sản lượng theo khách hàng, hợp đồng, loại dịch vụ, đơn vị tính và khu vực nếu có. Hệ thống đánh dấu rõ từng dòng thiếu chứng từ, chưa xác nhận hoặc còn sai lệch. Các dòng này được loại khỏi số liệu đủ điều kiện và vẫn hiển thị để xử lý. Nhân viên đối chiếu tổng hợp với chứng từ nguồn, biên bản xác nhận và nội dung điều chỉnh. Khi đủ điều kiện, nhân viên hoàn tất bảng tổng hợp và chuyển cho Trưởng phòng Khai thác xem xét. Trưởng phòng mở bảng tổng hợp trong phạm vi quản lý. Hệ thống hiển thị trạng thái xác nhận, dữ liệu nguồn, lịch sử điều chỉnh, sai lệch và cảnh báo liên quan. Trưởng phòng rà soát và chọn Xác nhận khóa kỳ. Hệ thống kiểm tra lại thẩm quyền, trạng thái kỳ, phiên bản đang được xem xét và điều kiện của tất cả bản ghi thuộc hợp đồng và kỳ. Hệ thống chốt phiên bản dữ liệu và cập nhật trạng thái Locked cùng người khóa, thời điểm khóa trong một giao dịch. Hệ thống kiểm soát thao tác ghi đồng thời để chỉ chốt dữ liệu đã được kiểm tra. Hệ thống hiển thị kết quả khóa kỳ và phiên bản được chốt. Người dùng có quyền có thể tra cứu kết quả qua SYS-OUT-05. |
| **Luồng thay thế** | **A1 · Thiếu chứng từ, chưa xác nhận, còn trùng hoặc còn sai lệch (bước 2-5)**. Hệ thống hiển thị các dòng cần xử lý và chặn khóa toàn bộ kỳ của hợp đồng. Nhân viên bổ sung qua SYS-OUT-01, đối soát nguồn qua UC-ARE-05 hoặc điều chỉnh qua SYS-OUT-02 trước khi tổng hợp lại. **A2 · Trưởng phòng yêu cầu hoàn thiện (bước 5\)**. Trưởng phòng nhập lý do. Hệ thống ghi nhận yêu cầu, trả kỳ về cho Nhân viên Khai thác hoàn thiện và giữ kỳ ở trạng thái chưa khóa. **A3 · Thiếu bảng giá Effective (bước 4-7)**. Nếu dữ liệu thực tế đủ điều kiện, Trưởng phòng vẫn có thể khóa kỳ. Hệ thống ghi cảnh báo để Kinh doanh và Kế toán hoàn thiện điều kiện tính phí. |
| **Luồng ngoại lệ** | **E1 · Người thao tác không có thẩm quyền khóa hoặc kỳ ngoài phạm vi quản lý (bước 4-6)**. Hệ thống từ chối xác nhận. **E2 · Kỳ đã khóa hoặc một yêu cầu khác đã khóa trước (bước 5-6)**. Hệ thống trả trạng thái hiện tại và không ghi thêm kết quả khóa. Sai lệch phát hiện sau khóa được xử lý theo UC-OUT-04. **E3 · Số liệu hoặc phiên bản thay đổi sau khi tổng hợp (bước 5-6)**. Hệ thống chặn khóa theo bản tổng hợp cũ, yêu cầu tổng hợp và rà soát lại. **E4 · Lỗi lưu trạng thái hoặc phiên bản chốt (bước 6\)**. Hệ thống hoàn tác giao dịch và báo chưa khóa thành công. |

### SYS-OUT-04 \- Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ

## 

| Tên UC | Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ |
| :---- | :---- |
| **Use case ID** | SYS-OUT-04  |
| **Mô tả** | Điều chỉnh bản ghi sai lệch theo chứng từ đã xác minh trước khi trình khóa kỳ. Người thực hiện có thể điều chỉnh bản ghi thuộc phạm vi mở khóa hợp lệ theo UC-OUT-04. |
| **Actor** | Nhân viên Khai thác có quyền điều chỉnh bản ghi. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Nhân viên phát hiện sai lệch và chọn Điều chỉnh từ chi tiết bản ghi. |
| **Tiền điều kiện** | Người dùng đã đăng nhập và được phép điều chỉnh bản ghi trong phạm vi phụ trách. Bản ghi tồn tại. Kỳ của hợp đồng đang mở hoặc bản ghi thuộc phạm vi đã được mở khóa hợp lệ theo UC-OUT-04. Có lý do và chứng từ hoặc thông tin xác nhận làm căn cứ thay đổi. |
| **Hậu điều kiện** | Hệ thống lưu phiên bản mới, giữ giá trị trước/sau và ghi lý do, căn cứ, người thực hiện, thời điểm điều chỉnh. Số liệu tổng hợp của kỳ chưa khóa phản ánh phiên bản hiện hành. Trạng thái xác nhận và lịch sử sau điều chỉnh tuân theo US-OUT-05. |
| **Luồng cơ bản** | Nhân viên mở chi tiết bản ghi và chọn Điều chỉnh. Hệ thống kiểm tra quyền, trạng thái kỳ và hiển thị phiên bản hiện hành cùng các chứng từ liên quan. Nhân viên đối chiếu với chứng từ gốc rồi sửa dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện hoặc khu vực theo căn cứ hợp lệ. Nhân viên nhập lý do điều chỉnh, cung cấp căn cứ và chọn Lưu. Hệ thống kiểm tra các trường đã sửa theo điều kiện ghi nhận, đối chiếu lại quyền, trạng thái kỳ và phiên bản hiện hành. Hệ thống lưu thông tin thay đổi cùng phiên bản mới và cập nhật số liệu tổng hợp của kỳ trong cùng giao dịch. Hệ thống hiển thị kết quả lưu, số liệu hiện hành và trạng thái xác nhận. Nhân viên có thể kiểm tra kết quả trước khi tổng hợp theo SYS-OUT-06. |
| **Luồng thay thế** | **A1 · Thiếu lý do, căn cứ hoặc có dữ liệu chưa hợp lệ (bước 2–3)**. Hệ thống chỉ rõ nội dung cần bổ sung, chặn lưu và cho phép nhân viên sửa lại. **A2 · Hủy trước khi lưu (bước 2–3)**. Hệ thống kết thúc thao tác, giữ dữ liệu hiện hành và không tạo phiên bản mới. **A3 · Thay đổi nội dung đã xác nhận từ UC-ARE-05 (bước 3\)**. Nhân viên dùng nguồn đã được đối soát và xác nhận lại. Dữ liệu chưa thống nhất chưa đủ điều kiện khóa theo US-OUT-05. **A4 · Điều chỉnh sau khi mở khóa hợp lệ (bước 3–4)**. Hệ thống kiểm tra bản ghi thuộc phạm vi đã được mở và liên kết phiên bản điều chỉnh với hồ sơ mở khóa được phê duyệt. |
| **Luồng ngoại lệ** | **E1 · Người dùng thiếu quyền hoặc bản ghi ngoài phạm vi (bước 1 hoặc 3\)**. Hệ thống từ chối truy cập hoặc lưu. **E2 · Kỳ đã khóa và bản ghi chưa được mở khóa hợp lệ (bước 1 hoặc 3\)**. Hệ thống chặn sửa trực tiếp và dẫn chiếu UC-OUT-04. **E3 · Bản ghi đã đổi phiên bản (bước 3\)**. Hệ thống chặn ghi đè và yêu cầu tải lại dữ liệu để đối chiếu. **E4 · Lỗi lưu dữ liệu, lịch sử hoặc số liệu tổng hợp (bước 4\)**. Hệ thống hoàn tác giao dịch và báo điều chỉnh chưa được lưu. |

## SYS-OUT-05 \- Tra cứu sản lượng theo quyền

| Tên UC | Tra cứu sản lượng theo quyền |
| :---- | :---- |
| **Use case ID** | SYS-OUT-05 |
| **Mô tả** | Cho phép người dùng tìm và xem sản lượng, tình trạng kỳ và chứng từ liên quan trong phạm vi được cấp để theo dõi và đối soát. |
| **Actor** | Nhân viên Khai thác trong phạm vi được phân công hoặc được cấp quyền tra cứu. Trưởng phòng Khai thác trong phạm vi phòng ban quản lý. Kế toán và các bộ phận liên quan trong phạm vi quyền được cấp. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Người dùng mở chức năng Tra cứu sản lượng hoặc mở liên kết đến chi tiết bản ghi. |
| **Tiền điều kiện** | Người dùng đã đăng nhập và có quyền tra cứu. Bản ghi hoặc chứng từ được yêu cầu thuộc phạm vi dữ liệu người dùng được phép xem. |
| **Hậu điều kiện** | Hệ thống trả danh sách hoặc chi tiết và chứng từ phù hợp với tiêu chí và quyền hiện hành. Tra cứu giữ nguyên dữ liệu, phiên bản và trạng thái kỳ. |
| **Luồng cơ bản** | Người dùng mở màn hình Tra cứu sản lượng. Hệ thống xác định phạm vi theo quyền tra cứu, phân công hoặc phòng ban quản lý và chỉ hiển thị các giá trị lọc phù hợp. Người dùng chọn một hoặc nhiều tiêu chí gồm khách hàng, hợp đồng, loại dịch vụ, khu vực, khoảng thời gian hoặc trạng thái khóa kỳ rồi thực hiện tra cứu. Hệ thống áp dụng phạm vi quyền và bộ lọc trước khi trả kết quả. Danh sách hiển thị số lượng, đơn vị tính, kỳ ghi nhận, nguồn dữ liệu và trạng thái hiện hành, gồm thông tin kỳ đã khóa hay chưa. Người dùng chọn một bản ghi. Hệ thống kiểm tra lại quyền trên bản ghi và chứng từ, sau đó hiển thị chi tiết khách hàng, hợp đồng, dịch vụ, khu vực nếu có, số lượng, đơn vị, thời điểm phát sinh, kỳ, nguồn và chứng từ liên quan trong phạm vi được xem. Người dùng quay lại danh sách để tiếp tục tra cứu. |
| **Luồng thay thế** | **A1 · Không có kết quả trong phạm vi và tiêu chí đã chọn (bước 3\)**. Hệ thống thông báo không có dữ liệu và cho phép đổi hoặc xóa bộ lọc. **A2 · Dữ liệu thuộc kỳ chưa khóa (bước 3-4)**. Hệ thống hiển thị rõ tình trạng chưa khóa để người dùng nhận biết số liệu chưa được chốt cho thanh toán. **A3 · Mở chi tiết từ liên kết trực tiếp (bước 1\)**. Hệ thống áp dụng kiểm tra quyền và phạm vi như bước 4 trước khi hiển thị. |
| **Luồng ngoại lệ** | **E1 · Bản ghi hoặc chứng từ ngoài phạm vi, hoặc quyền đã thay đổi (bước 1-4)**. Hệ thống từ chối truy cập và không tiết lộ thông tin vượt quyền. **E2 · Bản ghi hoặc chứng từ không còn khả dụng (bước 4\)**. Hệ thống thông báo không thể mở mục đã chọn và cho phép quay lại danh sách. **E3 · Không tải được dữ liệu (bước 3-4)**. Hệ thống báo lỗi tải và cho phép thử lại với cùng tiêu chí. |

### SYS-OUT-06 \- Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ

## 

| Tên UC | Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ |
| :---- | :---- |
| **Use case ID** | SYS-OUT-06 |
| **Mô tả** | Lập bảng tổng hợp cho một hợp đồng trong một kỳ, đối chiếu nguồn và chuyển số liệu đủ điều kiện cho Trưởng phòng Khai thác xem xét. |
| **Actor** | Nhân viên Khai thác được cấp quyền tổng hợp và trình kỳ. Trưởng phòng Khai thác là người tiếp nhận để rà soát. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Nhân viên chọn Chuẩn bị khóa kỳ cho hợp đồng đã có dữ liệu sản lượng cần đối chiếu. |
| **Tiền điều kiện** | Người dùng đã đăng nhập và có quyền tổng hợp dữ liệu thuộc phạm vi kỳ của hợp đồng. Kỳ tồn tại và chưa khóa. |
| **Hậu điều kiện** | Bảng tổng hợp thể hiện số lượng theo từng nhóm, chứng từ hoặc xác nhận liên quan và các dòng chưa đủ điều kiện. Khi toàn bộ dữ liệu trong phạm vi đã đủ điều kiện, hệ thống chuyển bảng tổng hợp cho Trưởng phòng Khai thác xem xét theo SYS-OUT-07. Kỳ ở trạng thái chưa khóa trong giai đoạn này. |
| **Luồng cơ bản** | Nhân viên chọn khách hàng, hợp đồng và kỳ. Hệ thống kiểm tra phạm vi và tải các bản ghi thuộc hợp đồng trong khoảng thời gian của kỳ. Hệ thống nhóm số lượng theo khách hàng, hợp đồng, dịch vụ, đơn vị tính và khu vực nếu có. Mỗi tổng dùng cùng đơn vị tính. Nhân viên có thể mở các dòng chi tiết của từng nhóm. Hệ thống đánh dấu dòng thiếu chứng từ, chưa xác nhận, trùng hoặc còn sai lệch. Các dòng này hiển thị cùng lý do để xử lý và được loại khỏi tổng đủ điều kiện khóa. Nhân viên đối chiếu bảng tổng hợp với chứng từ gốc và biên bản xác nhận. Khi toàn bộ dữ liệu thuộc hợp đồng và kỳ đã hợp lệ, nhân viên chọn Hoàn tất và chuyển xem xét. Hệ thống kiểm tra lại quyền, tình trạng kỳ và số liệu hiện hành. Nếu đủ điều kiện, hệ thống chuyển bảng tổng hợp cùng dữ liệu đối chiếu đến Trưởng phòng Khai thác và hiển thị kết quả chuyển. |
| **Luồng thay thế** | **A1 · Thiếu chứng từ hoặc chưa có xác nhận hợp lệ (bước 3–4)**. Nhân viên bổ sung theo SYS-OUT-01 hoặc phối hợp hoàn tất UC-ARE-05. Hệ thống hiển thị các dòng cần xử lý và chờ tổng hợp lại. **A2 · Phát hiện dữ liệu trùng hoặc sai lệch (bước 3–4)**. Nhân viên đối chiếu nguồn và chuyển sang SYS-OUT-04 để điều chỉnh khi có căn cứ. Sau đó quay lại bảng tổng hợp và tải số liệu mới. **A3 · Thiếu bảng giá Effective (bước 3–5)**. Hệ thống hiển thị cảnh báo. Nhân viên vẫn có thể chuyển xem xét nếu sản lượng thực tế đã đủ điều kiện. |
| **Luồng ngoại lệ** | **E1 · Hợp đồng hoặc kỳ ngoài phạm vi (bước 1 hoặc 5\)**. Hệ thống từ chối tải hoặc chuyển bảng tổng hợp. **E2 · Kỳ đã khóa hoặc dữ liệu thay đổi trước khi chuyển (bước 5\)**. Hệ thống báo trạng thái hiện tại. Nếu kỳ còn mở, nhân viên tải lại và kiểm tra bảng tổng hợp mới. **E3 · Lỗi tải nguồn hoặc chuyển xem xét (bước 1–5)**. Hệ thống thông báo lỗi và cho phép thử lại. Hệ thống chỉ thông báo đã chuyển khi lưu thành công. |

## 

### SYS-OUT-07 \- Xem xét và xác nhận khóa kỳ sản lượng

## 

| Tên UC | Xem xét và xác nhận khóa kỳ sản lượng |
| :---- | :---- |
| **Use case ID** | SYS-OUT-07  |
| **Mô tả** | Kiểm tra và khóa toàn bộ sản lượng theo một hợp đồng và một kỳ, lưu phiên bản dữ liệu tại thời điểm khóa để truy vết và phục vụ thanh toán. |
| **Actor** | Trưởng phòng Khai thác có thẩm quyền trong phạm vi hợp đồng và kỳ. Nhân viên Khai thác tiếp nhận yêu cầu hoàn thiện khi có. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Trưởng phòng Khai thác mở bảng tổng hợp được chuyển xem xét từ SYS-OUT-06. |
| **Tiền điều kiện** | Trưởng phòng đã đăng nhập, có thẩm quyền khóa kỳ và được phép truy cập kỳ của hợp đồng. Kỳ chưa khóa và có bảng tổng hợp đã được chuyển xem xét. Tại thời điểm xác nhận, mọi bản ghi trong phạm vi khóa phải được kiểm tra, xác nhận hợp lệ và xử lý hết sai lệch. |
| **Hậu điều kiện** | Kỳ chuyển sang Đã khóa (Locked). Hệ thống lưu người khóa, thời điểm khóa và phiên bản dữ liệu đã chốt trong cùng giao dịch. Toàn bộ bản ghi trong phạm vi bị chặn ghi mới và sửa trực tiếp. Sai lệch phát hiện sau khóa chuyển sang UC-OUT-04. |
| **Luồng cơ bản** | Trưởng phòng mở kỳ cần xem xét. Hệ thống kiểm tra thẩm quyền và hiển thị tổng hợp, trạng thái xác nhận, nguồn, chứng từ, các lần điều chỉnh và cảnh báo trong phạm vi hợp đồng và kỳ. Trưởng phòng đối chiếu các nhóm tổng hợp với dữ liệu nguồn, kiểm tra các dòng chưa đạt và chọn Xác nhận khóa kỳ khi dữ liệu đủ điều kiện. Hệ thống kiểm tra lại thẩm quyền, trạng thái kỳ và phiên bản được xem xét, rồi kiểm tra toàn bộ dòng thuộc hợp đồng và kỳ. Chỉ tiếp tục khi mọi dòng đủ căn cứ, đã xác nhận và hết sai lệch. Hệ thống thực hiện chuyển trạng thái sang Locked, lưu phiên bản dữ liệu đã chốt, người khóa và thời điểm. Nếu đồng thời có yêu cầu ghi hoặc khóa khác, hệ thống kiểm tra lại tính nhất quán trước khi chốt. Hệ thống hiển thị kết quả khóa và phiên bản được chốt để người dùng có quyền tra cứu theo SYS-OUT-13. |
| **Luồng thay thế** | **A1 · Còn chứng từ thiếu, xác nhận thiếu hoặc sai lệch chưa giải quyết (bước 2–3)**. Hệ thống hiển thị dòng và nguyên nhân, chặn khóa toàn bộ kỳ của hợp đồng. Trưởng phòng có thể chọn Yêu cầu hoàn thiện, nhập lý do và chuyển lại cho Nhân viên Khai thác. Kỳ vẫn chưa khóa. **A2 · Có dịch vụ thiếu bảng giá Effective (bước 1–5)**. Trưởng phòng vẫn có thể khóa nếu sản lượng thực tế hợp lệ. Hệ thống ghi cảnh báo cho Kinh doanh và Kế toán xử lý trước khi lập bảng thanh toán. |
| **Luồng ngoại lệ** | **E1 · Thiếu thẩm quyền hoặc ngoài phạm vi quản lý (bước 1 hoặc 3\)**. Hệ thống từ chối xác nhận. **E2 · Kỳ đã khóa hoặc yêu cầu khác đã khóa trước (bước 3–4)**. Hệ thống hiển thị trạng thái hiện tại và chặn khóa lặp. **E3 · Bảng tổng hợp hoặc bản ghi đã đổi trong lúc rà soát (bước 3–4)**. Hệ thống chặn khóa theo dữ liệu cũ, yêu cầu tải và xem xét lại. **E4 · Lỗi lưu phiên bản hoặc trạng thái (bước 4\)**. Hệ thống hoàn tác giao dịch và báo khóa chưa thành công. |

## 

### SYS-OUT-13 \- Tra cứu danh sách và thông tin sản lượng theo quyền hạn

| Tên UC | Tra cứu danh sách và thông tin sản lượng theo quyền hạn |
| :---- | :---- |
| **Use case ID** | SYS-OUT-13  |
| **Mô tả** | Tra cứu danh sách, chi tiết và chứng từ sản lượng để theo dõi kỳ, đối soát và kiểm tra dữ liệu trong phạm vi được cấp. |
| **Actor** | Nhân viên Khai thác, Trưởng phòng Khai thác, Nhân viên Kế toán và người dùng từ bộ phận liên quan có quyền tra cứu. |
| **Độ ưu tiên** | Cao |
| **Trigger** | Người dùng chọn Tra cứu sản lượng hoặc mở liên kết đến chi tiết một bản ghi. |
| **Tiền điều kiện** | Người dùng đã đăng nhập và được cấp quyền tra cứu sản lượng. Mỗi truy vấn danh sách, chi tiết hoặc chứng từ chịu kiểm tra phạm vi theo quyền hiện hành. |
| **Hậu điều kiện** | Hệ thống hiển thị kết quả, chi tiết và chứng từ phù hợp với phạm vi truy cập và tiêu chí đã chọn. Tra cứu giữ nguyên bản ghi, phiên bản dữ liệu và trạng thái kỳ. |
| **Luồng cơ bản** | Hệ thống xác định phạm vi tra cứu. Nhân viên Khai thác xem theo phân công hoặc quyền được cấp. Trưởng phòng Khai thác xem trong phạm vi phòng ban quản lý. Kế toán và các bộ phận liên quan xem trong phạm vi được cấp. Người dùng chọn một hoặc nhiều bộ lọc theo khách hàng, hợp đồng, loại dịch vụ, khu vực, khoảng thời gian hoặc trạng thái khóa kỳ, sau đó chọn Tra cứu. Hệ thống áp dụng quyền và bộ lọc trước khi trả danh sách. Mỗi dòng hiển thị số lượng, đơn vị tính, kỳ ghi nhận, nguồn dữ liệu và trạng thái hiện hành, gồm tình trạng khóa kỳ. Người dùng chọn bản ghi. Hệ thống kiểm tra lại quyền trên bản ghi, hiển thị thông tin chi tiết và chứng từ liên quan được phép xem. Khi người dùng mở chứng từ, hệ thống kiểm tra phạm vi của bản ghi và quyền truy cập chứng từ. Người dùng có thể quay lại danh sách để tiếp tục tra cứu. |
| **Luồng thay thế** | **A1 · Không có kết quả phù hợp (bước 3\)**. Hệ thống hiển thị trạng thái không có dữ liệu và cho phép sửa hoặc xóa bộ lọc. **A2 · Kỳ chưa khóa (bước 3–4)**. Hệ thống hiển thị rõ trạng thái chưa khóa để người dùng phân biệt số liệu đang xử lý với phiên bản đã chốt. **A3 · Mở liên kết trực tiếp đến bản ghi hoặc chứng từ (bước 1\)**. Hệ thống thực hiện kiểm tra phạm vi tương ứng ở bước 4 hoặc 5 trước khi trả dữ liệu. |
| **Luồng ngoại lệ** | **E1 · Bản ghi hoặc chứng từ ngoài phạm vi, hoặc quyền đã bị thu hồi (bước 1–5)**. Hệ thống từ chối truy cập và không tiết lộ dữ liệu vượt quyền. **E2 · Bản ghi hoặc chứng từ không còn khả dụng (bước 4–5)**. Hệ thống thông báo không thể mở mục đã chọn và cho phép quay lại danh sách. **E3 · Lỗi tải danh sách, chi tiết hoặc chứng từ (bước 3–5)**. Hệ thống hiển thị thông báo lỗi và cho phép thử lại. |

