**USER STORIES: QUẢN LÝ KHU VỰC**

Khu vực Tạm ngưng bị hạn chế phát sinh giao dịch cung cấp dịch vụ mới. Toàn bộ các quy trình nghiệp vụ liên quan tuyệt đối không được chọn khu vực Tạm ngưng để lập bảng giá mới (PRC-01, US-PRC-01), không ký hợp đồng hoặc phụ lục mới có chỉ định khu vực này (CTR-08, US-CTR-01, US-CTR-09) và không tiếp nhận ghi nhận sản lượng phát sinh mới (OUT-01, US-OUT-01). Các công việc hoặc kỳ sản lượng đang dở dang phát sinh trước thời điểm tạm ngưng được tiếp tục xử lý và đối soát theo phương án đã xác nhận.

Tạm ngưng là trạng thái vận hành của khu vực mặt bằng trong quy hoạch cảng biển của công ty. Trạng thái này không tự thay đổi hiệu lực của hợp đồng đã ký hoặc bảng giá đang có hiệu lực, và không làm mất thông tin lịch sử của các hồ sơ đã phát sinh (ARE-04, ARE-05).

Cấu trúc phân cấp mặt bằng tổ chức theo cây phân cấp tối đa 3 cấp logic: Cảng biển → Bãi/Kho/Cầu bến → Phân khu/Block bãi (ARE-03), tuyệt đối không tạo vòng lặp quan hệ cha \- con. Việc tạm ngưng khu vực cấp cha được xử lý đồng bộ theo quy tắc cascade hoặc chặn theo quyết định của người có thẩm quyền (ARE-06).

Bảng giá dịch vụ và Phiếu sản lượng khi lưu trữ phải lưu giữ nguyên vẹn snapshot tên và mã khu vực tại thời điểm phát sinh (ARE-08), đồng bộ với nguyên tắc bảo toàn lịch sử của PAY-03.

Nhân viên Khai thác chỉ được ghi nhận, xác nhận sản lượng tại đúng khu vực mình được phân công phụ trách theo quyết định điều phối đang còn hiệu lực (ARE-10, Mục 5.5).

 

**1\.  Tạo mới khu vực và phân cấp ban đầu (UC-ARE-01)**

**US-ARE-01:  Tạo hồ sơ khu vực khai thác (sprint 1\)**

***Nguồn:**  UC-ARE-01 dòng cơ bản và A2, A3, A4. Đề bài mục 4.4, 4.5. Note phần khu vực. ARE-01, ARE-02, ARE-04, ARE-11.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn tạo hồ sơ khu vực khai thác đầy đủ thông số kỹ thuật và không trùng với hồ sơ đã có, để sử dụng đúng thông tin khi lập bảng giá dịch vụ và ghi nhận sản lượng khai thác thực tế.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác hoặc nhân viên Khai thác được giao quyền mới được thực hiện thao tác tạo hồ sơ khu vực mới.

**●  AC-02:** Người thực hiện nhập được mã khu vực, tên khu vực, loại khu vực, khu vực cấp cha (nếu có), tọa độ địa lý/vị trí, diện tích mặt bằng, sức chứa thiết kế và mô tả. Tên khu vực, mã khu vực và loại khu vực là thông tin bắt buộc.

**●  AC-03:** Theo quy tắc ARE-01, mã khu vực là duy nhất trong toàn công ty, gồm các ký tự viết hoa và chữ số không dấu (ví dụ: KV-CANG-A, KV-BEN-01), không trùng với bất kỳ khu vực nào đã có, kể cả khu vực đang Tạm ngưng.

**●  AC-04:** Theo quy tắc ARE-02, tên khu vực không được trùng với các khu vực khác có cùng khu vực cấp cha trực tiếp (ParentAreaId).

**●  AC-05:** Khi thiếu thông tin bắt buộc, mã bị trùng hoặc dữ liệu số (diện tích, sức chứa) không hợp lệ, không lưu hồ sơ và chỉ rõ nội dung cần bổ sung hoặc điều chỉnh.

**●  AC-06:** Khi lưu thành công, khu vực được cấp mã duy nhất và ở trạng thái Hoạt động. Người tạo, thời điểm tạo và toàn bộ thông tin ban đầu được ghi nhận vào nhật ký theo dõi biến động (ARE-11).

**●  AC-07:** Gửi lại cùng một yêu cầu tạo hoặc thực hiện lưu nhiều lần không tạo thêm khu vực trùng.

**●  AC-08:** Nếu người thực hiện dừng hoặc hủy thao tác trước khi lưu thì không tạo hồ sơ khu vực và giữ nguyên trạng thái danh mục hiện hành.

 

**US-ARE-02:  Thiết lập cấu trúc phân cấp mặt bằng cảng (sprint 1\)**

***Nguồn:**  UC-ARE-01 dòng cơ bản và A2. Note phần phân cấp mặt bằng. ARE-03.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn định vị và gắn kết khu vực mới vào đúng vị trí trên sơ đồ phân cấp mặt bằng cảng, để tổ chức cấu trúc không gian khoa học và phục vụ tổng hợp sản lượng theo từng cấp bến bãi.

**Acceptance  Criteria**

**●  AC-01:** Người thực hiện có thể chọn khu vực cấp cha từ sơ đồ phân cấp mặt bằng cảng.

**●  AC-02:** Theo quy tắc ARE-03, cấu trúc phân cấp mặt bằng tổ chức tối đa 3 cấp logic: Cấp 1 (Cảng biển / Cụm ICD) → Cấp 2 (Bãi / Kho / Cầu bến chính) → Cấp 3 (Phân khu chuyên dụng / Block bãi).

**●  AC-03:** Khi chọn khu vực cha, cấu trúc phân cấp được kiểm tra độ sâu. Nếu khu vực cha đã ở cấp 3, không cho phép tạo phân khu con cấp 4 và chỉ rõ giới hạn số cấp quy hoạch của công ty.

**●  AC-04:** Tuyệt đối không cho phép tạo vòng lặp quan hệ phân cấp giữa các khu vực (khu vực cha không thể trực thuộc chính khu vực con của mình).

**●  AC-05:** Khu vực cấp 1 không bắt buộc có khu vực cha (để trống khu vực cấp cha).

**●  AC-06:** Khi gắn cha thành công, đường dẫn phân cấp của khu vực được xác lập đầy đủ phục vụ việc tra cứu và thống kê sản lượng theo từng cấp.

 

**US-ARE-03:  Nhập danh mục khu vực ban đầu từ file bảng tính (Import Excel) (sprint 3\)**

***Nguồn:**  UC-ARE-01 mở rộng; Note mục 4 (UC-ARE-14). ARE-01, ARE-02, ARE-03, ARE-11.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn nhập hàng loạt danh mục khu vực từ tập tin bảng tính theo biểu mẫu chuẩn, để nhanh chóng thiết lập danh mục mặt bằng ban đầu khi đưa cảng hoặc phân khu mới vào vận hành.

**Acceptance  Criteria**

**●  AC-01:** Cung cấp tập tin mẫu chuẩn (.xlsx) có đầy đủ hướng dẫn định dạng, các cột bắt buộc và danh mục mã loại mặt bằng chuẩn hóa.

**●  AC-02:** Quá trình tiếp nhận dữ liệu được phân tích và xử lý theo đúng thứ tự phân cấp (khu vực cha cấp 1 xử lý trước, sau đó đến cấp 2 và cấp 3).

**●  AC-03:** Dữ liệu nhập vào phải tuân thủ toàn bộ các quy tắc nghiệp vụ: ARE-01 (không trùng mã trong công ty), ARE-02 (không trùng tên trong cùng cha), ARE-03 (không vượt quá 3 cấp và không tạo vòng lặp).

**●  AC-04:** Khi tập tin có dòng dữ liệu lỗi, báo cáo kết quả chi tiết từng dòng, chỉ rõ nguyên nhân lỗi ở cột ghi chú mà không làm gián đoạn việc ghi nhận các dòng hợp lệ.

**●  AC-05:** Toàn bộ quá trình nạp danh mục hàng loạt được lưu vết vào nhật ký theo dõi kèm tập tin nguồn đính kèm.

**●  AC-06:** Nếu người thực hiện hủy thao tác hoặc tập tin sai định dạng cấu trúc, việc xử lý dừng lại và giữ nguyên danh mục hiện hành.

 

**2\.  Cập nhật thông tin và quy hoạch mặt bằng khu vực (UC-ARE-02)**

**US-ARE-04:  Cập nhật thông tin và quy chuẩn kỹ thuật khu vực (sprint 1\)**

***Nguồn:**  UC-ARE-02 dòng cơ bản, A2, A4.1, A4.2, A5. Đề bài mục 4.10. Note phần cập nhật khu vực. ARE-02, ARE-07, ARE-08, ARE-11.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn cập nhật tên gọi, ranh giới, tọa độ và thông số sức chứa của khu vực, để hồ sơ mặt bằng phản ánh đúng năng lực khai thác thực tế mà không làm sai lệch dữ liệu lịch sử.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác hoặc nhân viên Khai thác được giao quyền mới được thực hiện cập nhật thông tin khu vực.

**●  AC-02:** Trước khi sửa, người thực hiện xem được mã khu vực, tên khu vực, loại hình và toàn bộ thông số kỹ thuật hiện hành để xác định đúng hồ sơ cần điều chỉnh.

**●  AC-03:** Người thực hiện có thể cập nhật tên khu vực, loại mặt bằng, tọa độ địa lý, diện tích, sức chứa thiết kế và mô tả. Tên mới không được trùng với các khu vực khác trong cùng khu vực cha theo quy tắc ARE-02.

**●  AC-04:** Theo quy tắc ARE-07, khi khu vực đã phát sinh bản ghi tham chiếu trong Bảng giá (PRC), Hợp đồng (CTR) hoặc Phiếu sản lượng (OUT), trường Mã khu vực bị khóa cố định, không được phép chỉnh sửa.

**●  AC-05:** Theo quy tắc ARE-08, việc cập nhật tên hoặc diện tích khu vực không làm thay đổi thông tin định danh đã lưu trong snapshot của các bảng giá, hợp đồng hoặc phiếu sản lượng đã lập trước đó.

**●  AC-06:** Khi có người khác đã cập nhật hồ sơ khu vực trong thời gian xử lý, người thực hiện được yêu cầu đối chiếu lại thông tin mới nhất trước khi lưu, tránh ghi đè làm mất thông tin.

**●  AC-07:** Khi lưu thành công, lưu lại người thực hiện, thời điểm, nội dung trước và sau, cùng lý do cập nhật vào nhật ký theo dõi biến động (ARE-11).

**●  AC-08:** Nếu người thực hiện hủy thao tác trước khi lưu thì thông tin hiện hành được giữ nguyên.

 

**US-ARE-05:  Điều chuyển vị trí phân cấp khu vực (Re-parenting) (sprint 2\)**

***Nguồn:**  UC-ARE-02 A3; UC-ARE-03. Note phần cấu trúc phân cấp. ARE-03, ARE-06, ARE-11.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn điều chuyển khu vực mặt bằng sang một khu vực cấp cha mới khi có sự tái quy hoạch bến bãi cảng, để cơ cấu tổ chức mặt bằng luôn khớp với thực tế mà không làm đứt gãy dữ liệu đã tham chiếu.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác mới có thẩm quyền phê duyệt thay đổi cấu trúc phân cấp cha \- con của khu vực.

**●  AC-02:** Tuyệt đối không cho phép chọn chính nó hoặc bất kỳ khu vực con/cháu nào thuộc nhánh trực thuộc làm khu vực cha mới, nhằm ngăn chặn hoàn toàn vòng lặp phân cấp theo quy tắc ARE-03.

**●  AC-03:** Kiểm tra tổng độ sâu phân cấp sau khi điều chuyển. Nếu nhánh di chuyển khiến các phân khu con vượt quá giới hạn 3 cấp, từ chối thực hiện và chỉ rõ lỗi độ sâu phân cấp.

**●  AC-04:** Việc chuyển khu vực sang cha khác không làm thay đổi mã định danh nội bộ; toàn bộ bảng giá và phiếu sản lượng đã tham chiếu khu vực này vẫn giữ nguyên liên kết dữ liệu.

**●  AC-05:** Đường dẫn phân cấp của khu vực được chuyển và toàn bộ các phân khu con trực thuộc được cập nhật đồng bộ sang nhánh cha mới.

**●  AC-06:** Ghi nhận đầy đủ thông tin khu vực cha cũ, khu vực cha mới, người thực hiện, thời điểm và lý do điều chuyển vào nhật ký kiểm toán (ARE-11).

 

**3\.  Tạm ngưng và kích hoạt lại hoạt động khu vực (UC-ARE-03)**

**US-ARE-06:  Tạm ngưng hoạt động khu vực khai thác (sprint 2\)**

***Nguồn:**  UC-ARE-03 dòng cơ bản, A2, A3; Note phần tạm ngưng; ARE-04, ARE-05, ARE-06, ARE-11; liên kết UC-PRC-01, UC-OUT-01, UC-CTR-01.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn tạm ngưng hoạt động một khu vực mặt bằng khi có sự cố kỹ thuật, nạo vét luồng tàu hoặc bảo trì nâng cấp, để ngăn chặn việc lập biểu giá mới, ký hợp đồng mới hoặc ghi nhận sản lượng phát sinh nhầm lẫn tại mặt bằng này.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác mới được xác nhận quyết định chuyển khu vực sang trạng thái Tạm ngưng.

**●  AC-02:** Khu vực phải đang ở trạng thái Hoạt động và người thực hiện bắt buộc phải cung cấp lý do tạm ngưng chi tiết. Thiếu lý do thì không thực hiện chuyển trạng thái.

**●  AC-03:** Trước khi xác nhận, người có thẩm quyền xem được danh sách rà soát gồm: các bảng giá đang hiệu lực (Effective), hợp đồng đang hoạt động (Hoạt động) có chỉ định khu vực, và các kỳ sản lượng chưa khóa đối soát.

**●  AC-04:** Theo quy tắc ARE-06, nếu khu vực tạm ngưng có chứa các phân khu con đang Hoạt động, Trưởng phòng Khai thác quyết định: Tạm ngưng đồng bộ toàn bộ nhánh con (Cascade Suspend) hoặc Chặn thao tác cho đến khi các phân khu con được xử lý riêng.

**● AC-05:** Sau khi ghi nhận Tạm ngưng, khu vực không được phép chọn khi lập Bảng giá mới (US-PRC-01), tạo Hợp đồng hoặc Phụ lục mới (US-CTR-01, US-CTR-09) và ghi nhận Sản lượng mới (US-OUT-01) theo quy tắc ARE-04 và CTR-08. Nhân viên Kinh doanh phụ trách các hợp đồng đang hiệu lực tại khu vực nhận được thông báo (US-CTR-28).

**●  AC-06:** Việc tạm ngưng không tự hủy bảng giá đang hiệu lực, không tự chấm dứt hợp đồng đang chạy và không làm mất dữ liệu sản lượng đã ghi nhận trước thời điểm tạm ngưng (ARE-05).

**●  AC-07:** Kỳ sản lượng chưa khóa có chứa dịch vụ phát sinh tại khu vực tạm ngưng vẫn được tiếp tục đối soát và thanh toán cho phần khối lượng đã thực hiện.

**●  AC-08:** Lưu lại trạng thái trước và sau, lý do, người xác nhận, thời điểm áp dụng và phương án xử lý nhánh con vào nhật ký kiểm toán (ARE-11).

**●  AC-09:** Thông báo quyết định tạm ngưng được gửi đến Phòng Kinh doanh và Phòng Khai thác để phối hợp điều chỉnh kế hoạch vận hành.

**●  AC-10:** Khu vực đã Tạm ngưng thì giữ nguyên trạng thái, không ghi nhận thêm lần chuyển đổi nếu gửi lại cùng một yêu cầu.

 

**US-ARE-07:  Kích hoạt lại khu vực đã tạm ngưng (sprint 2\)**

***Nguồn:**  UC-ARE-03 phần kích hoạt lại, A4; Note phần kích hoạt lại; ARE-04, ARE-06, ARE-11.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn kích hoạt lại khu vực đã tạm ngưng sau khi hoàn tất sửa chữa, bảo dưỡng mặt bằng, để đưa khu vực trở lại hoạt động thương mại bình thường.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác mới có thẩm quyền kích hoạt lại khu vực từ trạng thái Tạm ngưng sang Hoạt động.

**●  AC-02:** Người thực hiện bắt buộc phải nhập lý do kích hoạt lại và số hiệu biên bản nghiệm thu mặt bằng (nếu có).

**●  AC-03:** Theo quy tắc ARE-06, nếu là khu vực con (cấp 2 hoặc 3), khu vực cấp cha trực tiếp của nó bắt buộc phải đang ở trạng thái Hoạt động. Nếu khu vực cha đang Tạm ngưng, từ chối kích hoạt và yêu cầu kích hoạt khu vực cha trước.

**●  AC-04:** Sau khi kích hoạt thành công, khu vực được phép lựa chọn trở lại khi lập bảng giá, ký hợp đồng và ghi nhận sản lượng mới.

**●  AC-05:** Việc kích hoạt lại không tự động kích hoạt lại các bảng giá hoặc hợp đồng đã hết hạn trong thời gian khu vực tạm ngưng.

**●  AC-06:** Lưu lại trạng thái trước và sau, người thực hiện, thời điểm và lý do mở lại vào nhật ký kiểm toán (ARE-11).

**●  AC-07:** Thông báo mở lại hoạt động được gửi đến Phòng Khai thác và Phòng Kinh doanh để tiếp tục khai thác thương mại.

 

**4\.  Phân công nhân sự phụ trách địa bàn khai thác (UC-ARE-04)**

**US-ARE-08:  Gán danh mục dịch vụ được phép khai thác tại khu vực (sprint 2\)**

***Nguồn:**  UC-ARE-04 phần dịch vụ; Note mục 4 (UC-ARE-08); ARE-11, ARE-12; PRC-01, Mục 4.4, 4.5.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn quy định danh mục các dịch vụ cảng biển được phép cung cấp tại từng khu vực, để đảm bảo việc lập biểu giá và ghi nhận sản lượng thực tế luôn tuân thủ đúng năng lực hạ tầng kỹ thuật của mặt bằng.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác mới có quyền cấu hình danh mục dịch vụ cho từng khu vực mặt bằng.

**●  AC-02:** Khu vực phải đang ở trạng thái Hoạt động mới được phép bổ sung dịch vụ khai thác mới.

**●  AC-03:** Người thực hiện có thể chọn một hoặc nhiều dịch vụ từ danh mục dịch vụ chuẩn công ty (bốc dỡ tàu biển, lưu bãi container, đóng rút ruột, kiểm hóa, cấp điện container lạnh...).

**●  AC-04:** Khi thao tác gỡ bỏ một dịch vụ đang có bảng giá hiệu lực hoặc kỳ sản lượng chưa khóa tham chiếu, có cảnh báo rõ ràng và yêu cầu xác nhận lý do dừng dịch vụ.

**●  AC-05:** Theo quy tắc ARE-12, khi Nhân viên Kinh doanh lập bảng giá theo khu vực (US-PRC-01), chỉ được phép chọn các dịch vụ đã được phê duyệt cho khu vực đó.

**●  AC-06:** Theo quy tắc ARE-12, khi Nhân viên Khai thác ghi nhận sản lượng tại khu vực (US-OUT-01), danh mục dịch vụ phát sinh được giới hạn theo danh mục dịch vụ được phép của khu vực.

**●  AC-07:** Mọi thao tác gán thêm hoặc gỡ bỏ dịch vụ tại khu vực đều được ghi nhận đầy đủ vào nhật ký theo dõi (ARE-11).

 

**US-ARE-09:  Phân công nhân sự phụ trách địa bàn khai thác (sprint 2\)**

***Nguồn:**  UC-ARE-04 phần phân công; Note mục 4 (UC-ARE-09); ARE-10, Mục 4.7, Mục 5.5.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn phân công nhân viên Khai thác phụ trách từng khu vực mặt bằng theo thời gian hiệu lực, để kiểm soát thẩm quyền tác nghiệp theo đúng địa bàn được giao (tuân thủ ARE-10 và Mục 5.5).

**Acceptance  Criteria**

**●  AC-01:** Trưởng phòng Khai thác có thể phân công một hoặc nhiều nhân viên Khai thác vào một khu vực cụ thể.

**●  AC-02:** Mỗi phân công gồm: Nhân viên Khai thác, Vai trò tại địa bàn (Phụ trách điều độ / Giám sát hiện trường / Chỉ xem), Thời gian hiệu lực (từ ngày đến ngày), và tùy chọn kế thừa xuống các phân khu con trực thuộc.

**●  AC-03:** Nhân sự được phân công phải đang trong thời gian công tác hợp lệ tại công ty.

**●  AC-04:** Theo quy tắc ARE-10 và ràng buộc nghiệp vụ Mục 5.5, khi nhân viên Khai thác thực hiện ghi nhận hoặc ký xác nhận phiếu sản lượng (US-OUT-01, US-OUT-02), kiểm tra phân công địa bàn: chỉ nhân viên đang được phân công tại khu vực đó mới được ghi nhận dữ liệu.

**●  AC-05:** Nếu nhân viên không được phân công tại khu vực, từ chối quyền thao tác và chỉ rõ phạm vi địa bàn phụ trách hợp lệ của nhân viên.

**●  AC-06:** Khi hết thời hạn phân công (ToDate), quyền tác nghiệp tại địa bàn đó tự động hết hiệu lực mà không cần thao tác thu hồi thủ công.

**●  AC-07:** Mọi thao tác phân công mới, điều chỉnh thời hạn hoặc thu hồi phân công nhân sự địa bàn đều được ghi nhận vào nhật ký theo dõi (ARE-11).

 

**5\.  Theo dõi, đối soát và tổng hợp sản lượng theo khu vực (UC-ARE-05)**

**US-ARE-10:  Tra cứu và theo dõi sản lượng thực hiện theo khu vực (sprint 3\)**

***Nguồn:**  UC-ARE-05 dòng cơ bản, A2; Note mục 4 (UC-ARE-11); ARE-10, Mục 4.5; liên kết US-OUT-13.*

**User  Story**

Là một Nhân viên Khai thác hoặc Nhân viên Kế toán, tôi muốn tra cứu và xem tổng hợp sản lượng thực hiện theo khu vực và kỳ ghi nhận, để nắm bắt khối lượng vận hành thực tế và theo dõi hiệu suất sử dụng mặt bằng cảng.

**Acceptance  Criteria**

**●  AC-01:** Nhân viên Khai thác chỉ xem được số liệu sản lượng của các khu vực mình được phân công phụ trách (theo ARE-10); Trưởng phòng Khai thác, Nhân viên Kế toán và Ban Giám đốc xem được toàn bộ các khu vực.

**●  AC-02:** Số liệu sản lượng được tổng hợp linh hoạt theo các chỉ tiêu đo lường: số lượng container (20ft, 40ft, 45ft), khối lượng hàng rời (tấn), số lượt tàu/phương tiện bốc dỡ, số ngày lưu kho bãi.

**●  AC-03:** Thể hiện rõ tình trạng của kỳ sản lượng: Mở (Open), Đã đối soát (Reconciled), hoặc Đã khóa kỳ (Locked).

**●  AC-04:** Cung cấp bộ lọc theo kỳ đối soát (tháng/năm), khách hàng/hãng tàu, loại dịch vụ và phân khu trực thuộc.

**●  AC-05:** Cho phép xuất báo cáo tổng hợp sản lượng theo khu vực ra định dạng bảng tính hoặc tài liệu in phục vụ lưu trữ.

**●  AC-06:** Việc tra cứu không làm thay đổi số liệu sản lượng đã ghi nhận và không làm ảnh hưởng đến tiến trình khóa kỳ đang diễn ra.

 

**US-ARE-11:  Tiếp nhận và đối soát số liệu sản lượng khu vực phục vụ thanh toán (sprint 3\)**

***Nguồn:**  UC-ARE-05 A3; PAY-02, UC-OUT-02, UC-PAY-01; Note mục 4 (UC-ARE-11). ARE-08.*

**User  Story**

Là một Nhân viên Kế toán hoặc Nhân viên Khai thác, tôi muốn đối soát số liệu sản lượng đã xác nhận tại khu vực với chứng từ vận hành và chuyển giao cho bộ phận thanh toán, để làm căn cứ lập bảng thanh toán chi phí chính xác cho khách hàng.

**Acceptance  Criteria**

**●  AC-01:** Người thực hiện đối chiếu khối lượng ghi nhận trên phiếu kiểm đếm khu vực với nhật ký khai thác và chứng từ gốc (phiếu cân, biên bản giao nhận).

**●  AC-02:** Dữ liệu sản lượng khu vực sau khi kiểm tra hợp lệ được chuyển giao sang phân hệ Sản lượng (US-OUT-02) và phân hệ Thanh toán (US-PAY-01, US-PAY-02) để làm nguồn tính tiền.

**●  AC-03:** Theo quy tắc ARE-08, bản ghi sản lượng chuyển giao lưu giữ nguyên vẹn snapshot tên và mã khu vực tại thời điểm phát sinh để bảo toàn lịch sử thanh toán.

**●  AC-04:** Nếu phát hiện sai lệch số liệu, việc điều chỉnh phải tuân thủ đúng quy trình điều chỉnh sản lượng trước khóa kỳ (US-OUT-04) hoặc mở khóa đặc biệt (US-OUT-09), không được tự ý sửa trực tiếp trên danh mục khu vực.

**●  AC-05:** Khi kỳ sản lượng đã được xác nhận khóa (Locked), khóa quyền chỉnh sửa đối với dữ liệu sản lượng của khu vực trong kỳ đó.

**●  AC-06:** Toàn bộ kết quả đối soát và thời điểm bàn giao dữ liệu sản lượng được lưu vết vào hồ sơ phục vụ thanh tra.

 

**6\.  Kiểm kê, tra cứu danh mục và truy vết biến động khu vực (UC-ARE-06)**

**US-ARE-12:  Tra cứu danh sách và tìm kiếm khu vực khai thác (sprint 1\)**

***Nguồn:**  UC-ARE-06 dòng cơ bản, A2; Note mục 4 (UC-ARE-06); ARE-04.*

**User  Story**

Là một Nhân viên Khai thác hoặc Nhân viên Kinh doanh, tôi muốn tìm kiếm nhanh chóng khu vực mặt bằng theo mã hiệu, tên gọi, loại hình hoặc khu vực cha, để chọn đúng khu vực cần tác nghiệp mà không bị nhầm lẫn.

**Acceptance  Criteria**

**●  AC-01:** Người dùng có thể tìm kiếm theo mã khu vực hoặc tên khu vực, không phân biệt chữ hoa, chữ thường và hỗ trợ tiếng Việt không dấu.

**●  AC-02:** Hỗ trợ bộ lọc theo: Trạng thái (mặc định hiển thị Hoạt động, có tùy chọn xem Tạm ngưng hoặc Tất cả), Loại mặt bằng (Cảng, Cầu bến, Bãi CY, Kho CFS...), và Khu vực cấp cha.

**●  AC-03:** Cho phép chuyển đổi hiển thị linh hoạt giữa Dạng danh sách bảng và Dạng sơ đồ phân cấp mặt bằng.

**●  AC-04:** Kết quả tìm kiếm hiển thị rõ mã, tên, loại hình, trạng thái, khu vực cha, diện tích và số lượng phân khu con trực thuộc.

**●  AC-05:** Khi không tìm thấy kết quả phù hợp, thông báo rõ ràng kèm gợi ý điều chỉnh điều kiện tìm kiếm.

 

**US-ARE-13:  Xem hồ sơ chi tiết và thông tin liên kết của khu vực (sprint 1\)**

***Nguồn:**  UC-ARE-06 dòng cơ bản; Note mục 4 (UC-ARE-07); ARE-08, ARE-11.*

**User  Story**

Là một Nhân viên Khai thác hoặc Nhân viên Kinh doanh, tôi muốn xem hồ sơ chi tiết toàn diện của một khu vực mặt bằng bao gồm các thông số kỹ thuật, dịch vụ được phép, nhân sự phụ trách, bảng giá và sản lượng liên kết, để nắm rõ hiện trạng trước khi thực hiện nghiệp vụ.

**Acceptance  Criteria**

**●  AC-01:** Màn hình chi tiết hiển thị đầy đủ thông tin định danh: Mã khu vực, Tên khu vực, Trạng thái (Hoạt động / Tạm ngưng), Cấp bậc phân cấp, Tọa độ, Diện tích mặt bằng và Sức chứa thiết kế.

**●  AC-02:** Cấu trúc hồ sơ gồm các phần chuyên đề: Phân khu con, Dịch vụ được phép, Nhân sự phụ trách, Bảng giá dịch vụ, Sản lượng khai thác, Hợp đồng & Khách hàng, và Lịch sử biến động.

**●  AC-03:** Thể hiện thông tin tóm tắt: số lượng bảng giá đang hiệu lực, số hợp đồng đang hoạt động, và tổng sản lượng trong kỳ gần nhất.

**●  AC-04:** Các chức năng thao tác (Chỉnh sửa, Tạm ngưng, Kích hoạt lại, Gán dịch vụ, Phân công nhân sự) chỉ hiển thị với Trưởng phòng Khai thác.

**●  AC-05:** Nhân viên chỉ có quyền xem được tra cứu thông tin chi tiết nhưng không thể thay đổi dữ liệu của khu vực.

**●  AC-06:** Nếu mã khu vực không tồn tại hoặc đã bị xóa mềm, thông báo rõ không tìm thấy hồ sơ.

 

**US-ARE-14:  Tra cứu bảng giá dịch vụ áp dụng theo khu vực (sprint 3\)**

***Nguồn:**  UC-ARE-06 liên kết; Note mục 4 (UC-ARE-10); PRC-01, PRC-03, ARE-09.*

**User  Story**

Là một Nhân viên Kinh doanh hoặc Nhân viên Kế toán, tôi muốn tra cứu các bảng giá dịch vụ đang có hiệu lực áp dụng cho một khu vực cụ thể, để biết chính xác đơn giá hiện hành tại địa bàn phục vụ bảng giá hoặc kiểm tra tính cước.

**Acceptance  Criteria**

**●  AC-01:** Hiển thị danh sách các bảng giá dịch vụ có phạm vi áp dụng gắn với khu vực đó.

**●  AC-02:** Thông tin hiển thị gồm: Mã bảng giá, Tên bảng giá, Đối tượng khách hàng áp dụng, Loại dịch vụ, Đơn giá, Đơn vị tính, Thời hạn hiệu lực (từ ngày đến ngày) và Trạng thái (Effective, Draft, Superseded, Expired).

**●  AC-03:** Làm nổi bật phiên bản bảng giá đang có hiệu lực (Effective) tại thời điểm tra cứu.

**●  AC-04:** Cho phép lọc theo đối tượng khách hàng, loại dịch vụ và khoảng thời gian hiệu lực.

**●  AC-05:** Cung cấp liên kết mở xem chi tiết bảng giá đầy đủ trong phân hệ Quản lý Bảng giá (PRC).

 

**US-ARE-15:  Tra cứu hợp đồng và khách hàng liên kết theo khu vực (sprint 3\)**

***Nguồn:**  UC-ARE-06 liên kết; Note mục 4 (UC-ARE-12); Mục 4.1, 4.2; liên kết US-CTR-25.*

**User  Story**

Là một Nhân viên Kinh doanh hoặc Nhân viên Pháp chế, tôi muốn biết khu vực mặt bằng nào đang phục vụ những hợp đồng và khách hàng nào, để nắm rõ cam kết khai thác thương mại và phối hợp điều tiết mặt bằng khi hợp đồng sắp hết hạn.

**Acceptance  Criteria**

**●  AC-01:** Hiển thị danh sách các khách hàng và hợp đồng khai thác có chỉ định khu vực mặt bằng này.

**●  AC-02:** Thông tin hiển thị gồm: Tên khách hàng/hãng tàu, Mã số thuế, Số hợp đồng, Loại hợp đồng, Thời hạn hiệu lực và Trạng thái hợp đồng (Hoạt động, Draft, Expired, Terminated).

**●  AC-03:** Đánh dấu cảnh báo rõ ràng đối với các hợp đồng còn hiệu lực dưới 30 ngày (đồng bộ với US-CTR-25).

**●  AC-04:** Cung cấp liên kết mở xem hồ sơ chi tiết Hợp đồng và hồ sơ Khách hàng tại các phân hệ tương ứng.

**●  AC-05:** Phục vụ phối hợp giữa Phòng Kinh doanh và Phòng Khai thác trong việc lên kế hoạch gia hạn hoặc giải phóng bến bãi khi hết hạn hợp đồng.

 

**US-ARE-16:  Xem lịch sử biến động và nhật ký kiểm toán khu vực (sprint 3\)**

***Nguồn:**  UC-ARE-06 dòng cơ bản và A4, A5; Note mục 4 (UC-ARE-13); ARE-11, Mục 4.10.*

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn xem dòng thời gian nhật ký ghi nhận toàn bộ biến động dữ liệu của khu vực từ khi khởi tạo, để phục vụ công tác thanh kiểm tra và truy vết trách nhiệm khi có sai lệch số liệu.

**Acceptance  Criteria**

**●  AC-01:** Chỉ Trưởng phòng Khai thác và Ban Giám đốc mới được truy cập nhật ký biến động khu vực.

**●  AC-02:** Dữ liệu nhật ký là Append-only, được bảo toàn nguyên vẹn, tuyệt đối không cho phép chỉnh sửa hoặc xóa bỏ dưới bất kỳ hình thức nào theo quy tắc ARE-11 và Mục 4.10.

**●  AC-03:** Mỗi sự kiện ghi nhận đầy đủ: Thời điểm chính xác (năm-tháng-ngày giờ:phút:giây), Người thực hiện (Mã NV, Họ tên), Hành động (Tạo mới, Cập nhật, Đổi phân cấp, Tạm ngưng, Kích hoạt lại, Gán dịch vụ, Phân công nhân sự), Trạng thái trước và sau, Chi tiết thay đổi (so sánh giá trị cũ và mới), cùng Lý do thực hiện.

**●  AC-04:** Cung cấp bộ lọc nhật ký theo khoảng thời gian, người thực hiện và loại hành động biến động.

**●  AC-05:** Cho phép xuất báo cáo lịch sử biến động phục vụ công tác đối soát, giải trình và thanh tra.

**●  AC-06:** Khi dữ liệu khu vực hiện tại có sự thay đổi, toàn bộ các bản ghi nhật ký của các lần trước đó vẫn được giữ nguyên vẹn giá trị lịch sử.

**US-ARE-17:  Gán khu vực cho dịch vụ của hợp đồng và phụ lục**

**User  Story**

Là một Trưởng phòng Khai thác, tôi muốn gán khu vực thực hiện cho các dịch vụ của hợp đồng và phụ lục đang soạn, để việc bố trí mặt bằng do bộ phận nắm tình hình khai thác quyết định.

**Acceptance  Criteria**

**●  AC-01:** Khi Nhân viên Kinh doanh lưu hợp đồng hoặc phụ lục có dịch vụ gắn mặt bằng chưa có khu vực, hệ thống thông báo cho Trưởng phòng Khai thác và đưa hồ sơ vào danh sách chờ gán.

**●  AC-02:** Danh sách chỉ hiển thị khách hàng, dịch vụ, sản lượng ước tính, thời hạn và người phụ trách; không hiển thị giá trị hợp đồng và đơn giá.

**●  AC-03:** Trưởng phòng chỉ chọn được khu vực đang Hoạt động (kể cả các cấp cha) và có cung cấp dịch vụ đó. Có thể gán từng phần.

**●  AC-04:** Chỉ gán cho dịch vụ chưa có khu vực, hoặc có khu vực đã tạm ngưng, của hồ sơ Nháp hoặc Yêu cầu chỉnh sửa. Khu vực đã gán và còn hoạt động được giữ nguyên.

**●  AC-05:** Khi gán thành công, hệ thống ghi lịch sử hồ sơ và thông báo cho người phụ trách. Bảng giá và xác nhận của khách hàng không thay đổi.

**●  AC-06:** Hồ sơ còn dịch vụ gắn mặt bằng chưa có khu vực thì chưa được trình duyệt.
