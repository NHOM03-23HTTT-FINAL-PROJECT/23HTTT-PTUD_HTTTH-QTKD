# **USER STORIES: QUẢN LÝ KHÁCH HÀNG**

Khách hàng Tạm ngưng bị hạn chế phát sinh giao dịch cung cấp dịch vụ mới. Công việc đang có được xử lý theo phương án xác nhận trong UC-CUS-03. Hồ sơ tính phí được hoàn thiện theo US-CUS-16.

Tạm ngưng là trạng thái của khách hàng trong quan hệ giao dịch với công ty. Trạng thái này không tự thay đổi hiệu lực của hợp đồng hoặc kết quả xử lý của các hồ sơ đã phát sinh.

## **1\. Tạo mới khách hàng (UC-CUS-01)**

### **US-CUS-01: Tạo hồ sơ khách hàng (sprint 1\)**

*Nguồn: UC-CUS-01 dòng cơ bản và A2, A3, A4. Đề bài mục 4.1. Note phần khách hàng.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn tạo hồ sơ khách hàng đầy đủ và không trùng với hồ sơ đã có để sử dụng đúng thông tin khi lập hợp đồng và thực hiện các nghiệp vụ liên quan.

**Acceptance Criteria**

* AC-01: Chỉ nhân viên được giao quyền tạo khách hàng mới được thực hiện thao tác.  
* AC-02: Nhân viên nhập được tên khách hàng, mã số thuế, địa chỉ, người đại diện và thông tin liên hệ. Tên, mã số thuế, địa chỉ và người đại diện là thông tin bắt buộc theo Note hiện hành.  
* AC-03: Theo quy tắc đang dùng trong Note cho khách hàng doanh nghiệp, mã số thuế gồm 10 hoặc 13 chữ số và không trùng với khách hàng đã có, kể cả khách hàng đang Tạm ngưng.  
* AC-04: Khi đã có khách hàng phù hợp, hệ thống không tạo thêm hồ sơ và cho phép người có quyền mở hồ sơ hiện có. Nếu khách hàng đang Tạm ngưng thì việc hợp tác trở lại được xử lý theo US-CUS-05.  
* AC-05: Khi thiếu thông tin bắt buộc hoặc email, số điện thoại đã nhập không hợp lệ, hệ thống không lưu và chỉ rõ nội dung cần bổ sung hoặc điều chỉnh.  
* AC-06: Khi lưu thành công, khách hàng được cấp mã duy nhất và ở trạng thái Hoạt động. Người tạo và thời điểm tạo được lưu lại.  
* AC-07: Gửi lại cùng một yêu cầu tạo hoặc bấm Lưu nhiều lần không tạo thêm khách hàng trùng.  
* AC-08: Nếu nhân viên dừng trước khi lưu thì không tạo hồ sơ khách hàng.

## **2\. Cập nhật thông tin khách hàng (UC-CUS-02)**

### **US-CUS-02: Cập nhật thông tin khách hàng (sprint 1\)**

*Nguồn: UC-CUS-02 dòng cơ bản và A2, A4.1, A4.2, A5. Đề bài mục 4.1, 4.10.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn cập nhật thông tin khách hàng thuộc phạm vi được giao để hồ sơ phản ánh đúng thông tin hiện tại và truy vết được các thay đổi.

**Acceptance Criteria**

* AC-01: Chỉ người được giao quyền cập nhật và có quyền trên khách hàng được chọn mới được lưu thay đổi.  
* AC-02: Trước khi sửa, nhân viên xem được mã khách hàng, mã số thuế và thông tin hiện tại để xác định đúng hồ sơ.  
* AC-03: Nhân viên có thể cập nhật tên, địa chỉ, người đại diện và thông tin liên hệ. Mã khách hàng không được thay đổi. Thay đổi mã số thuế được xử lý theo US-CUS-03.  
* AC-04: Khi thông tin bắt buộc bị bỏ trống hoặc nội dung mới không hợp lệ, hệ thống chỉ rõ lỗi và giữ nguyên thông tin đã lưu.  
* AC-05: Khi người khác đã cập nhật hồ sơ trong thời gian xử lý, nhân viên được yêu cầu đối chiếu thông tin mới nhất trước khi lưu. Nội dung mới của người khác không bị ghi đè âm thầm.  
* AC-06: Khi lưu thành công, hệ thống lưu người thực hiện, thời điểm, nội dung trước và sau, cùng lý do hoặc căn cứ thay đổi.  
* AC-07: Việc cập nhật khách hàng không tự thay đổi thông tin đã chốt trên hợp đồng hoặc bảng thanh toán đã duyệt.  
* AC-08: Nếu nhân viên hủy thao tác trước khi lưu thì thông tin hiện hành được giữ nguyên.

### **US-CUS-03: Thay đổi mã số thuế có kiểm soát (sprint 2\)**

*Nguồn: UC-CUS-02 A3. Note phần cập nhật khách hàng. Đây là giả định đang dùng trong đặc tả hiện hành.*

**User Story**

Là một người được giao quyền thay đổi mã số thuế của khách hàng, tôi muốn ghi nhận mã số thuế mới kèm lý do để cập nhật đúng hồ sơ và giữ được thông tin định danh trước khi thay đổi.

**Acceptance Criteria**

* AC-01: Người chỉ có quyền sửa thông tin thông thường không được thay đổi mã số thuế nếu chưa được giao quyền tương ứng.  
* AC-02: Người thực hiện phải cung cấp lý do thay đổi. Thiếu lý do thì không ghi nhận mã số thuế mới.  
* AC-03: Mã số thuế mới phải gồm 10 hoặc 13 chữ số theo quy tắc đang dùng trong Note và không trùng với khách hàng khác, kể cả khách hàng Tạm ngưng.  
* AC-04: Nếu không đủ quyền, mã số thuế không hợp lệ hoặc bị trùng, hệ thống chỉ rõ nguyên nhân và giữ nguyên thông tin đã lưu.  
* AC-05: Khi thay đổi thành công, mã khách hàng giữ nguyên. Mã số thuế trước và sau, lý do, người thực hiện và thời điểm được ghi vào lịch sử.  
* AC-06: Thông tin định danh đã lưu trên hợp đồng và bảng thanh toán đã chốt không bị tự động thay thế bằng mã số thuế mới.

## **3\. Tạm ngưng khách hàng (UC-CUS-03)**

### **US-CUS-04: Tạm ngưng giao dịch với khách hàng (sprint 1\)**

*Nguồn: UC-CUS-03 dòng cơ bản, A2.1, A2.2, A3.1 đến A3.3, A4 và A6.*

**User Story**

Là một Nhân viên hoặc Trưởng phòng Kinh doanh được giao thẩm quyền, tôi muốn tạm ngưng khách hàng sau khi xác định cách xử lý công việc đang có để ngăn giao dịch cung cấp dịch vụ mới và giữ được hồ sơ cần hoàn tất.

**Acceptance Criteria**

* AC-01: Chỉ người được giao thẩm quyền tạm ngưng mới được xác nhận quyết định và chuyển khách hàng sang Tạm ngưng.  
* AC-02: Khách hàng phải đang Hoạt động và có lý do tạm ngưng. Thiếu lý do hoặc chưa xác nhận thì khách hàng giữ Hoạt động.  
* AC-03: Trước khi xác nhận, người có thẩm quyền xem được hợp đồng Hoạt động, Approved, công việc đang thực hiện, hồ sơ đang duyệt và dịch vụ chưa tính phí trong phạm vi được giao.  
* AC-04: Khi còn nội dung liên quan, Kinh doanh lập danh sách ảnh hưởng. Khai thác xác định công việc tiếp tục hoặc dừng. Kế toán xác định phần dịch vụ cần tính phí. Pháp chế rà soát điều khoản khi cần.  
* AC-05: Phương án xử lý phải được người có thẩm quyền xác nhận cùng quyết định tạm ngưng. Chưa đủ căn cứ thì chưa chuyển trạng thái và phải làm rõ nội dung còn thiếu.  
* AC-06: Sau khi ghi nhận Tạm ngưng, hệ thống từ chối tạo hợp đồng và bảng giá phục vụ giao dịch cung cấp dịch vụ mới. Việc dùng hợp đồng hiện có không tự cho phép tiếp nhận thêm dịch vụ.  
* AC-07: Bảng giá chung không gắn với khách hàng không bị ảnh hưởng. Hồ sơ giá cần hoàn thiện để tính phí dịch vụ đã có phải theo quy trình bảng giá, không được dùng để mở giao dịch mới.  
* AC-08: Việc tạm ngưng không tự hủy hồ sơ, đổi trạng thái hợp đồng hoặc hủy lượt duyệt đang có. Công việc và hồ sơ liên quan được xử lý theo phương án đã xác nhận và điều kiện của từng phân hệ.  
* AC-09: Khách hàng Tạm ngưng vẫn được hoàn thiện, lập lại hoặc điều chỉnh bảng thanh toán cho phần dịch vụ đáp ứng US-CUS-16. Việc lập hồ sơ này không yêu cầu kích hoạt lại khách hàng.  
* AC-10: Hệ thống lưu trạng thái trước và sau, lý do, người xác nhận, thời điểm áp dụng và phương án xử lý khi có hồ sơ liên quan. Hồ sơ và lịch sử vẫn được tra cứu theo quyền.  
* AC-11: Khi có quy định thông báo áp dụng, các bộ phận liên quan nhận được quyết định, thời điểm và phương án xử lý theo phạm vi công việc.  
* AC-12: Khách hàng đã Tạm ngưng thì giữ nguyên trạng thái và không ghi nhận thêm lần chuyển Hoạt động sang Tạm ngưng khi gửi lại yêu cầu.

### **US-CUS-16: Hoàn thiện hồ sơ tính phí khi khách hàng tạm ngưng (sprint 3\)**

*Nguồn: UC-CUS-03 về xử lý hồ sơ đang có. PAY-01, PAY-02, PAY-05, PAY-06 và US-PAY-05 AC-06.*

**User Story**

Là một Nhân viên Kế toán được giao quyền, tôi muốn hoàn thiện hồ sơ tính phí cho dịch vụ đã thực hiện của khách hàng Tạm ngưng để ghi nhận đúng khoản phải thu mà không mở lại quyền phát sinh dịch vụ mới.

**Acceptance Criteria**

* AC-01: Chỉ người có quyền lập hoặc xử lý bảng thanh toán và có quyền trên hồ sơ liên quan mới được thực hiện. Khách hàng không phải chuyển sang Hoạt động để hoàn thiện hồ sơ tính phí.  
* AC-02: Phần dịch vụ được tính phí phải thuộc hợp đồng hiện có và đã thực hiện theo cam kết hoặc phương án xử lý được xác nhận. Không dùng ngoại lệ này để tiếp nhận dịch vụ mới.  
* AC-03: Hợp đồng và bảng giá phải áp dụng đúng kỳ dịch vụ. Sản lượng thực tế phải được Khai thác xác nhận và khóa kỳ theo điều kiện của phân hệ thanh toán.  
* AC-04: Dịch vụ đã thực hiện trước khi tạm ngưng vẫn được lập bảng thanh toán sau thời điểm tạm ngưng. Ngày lập bảng không làm thay đổi thời điểm thực hiện dịch vụ.  
* AC-05: Công việc được phép tiếp tục sau khi tạm ngưng được tính phí theo sản lượng thực tế đã xác nhận. Không tính trước phần chưa thực hiện chỉ vì hợp đồng còn thời hạn.  
* AC-06: Phần dịch vụ thực hiện ngoài phương án đã xác nhận phải được làm rõ trước khi chốt phí. Hệ thống giữ sản lượng và chứng từ để đối chiếu, không tự xóa phần phát sinh này.  
* AC-07: Nếu thiếu hoặc sai căn cứ giá, Kế toán chuyển Kinh doanh xử lý theo quy trình bảng giá. Không tự sửa giá đã chốt hoặc dùng giá hiện tại thay cho giá đúng kỳ.  
* AC-08: Bảng thanh toán đang duyệt tiếp tục theo quy trình và điều kiện của phân hệ. Trạng thái Tạm ngưng không tự hủy lượt duyệt hoặc thay đổi kết quả đã ghi nhận.  
* AC-09: Với bảng Rejected phải lập lại theo quy trình hiện hành, Kế toán được lập bảng thay thế cho phần dịch vụ đủ điều kiện. Hồ sơ mới phải nhận diện được bảng bị từ chối.  
* AC-10: Bảng Approved hoặc Signed không được sửa trực tiếp. Sai sót được xử lý bằng hồ sơ điều chỉnh hoặc hủy theo quy trình. Chỉ bảng đã Approved nội bộ mới được gửi ký.  
* AC-11: Bảng lập lại hoặc điều chỉnh phải đối chiếu hồ sơ trước đó để không tính trùng phí của cùng phần dịch vụ. Thiếu căn cứ đối chiếu thì chưa chốt hồ sơ.  
* AC-12: Việc lập, lập lại, điều chỉnh, duyệt hoặc ký bảng thanh toán không tự chuyển khách hàng sang Hoạt động và không tự thay đổi trạng thái hợp đồng.

## **4\. Kích hoạt lại khách hàng (UC-CUS-04)**

### **US-CUS-05: Kích hoạt lại khách hàng để tiếp tục giao dịch (sprint 1\)**

*Nguồn: UC-CUS-04 dòng cơ bản và A2, A3, A4. Note phần kích hoạt lại khách hàng.*

**User Story**

Là một Trưởng phòng Kinh doanh được giao thẩm quyền, tôi muốn kích hoạt lại khách hàng đã tạm ngưng sau khi xem xét lý do và thông tin hợp tác trở lại để tiếp tục giao dịch trên hồ sơ khách hàng hiện có.

**Acceptance Criteria**

* AC-01: Chỉ Trưởng phòng Kinh doanh hoặc người được giao quyền tương đương mới được xác nhận kích hoạt lại.  
* AC-02: Khách hàng phải đang Tạm ngưng. Không tạo một khách hàng mới để thay cho hồ sơ đang tạm ngưng.  
* AC-03: Người quyết định xem được hồ sơ khách hàng, lý do tạm ngưng, lịch sử chuyển trạng thái và thông tin liên quan đến việc hợp tác trở lại.  
* AC-04: Nếu thông tin chưa rõ, người quyết định có thể yêu cầu bổ sung và chưa chuyển khách hàng sang Hoạt động.  
* AC-05: Lý do kích hoạt lại là bắt buộc. Thiếu lý do hoặc chưa xác nhận thì khách hàng giữ Tạm ngưng.  
* AC-06: Khi xác nhận thành công, khách hàng chuyển sang Hoạt động. Trạng thái trước và sau, lý do, người xác nhận và thời điểm được ghi vào lịch sử.  
* AC-07: Sau khi kích hoạt lại, khách hàng được lựa chọn cho các giao dịch mới trong phạm vi quyền và điều kiện của từng phân hệ.  
* AC-08: Việc kích hoạt lại không tự khôi phục hợp đồng đã hủy, gia hạn hợp đồng hết hiệu lực hoặc thay đổi trạng thái hồ sơ liên quan.  
* AC-09: Gửi lại yêu cầu kích hoạt cho khách hàng đã Hoạt động không tạo thêm một lần chuyển từ Tạm ngưng sang Hoạt động.  
* AC-10: Hoàn thiện hồ sơ tính phí theo US-CUS-16 không yêu cầu kích hoạt lại khách hàng. Tiếp nhận giao dịch cung cấp dịch vụ mới vẫn phải đáp ứng trạng thái, quyền và điều kiện của từng phân hệ.

## **5\. Tra cứu thông tin và hồ sơ phục vụ Kinh doanh (UC-CUS-05)**

### **US-CUS-06: Tìm khách hàng phục vụ công việc Kinh doanh (sprint 1\)**

*Nguồn: UC-CUS-05 bước 1, 2 và A2, A3, A4. Note phần danh sách và tìm kiếm.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn tìm khách hàng theo mã, tên, mã số thuế và trạng thái để xác định đúng khách hàng trước khi làm việc.

**Acceptance Criteria**

* AC-01: Nhân viên chỉ nhận được kết quả khách hàng trong phạm vi được phép tiếp cận.  
* AC-02: Có thể tìm theo mã khách hàng, tên hoặc mã số thuế và lọc Hoạt động, Tạm ngưng hoặc cả hai trạng thái.  
* AC-03: Kết quả hiển thị mã khách hàng, tên, mã số thuế và trạng thái để phân biệt các khách hàng có tên tương tự.  
* AC-04: Nhân viên có thể mở thông tin khách hàng từ kết quả hoặc kết thúc khi danh sách đã cung cấp đủ thông tin cần thiết.  
* AC-05: Nếu không có kết quả phù hợp, hệ thống thông báo rõ và cho phép thay đổi tiêu chí tìm kiếm.  
* AC-06: Khách hàng Tạm ngưng vẫn được tìm thấy khi phù hợp với bộ lọc và phạm vi quyền. Việc xuất hiện trong kết quả tra cứu không đồng nghĩa được chọn để tạo giao dịch mới.

### **US-CUS-07: Xem thông tin và hồ sơ khách hàng để chuẩn bị giao dịch (sprint 1\)**

*Nguồn: UC-CUS-05 bước 3 đến bước 6 và A3, A4, A5.1, A5.2, A5.3. Đề bài mục 4.1.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn xem thông tin, đầu mối liên hệ và hồ sơ liên quan của khách hàng để chuẩn bị giao dịch dựa trên đúng bối cảnh hợp tác.

**Acceptance Criteria**

* AC-01: Nhân viên xem được thông tin nhận diện, người đại diện, đầu mối liên hệ và trạng thái hợp tác của khách hàng được phép truy cập.  
* AC-02: Từ hồ sơ khách hàng, nhân viên xem được các hợp đồng, bảng giá và bảng thanh toán liên quan trong phạm vi được phân quyền.  
* AC-03: Quyền xem khách hàng không tự cấp quyền xem mọi hồ sơ liên quan. Hồ sơ ngoài phạm vi không được mở, kể cả khi truy cập bằng đường dẫn trực tiếp.  
* AC-04: Hồ sơ được hiển thị phải thuộc đúng khách hàng hoặc hợp đồng của khách hàng. Nếu không có hồ sơ phù hợp thì hiển thị kết quả không có hồ sơ.  
* AC-05: Khi xem giá kỳ trước, nhân viên xác định được phiên bản và thời gian áp dụng. Bảng giá cũ không được mặc định là giá hiện hành.  
* AC-06: Khi chưa xác định được bảng giá áp dụng hoặc có nhiều bảng cùng hiệu lực và trùng phạm vi, hệ thống thể hiện tình trạng cần làm rõ và không tự chọn một bảng.  
* AC-07: Khi xem bảng thanh toán, thông tin đã lưu tại thời điểm lập được dùng để đối chiếu. Khác với thông tin khách hàng hiện tại không làm bảng cũ bị tự động cập nhật.  
* AC-08: Nhân viên vẫn được xem hồ sơ khách hàng Tạm ngưng theo quyền. Việc tra cứu không thay đổi trạng thái khách hàng hoặc hồ sơ.  
* AC-09: Sai lệch được phát hiện trên bảng thanh toán được chuyển Phòng Kế toán xử lý theo nghiệp vụ liên quan.

## **6\. Tra cứu hợp đồng và phụ lục phục vụ Pháp chế (UC-CUS-06)**

### **US-CUS-08: Tra cứu hợp đồng và phụ lục của khách hàng (sprint 3\)**

*Nguồn: UC-CUS-06 dòng cơ bản và A2.1, A2.2, A3, A4. Đề bài mục 4.1.*

**User Story**

Là một Nhân sự Pháp chế, tôi muốn tra cứu hợp đồng và phụ lục của đúng khách hàng để rà soát hiệu lực và các điều khoản liên quan trong phạm vi nhiệm vụ.

**Acceptance Criteria**

* AC-01: Nhân sự Pháp chế tìm được khách hàng theo thông tin nhận diện và chỉ mở được hồ sơ trong phạm vi được giao.  
* AC-02: Danh sách hợp đồng thể hiện số hoặc mã hợp đồng, khách hàng, thời gian hiệu lực và trạng thái. Có thể lọc theo khoảng thời gian và trạng thái.  
* AC-03: Từ hợp đồng được chọn, người thực hiện xem được các phụ lục gắn với hợp đồng đó và thông tin hiệu lực của từng phụ lục.  
* AC-04: Người có quyền mở được nội dung hợp đồng, phụ lục và tài liệu liên quan để đối chiếu điều khoản.  
* AC-05: Khách hàng Tạm ngưng vẫn được tra cứu các hợp đồng và phụ lục đã có. Thao tác xem không thay đổi trạng thái của các hồ sơ.  
* AC-06: Nếu không có hồ sơ phù hợp, người thực hiện được thông báo và có thể điều chỉnh phạm vi tra cứu hoặc kết thúc.  
* AC-07: Nếu thông tin chưa đủ để rà soát, người thực hiện ghi nhận nội dung cần làm rõ và đề nghị bộ phận phụ trách bổ sung. Không tự sửa nội dung hợp đồng đã chốt từ chức năng tra cứu.  
* AC-08: Quyền tra cứu không tự cấp quyền chỉnh sửa, phê duyệt hoặc ký hợp đồng và phụ lục.

## **7\. Tra cứu bảng giá và bảng thanh toán phục vụ Kế toán (UC-CUS-07)**

### **US-CUS-09: Tra cứu đúng bảng giá theo thời điểm áp dụng (sprint 3\)**

*Nguồn: UC-CUS-07 bước 1 đến bước 6 và A2.1, A2.2, A3.2, A4.1, A4.2. Đề bài mục 4.1, 4.4. User story bảng giá về giá theo ngày phát sinh.*

**User Story**

Là một Nhân viên Kế toán, tôi muốn tra cứu bảng giá của khách hàng theo dịch vụ, phạm vi và thời điểm áp dụng để đối chiếu đúng đơn giá của công việc cần kiểm tra.

**Acceptance Criteria**

* AC-01: Kế toán xác định được khách hàng, hợp đồng liên quan, dịch vụ và thời điểm cần tra cứu trong phạm vi được phép.  
* AC-02: Hiển thị được bảng giá gắn trực tiếp với khách hàng và bảng giá gắn với hợp đồng của khách hàng đó.  
* AC-03: Mỗi bảng giá thể hiện mã, phiên bản, phạm vi, thời gian áp dụng và trạng thái. Có thể xem đơn giá và thuế suất của dịch vụ được phép truy cập.  
* AC-04: Khi tra cứu một thời điểm trong quá khứ, kết quả xác định theo thời gian áp dụng của phiên bản. Bảng đã bị thay thế hoặc hết hiệu lực vẫn được xem cho giai đoạn từng áp dụng.  
* AC-05: Nếu trong kỳ có thay đổi phiên bản, Kế toán phân biệt được các khoảng áp dụng để đối chiếu đúng đơn giá, không mặc định dùng phiên bản mới nhất cho cả kỳ.  
* AC-06: Nếu không có bảng giá phù hợp hoặc có nhiều bảng trùng hiệu lực và phạm vi, hệ thống thể hiện rõ tình trạng cần làm rõ. Không tự lựa chọn một bảng làm căn cứ.  
* AC-07: Khách hàng Tạm ngưng vẫn được tra cứu bảng giá đã có. Việc tra cứu không tạo bảng giá mới hoặc sửa đơn giá đã lưu.  
* AC-08: Kết quả tra cứu không thay đổi đơn giá đã ghi nhận trên bảng thanh toán trước đó.

### **US-CUS-10: Tra cứu bảng thanh toán theo khách hàng (sprint 3\)**

*Nguồn: UC-CUS-07 A2.1, A2.2, A3.1, A3.2, A3.3. Đề bài mục 4.1, 4.6, 4.10.*

**User Story**

Là một Nhân viên Kế toán, tôi muốn tra cứu các bảng thanh toán của khách hàng theo hợp đồng, kỳ và tình trạng xử lý để đối chiếu hồ sơ tính phí và xác định nội dung cần làm rõ.

**Acceptance Criteria**

* AC-01: Kế toán chỉ xem được bảng thanh toán thuộc đúng khách hàng, hợp đồng và phạm vi được phép tiếp cận.  
* AC-02: Có thể lọc theo hợp đồng, kỳ tính phí và tình trạng xử lý.  
* AC-03: Danh sách thể hiện mã bảng, hợp đồng, kỳ tính phí, tổng tiền và trạng thái. Tình trạng phê duyệt, ký điện tử và phát hành được phân biệt rõ.  
* AC-04: Kế toán mở được chi tiết dịch vụ, đơn giá đã lưu, sản lượng tính phí, thuế và tổng tiền của bảng được phép xem.  
* AC-05: Khi thông tin khách hàng hoặc bảng giá hiện tại khác với hồ sơ cũ, hệ thống vẫn thể hiện thông tin và đơn giá đã ghi nhận trên bảng tại thời điểm lập.  
* AC-06: Khách hàng Tạm ngưng vẫn được tra cứu các bảng thanh toán đã phát sinh. Tra cứu không sửa bảng, không tạo hồ sơ mới và không tự kích hoạt lại khách hàng.  
* AC-07: Nếu không có bảng phù hợp, hệ thống thông báo rõ và cho phép điều chỉnh phạm vi tra cứu.  
* AC-08: Sai lệch được ghi nhận để Phòng Kế toán xử lý theo nghiệp vụ chỉnh sửa hoặc điều chỉnh tương ứng. Không sửa trực tiếp bảng đã duyệt hoặc đã ký từ chức năng tra cứu.  
* AC-09: Tổng tiền của bảng thanh toán không được thể hiện như số tiền đã thu hoặc công nợ còn lại khi chưa có dữ liệu nghiệp vụ thu tiền tương ứng.

## **8\. Xem lịch sử thay đổi khách hàng (UC-CUS-08)**

### **US-CUS-11: Truy vết các thay đổi trên hồ sơ khách hàng (sprint 3\)**

*Nguồn: UC-CUS-08 dòng cơ bản và A2, A3, A4, A5. Đề bài mục 4.10.*

**User Story**

Là một Trưởng phòng Kinh doanh được giao quyền truy vết, tôi muốn xem ai đã thay đổi gì trên hồ sơ khách hàng và vào thời điểm nào để kiểm tra, giải trình khi có sai lệch.

**Acceptance Criteria**

* AC-01: Trưởng phòng Kinh doanh, nhân sự Kinh doanh được giao quyền hoặc Quản trị hệ thống chỉ xem lịch sử trong phạm vi được phép. Quyền xem thông tin khách hàng không tự cấp quyền xem lịch sử.  
* AC-02: Có thể lọc lịch sử của khách hàng theo khoảng thời gian, người thực hiện và loại hành động.  
* AC-03: Khoảng thời gian có ngày bắt đầu sau ngày kết thúc thì không được áp dụng và người thực hiện được yêu cầu điều chỉnh.  
* AC-04: Lịch sử bao gồm tạo mới, cập nhật thông tin, thay đổi mã số thuế, tạm ngưng, kích hoạt lại và thay đổi người liên hệ đã được ghi nhận.  
* AC-05: Mỗi bản ghi thể hiện người thực hiện, thời điểm, hành động, nội dung hoặc trạng thái trước và sau, cùng lý do hoặc ghi chú nếu có.  
* AC-06: Khi thông tin hiện tại khác dữ liệu lịch sử, giá trị trước và sau đã lưu trong lịch sử vẫn được giữ để đối chiếu.  
* AC-07: Không người dùng nào được sửa hoặc xóa bản ghi lịch sử từ chức năng tra cứu.  
* AC-08: Khi không có bản ghi phù hợp, hệ thống thông báo rõ và cho phép điều chỉnh phạm vi. Không suy ra rằng chưa từng có thay đổi chỉ từ một bộ lọc không có kết quả.

## **9\. Quản lý người liên hệ (UC-CUS-09)**

### **US-CUS-12: Bổ sung người liên hệ của khách hàng (sprint 2\)**

*Nguồn: UC-CUS-09 bước 1 đến bước 6 và A3, A5. Note phần người liên hệ.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn lưu các đầu mối liên hệ của khách hàng theo vai trò công việc để phối hợp đúng người khi trao đổi về vận hành, hồ sơ hoặc thanh toán.

**Acceptance Criteria**

* AC-01: Chỉ nhân viên được giao quản lý thông tin liên hệ của khách hàng mới được bổ sung đầu mối.  
* AC-02: Người liên hệ được gắn với một hồ sơ khách hàng đã tồn tại.  
* AC-03: Nhân viên nhập được họ tên, chức vụ, vai trò công việc, email và số điện thoại của đầu mối liên hệ.  
* AC-04: Thông tin email và số điện thoại đã nhập phải hợp lệ. Thông tin chưa rõ hoặc không hợp lệ thì được chỉ ra để bổ sung trước khi ghi nhận.  
* AC-05: Nếu đầu mối đã có trong hồ sơ, nhân viên tiếp tục cập nhật theo US-CUS-13 thay vì bổ sung lại cùng một người.  
* AC-06: Khi lưu thành công, người liên hệ xuất hiện trong danh sách hiện hành của đúng khách hàng. Người thực hiện, thời điểm và nội dung bổ sung được lưu vào lịch sử.  
* AC-07: Nếu đầu mối được chọn làm liên hệ chính thì phải đáp ứng US-CUS-15.  
* AC-08: Hủy thao tác trước khi lưu không bổ sung người liên hệ.

### **US-CUS-13: Cập nhật thông tin người liên hệ  (sprint 2\)**

*Nguồn: UC-CUS-09 A2.1, A3, A5 và bước 3 đến bước 6\.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn cập nhật thông tin đầu mối liên hệ đã có để sử dụng đúng thông tin liên lạc khi khách hàng thông báo thay đổi.

**Acceptance Criteria**

* AC-01: Nhân viên chỉ cập nhật người liên hệ thuộc khách hàng được giao quản lý.  
* AC-02: Trước khi sửa, nhân viên xem được thông tin hiện tại của đúng đầu mối để đối chiếu.  
* AC-03: Có thể cập nhật họ tên, chức vụ, vai trò công việc, email và số điện thoại. Việc thay đổi liên hệ chính được xử lý theo US-CUS-15.  
* AC-04: Thông tin không hợp lệ hoặc chưa rõ thì không được ghi nhận thành thông tin hiện hành và phải được bổ sung, xác nhận lại.  
* AC-05: Khi cập nhật thành công, thông tin mới được lưu cùng người thực hiện, thời điểm và nội dung trước và sau.  
* AC-06: Việc sửa đầu mối hiện tại không tự thay đổi thông tin người liên hệ hoặc người ký đã lưu trên hồ sơ giao dịch đã chốt.  
* AC-07: Nếu nhân viên hủy trước khi lưu thì thông tin liên hệ hiện hành được giữ nguyên.

### **US-CUS-14: Loại người không còn là đầu mối liên hệ  (sprint 2\)**

*Nguồn: UC-CUS-09 A2.2, A5 và mục tiêu bảo toàn lịch sử.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn loại người không còn phụ trách khỏi danh sách liên hệ hiện hành để tránh tiếp tục liên lạc nhầm đầu mối.

**Acceptance Criteria**

* AC-01: Nhân viên chỉ loại người liên hệ thuộc khách hàng được giao quản lý.  
* AC-02: Trước khi xác nhận, nhân viên xác định đúng khách hàng và người cần loại khỏi danh sách hiện hành.  
* AC-03: Sau khi xác nhận, người đó không còn được lựa chọn làm đầu mối liên hệ hiện hành của khách hàng.  
* AC-04: Nếu người bị loại là liên hệ chính, người đó không còn được đánh dấu chính. Không tự chọn một đầu mối khác làm chính khi chưa có xác nhận của nhân viên.  
* AC-05: Hồ sơ khách hàng, các hồ sơ giao dịch đã phát sinh và lịch sử người liên hệ vẫn được giữ nguyên.  
* AC-06: Người thực hiện, thời điểm và nội dung thay đổi được lưu vào lịch sử.  
* AC-07: Nếu không xác nhận thì danh sách liên hệ hiện hành được giữ nguyên.

### **US-CUS-15: Xác định hoặc thay đổi người liên hệ chính  (sprint 2\)**

*Nguồn: UC-CUS-09 bước 4, A4. Note phần người liên hệ.*

**User Story**

Là một Nhân viên Kinh doanh, tôi muốn xác định một đầu mối liên hệ chính của khách hàng để các bộ phận biết người cần ưu tiên liên hệ.

**Acceptance Criteria**

* AC-01: Chỉ nhân viên được giao quản lý thông tin liên hệ mới được xác nhận đầu mối chính.  
* AC-02: Chỉ người còn trong danh sách liên hệ hiện hành của đúng khách hàng mới được chọn làm chính.  
* AC-03: Tại một thời điểm, một khách hàng có tối đa một người liên hệ chính.  
* AC-04: Khi xác nhận người chính mới, người đó được đánh dấu chính và người chính cũ được bỏ đánh dấu trong cùng một lần ghi nhận.  
* AC-05: Việc thay đầu mối chính không loại người cũ khỏi danh sách liên hệ hiện hành.  
* AC-06: Hệ thống lưu đầu mối chính trước và sau, người thực hiện và thời điểm thay đổi.  
* AC-07: Nếu nhân viên không xác nhận thì đầu mối chính hiện tại được giữ nguyên.

