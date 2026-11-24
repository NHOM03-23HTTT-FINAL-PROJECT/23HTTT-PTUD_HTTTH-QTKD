## 

[**1\. Ghi nhận sản lượng thực hiện (UC-OUT-01)	2**](#1.-ghi-nhận-sản-lượng-thực-hiện-\(uc-out-01\))

[US-OUT-01 \- Ghi nhận sản lượng thực tế từ chứng từ vận hành	2](#us-out-01---ghi-nhận-sản-lượng-thực-tế-từ-chứng-từ-vận-hành-\(sprint-2\))

[US-OUT-02 \- Tiếp nhận sản lượng đã xác nhận từ khu vực khai thác	2](#us-out-02---tiếp-nhận-sản-lượng-đã-xác-nhận-từ-khu-vực-khai-thác-\(sprint-2\))

[US-OUT-03 \- Kiểm tra và xử lý ngoại lệ khi ghi nhận sản lượng	3](#us-out-03---kiểm-tra-và-xử-lý-ngoại-lệ-khi-ghi-nhận-sản-lượng-\(sprint-2\))

[**2\. Điều chỉnh sản lượng trước khóa kỳ (UC-OUT-02)	3**](#2.-điều-chỉnh-sản-lượng-trước-khóa-kỳ-\(uc-out-02\))

[US-OUT-04 \- Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ	3](#us-out-04---điều-chỉnh-dữ-liệu-sản-lượng-khi-chưa-khóa-kỳ-\(sprint-2\))

[US-OUT-05 \- Xác nhận và truy vết dữ liệu sau điều chỉnh	4](#us-out-05---xác-nhận-và-truy-vết-dữ-liệu-sau-điều-chỉnh-\(sprint-2\))

[**3\. Khóa kỳ sản lượng thực hiện (UC-OUT-03)	4**](#3.-khóa-kỳ-sản-lượng-thực-hiện-\(uc-out-03\))

[US-OUT-06 \- Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ	4](#us-out-06---tổng-hợp-và-chuẩn-bị-dữ-liệu-sản-lượng-để-khóa-kỳ-\(sprint-2\))

[US-OUT-07 \- Xem xét và xác nhận khóa kỳ sản lượng	5](#us-out-07---xem-xét-và-xác-nhận-khóa-kỳ-sản-lượng-\(sprint-2\))

[US-OUT-08 \- Tiếp nhận dữ liệu sản lượng đã khóa để lập thanh toán	6](#us-out-08---tiếp-nhận-dữ-liệu-sản-lượng-đã-khóa-để-lập-thanh-toán-\(sprint-3\))

[**4\. Đề nghị và phê duyệt mở khóa kỳ sản lượng (UC-OUT-04)	6**](#4.-đề-nghị-và-phê-duyệt-mở-khóa-kỳ-sản-lượng-\(uc-out-04\))

[US-OUT-09 \- Lập và trình đề nghị mở khóa kỳ sản lượng	6](#us-out-09---lập-và-trình-đề-nghị-mở-khóa-kỳ-sản-lượng-\(sprint-3\))

[US-OUT-10 \- Xem xét và phê duyệt đề nghị mở khóa đặc biệt	7](#us-out-10---xem-xét-và-phê-duyệt-đề-nghị-mở-khóa-đặc-biệt-\(sprint-3\))

[US-OUT-11 \- Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh	7](#us-out-11---thực-hiện-mở-khóa-và-khóa-lại-kỳ-sản-lượng-sau-điều-chỉnh-\(sprint-3\))

[US-OUT-12 \- Kiểm tra ảnh hưởng của điều chỉnh sản lượng đến bảng thanh toán	8](#us-out-12---kiểm-tra-ảnh-hưởng-của-điều-chỉnh-sản-lượng-đến-bảng-thanh-toán-\(sprint-3\))

[**5\. Tra cứu sản lượng thực hiện (UC-OUT-05)	8**](#5.-tra-cứu-sản-lượng-thực-hiện-\(uc-out-05\))

[US-OUT-13 \- Tra cứu danh sách và thông tin sản lượng theo quyền hạn	8](#us-out-13---tra-cứu-danh-sách-và-thông-tin-sản-lượng-theo-quyền-hạn-\(sprint-2\))

[US-OUT-14 \- Tra cứu lịch sử điều chỉnh và phiên bản sản lượng	9](#us-out-14---tra-cứu-lịch-sử-điều-chỉnh-và-phiên-bản-sản-lượng-\(sprint-3\))

## 

## **1\. Ghi nhận sản lượng thực hiện (UC-OUT-01)** {#1.-ghi-nhận-sản-lượng-thực-hiện-(uc-out-01)}

### **US-OUT-01 \- Ghi nhận sản lượng thực tế từ chứng từ vận hành (sprint 2\)** {#us-out-01---ghi-nhận-sản-lượng-thực-tế-từ-chứng-từ-vận-hành-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác, tôi muốn ghi nhận sản lượng dịch vụ thực tế phát sinh dựa trên chứng từ và nhật ký vận hành để quản lý chính xác khối lượng dịch vụ đã thực hiện theo khách hàng, hợp đồng và kỳ ghi nhận.

**Acceptance Criteria**

* **AC-01:** Nhân viên Khai thác có thể lựa chọn khách hàng, hợp đồng, loại dịch vụ và kỳ ghi nhận sản lượng thuộc phạm vi được phân quyền.  
* **AC-02:** Nhân viên có thể nhập thông tin sản lượng gồm loại dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện và khu vực khai thác nếu có.  
* **AC-03:** Nhân viên có thể đính kèm chứng từ làm căn cứ ghi nhận, như phiếu cân, phiếu giao nhận, nhật ký vận chuyển hoặc phiếu xuất/nhập kho.  
* **AC-04:** Hệ thống kiểm tra thời điểm thực hiện dịch vụ với thời gian hiệu lực của hợp đồng/phụ lục và phạm vi dịch vụ đã thỏa thuận.  
* **AC-05:** Khi dữ liệu và chứng từ hợp lệ, nhân viên có thể xác nhận ghi nhận sản lượng vào kỳ đang mở.  
* **AC-06:** Khi ghi nhận thành công, hệ thống lưu thông tin bản ghi, chứng từ nguồn, người ghi nhận, thời điểm và trạng thái xác nhận.  
* **AC-07:** Không cho phép ghi nhận trực tiếp sản lượng vào kỳ đã khóa. Nếu cần điều chỉnh, nhân viên phải thực hiện theo UC-OUT-04.

### **US-OUT-02 \- Tiếp nhận sản lượng đã xác nhận từ khu vực khai thác (sprint 2\)** {#us-out-02---tiếp-nhận-sản-lượng-đã-xác-nhận-từ-khu-vực-khai-thác-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác, tôi muốn tiếp nhận dữ liệu sản lượng đã được xác nhận tại khu vực theo UC-ARE-05 để sử dụng làm nguồn ghi nhận sản lượng mà không phải nhập và đối soát lại cùng một dữ liệu.

**Acceptance Criteria**

* **AC-01:** Nhân viên có thể xem và lựa chọn dữ liệu sản lượng khu vực đã được xác nhận theo UC-ARE-05, thuộc phạm vi được phép xử lý.  
* **AC-02:** Dữ liệu được tiếp nhận phải có thông tin khu vực, loại dịch vụ, số lượng, đơn vị tính, thời điểm phát sinh và chứng từ xác nhận liên quan.  
* **AC-03:** Hệ thống không cho phép sử dụng dữ liệu khu vực chưa hoàn tất xác nhận làm nguồn sản lượng đủ điều kiện khóa kỳ.  
* **AC-04:** Khi tiếp nhận, dữ liệu OUT được liên kết với bản ghi nguồn ARE-05 để phục vụ đối chiếu và truy vết.  
* **AC-05:** Hệ thống không tạo bản ghi sản lượng trùng khi cùng một dữ liệu nguồn đã được tiếp nhận trước đó.  
* **AC-06:** Đối với dữ liệu đã được khách hàng xác nhận theo UC-ARE-05, nhân viên không phải thực hiện lại việc xác nhận cùng nội dung nếu không phát sinh sai lệch cần đối soát lại.

### **US-OUT-03 \- Kiểm tra và xử lý ngoại lệ khi ghi nhận sản lượng (sprint 2\)** {#us-out-03---kiểm-tra-và-xử-lý-ngoại-lệ-khi-ghi-nhận-sản-lượng-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác, tôi muốn kiểm tra và xử lý các trường hợp dữ liệu sản lượng thiếu, sai lệch hoặc chưa đáp ứng điều kiện nghiệp vụ để bảo đảm chỉ dữ liệu hợp lệ mới được xác nhận làm căn cứ khóa kỳ.

**Acceptance Criteria**

* **AC-01:** Khi dữ liệu thiếu thông tin bắt buộc hoặc chứng từ chưa hợp lệ, hệ thống không cho phép xác nhận hoàn tất và chỉ rõ nội dung cần bổ sung.  
* **AC-02:** Khi phát hiện bản ghi có cùng nguồn dữ liệu đã tồn tại, hệ thống cảnh báo và không cho phép ghi nhận trùng.  
* **AC-03:** Khi dịch vụ thực tế nằm ngoài phạm vi hợp đồng hoặc không đáp ứng điều kiện khai thác tại khu vực, nhân viên có thể lưu chứng từ dưới dạng ngoại lệ chờ xử lý và thông báo bộ phận liên quan.  
* **AC-04:** Dữ liệu ngoại lệ chưa được giải quyết không được xem là sản lượng hợp lệ để đưa vào tập dữ liệu đủ điều kiện khóa kỳ.  
* **AC-05:** Khi chưa có bảng giá Effective phù hợp, hệ thống vẫn cho phép ghi nhận và xác nhận sản lượng thực tế hợp lệ, đồng thời cảnh báo để Nhân viên kinh doanh và Kế toán xử lý trước khi lập bảng thanh toán.  
* **AC-06:** Khi kỳ sản lượng đã khóa, các sai lệch phát hiện sau khóa không được xử lý bằng cách sửa trực tiếp mà phải chuyển sang quy trình mở khóa đặc biệt theo UC-OUT-04.

## **2\. Điều chỉnh sản lượng trước khóa kỳ (UC-OUT-02)** {#2.-điều-chỉnh-sản-lượng-trước-khóa-kỳ-(uc-out-02)}

### **US-OUT-04 \- Điều chỉnh dữ liệu sản lượng khi chưa khóa kỳ (sprint 2\)** {#us-out-04---điều-chỉnh-dữ-liệu-sản-lượng-khi-chưa-khóa-kỳ-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác được phân quyền, tôi muốn điều chỉnh các bản ghi sản lượng bị sai lệch khi kỳ chưa khóa để bảo đảm dữ liệu phản ánh đúng hoạt động thực tế trước khi trình khóa kỳ.

**Acceptance Criteria**

* **AC-01:** Nhân viên chỉ được điều chỉnh dữ liệu sản lượng thuộc phạm vi được phân quyền và có kỳ đang mở hoặc đã được mở khóa hợp lệ.  
* **AC-02:** Nhân viên có thể xem nội dung bản ghi hiện tại và các chứng từ liên quan trước khi điều chỉnh.  
* **AC-03:** Nhân viên có thể điều chỉnh thông tin dịch vụ, số lượng, đơn vị tính, thời điểm thực hiện hoặc khu vực khai thác khi có căn cứ hợp lệ.  
* **AC-04:** Mỗi lần điều chỉnh phải ghi nhận lý do và căn cứ thay đổi; hệ thống không cho phép hoàn tất nếu thiếu lý do bắt buộc.  
* **AC-05:** Khi điều chỉnh thành công, hệ thống cập nhật số liệu tổng hợp của kỳ chưa khóa và lưu thông tin thay đổi.  
* **AC-06:** Nếu kỳ đã khóa và chưa được phê duyệt mở khóa theo UC-OUT-04, hệ thống không cho phép sửa dữ liệu.  
* **AC-07:** Khi người dùng hủy thao tác trước khi lưu, dữ liệu hiện hành được giữ nguyên và không phát sinh phiên bản điều chỉnh mới.

### **US-OUT-05 \- Xác nhận và truy vết dữ liệu sau điều chỉnh (sprint 2\)** {#us-out-05---xác-nhận-và-truy-vết-dữ-liệu-sau-điều-chỉnh-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác, tôi muốn kiểm tra lại dữ liệu đã điều chỉnh và lưu lịch sử thay đổi để bảo đảm số liệu mới có căn cứ xác nhận, không làm mất dữ liệu cũ và có thể truy vết khi cần đối soát.

**Acceptance Criteria**

* **AC-01:** Sau khi điều chỉnh, nhân viên có thể đối chiếu số liệu mới với chứng từ gốc và các thông tin xác nhận liên quan.  
* **AC-02:** Nếu điều chỉnh dữ liệu có nguồn từ UC-ARE-05 và làm thay đổi nội dung đã xác nhận tại khu vực, việc cập nhật phải dựa trên dữ liệu nguồn đã được đối soát và xác nhận lại.  
* **AC-03:** Nếu số liệu điều chỉnh chưa được các bên liên quan thống nhất, dữ liệu chưa được xác nhận đủ điều kiện khóa kỳ.  
* **AC-04:** Hệ thống lưu giá trị trước điều chỉnh, giá trị sau điều chỉnh, lý do, người thực hiện, thời điểm và chứng từ liên quan.  
* **AC-05:** Nếu dữ liệu hiện hành đã được người khác thay đổi trong thời gian xử lý, hệ thống không cho phép ghi đè bằng phiên bản cũ và yêu cầu nhân viên kiểm tra lại.  
* **AC-06:** Đối với điều chỉnh sau khi mở khóa đặc biệt, lịch sử thay đổi phải được liên kết với hồ sơ mở khóa đã được phê duyệt theo UC-OUT-04.

## **3\. Khóa kỳ sản lượng thực hiện (UC-OUT-03)** {#3.-khóa-kỳ-sản-lượng-thực-hiện-(uc-out-03)}

### **US-OUT-06 \- Tổng hợp và chuẩn bị dữ liệu sản lượng để khóa kỳ (sprint 2\)** {#us-out-06---tổng-hợp-và-chuẩn-bị-dữ-liệu-sản-lượng-để-khóa-kỳ-(sprint-2)}

**User Story**

Là một Nhân viên Khai thác, tôi muốn tổng hợp và kiểm tra các dữ liệu sản lượng đã được ghi nhận trong kỳ để lập bảng tổng hợp đầy đủ, chính xác trước khi trình Trưởng phòng Khai thác xác nhận khóa kỳ.

**Acceptance Criteria**

* **AC-01:** Nhân viên có thể lựa chọn kỳ cần khóa và xem các bản ghi sản lượng thuộc khách hàng, hợp đồng và khoảng thời gian tương ứng.  
* **AC-02:** Hệ thống hỗ trợ tổng hợp số lượng thực hiện theo từng loại dịch vụ, đơn vị tính, khách hàng, hợp đồng và khu vực nếu có.  
* **AC-03:** Nhân viên có thể đối chiếu kết quả tổng hợp với chứng từ nguồn và các biên bản xác nhận liên quan.  
* **AC-04:** Dữ liệu thiếu chứng từ, chưa được xác nhận hoặc còn sai lệch chưa xử lý phải được xác định rõ và không được đưa vào tập dữ liệu đủ điều kiện khóa.  
* **AC-05:** Khi phát hiện dữ liệu trùng hoặc sai lệch, nhân viên có thể thực hiện UC-OUT-02 để điều chỉnh trước khi tiếp tục trình khóa kỳ.  
* **AC-06:** Khi dữ liệu đáp ứng điều kiện, nhân viên có thể hoàn tất bảng tổng hợp và chuyển cho Trưởng phòng Khai thác xem xét khóa kỳ.

### **US-OUT-07 \- Xem xét và xác nhận khóa kỳ sản lượng (sprint 2\)** {#us-out-07---xem-xét-và-xác-nhận-khóa-kỳ-sản-lượng-(sprint-2)}

**User Story**

Là một Trưởng phòng Khai thác, tôi muốn kiểm tra và quyết định khóa kỳ sản lượng đã được tổng hợp để bảo đảm dữ liệu thực tế được chốt đúng thẩm quyền và không bị chỉnh sửa tùy tiện sau khi khóa.

**Acceptance Criteria**

* **AC-01:** Trưởng phòng Khai thác có thể xem bảng tổng hợp sản lượng, trạng thái xác nhận, dữ liệu nguồn và các điều chỉnh đã thực hiện trong kỳ.  
* **AC-02:** Chỉ Trưởng phòng Khai thác có thẩm quyền được phép xác nhận khóa kỳ sản lượng.  
* **AC-03:** Chỉ cho phép khóa kỳ khi các dữ liệu thuộc phạm vi khóa đã được kiểm tra, xác nhận hợp lệ và không còn sai lệch chưa giải quyết.  
* **AC-04:** Khi dữ liệu chưa đáp ứng điều kiện, Trưởng phòng có thể yêu cầu hoàn thiện kèm lý do; kỳ sản lượng giữ nguyên trạng thái chưa khóa.  
* **AC-05:** Khi xác nhận khóa thành công, kỳ chuyển sang trạng thái Đã khóa (Locked); hệ thống lưu người khóa, thời điểm và phiên bản dữ liệu tại thời điểm khóa.  
* **AC-06:** Dữ liệu sản lượng thuộc kỳ đã khóa không được chỉnh sửa trực tiếp nếu chưa được phê duyệt mở khóa đặc biệt.  
* **AC-07:** Không cho phép thực hiện khóa lặp đối với kỳ đã ở trạng thái Đã khóa.  
* **AC-08:** Trường hợp có dịch vụ chưa có bảng giá Effective, Trưởng phòng vẫn có thể khóa dữ liệu sản lượng thực tế hợp lệ; hệ thống ghi nhận cảnh báo để Nhân viên kinh doanh và Kế toán hoàn thiện điều kiện tính phí.

### **US-OUT-08 \- Tiếp nhận dữ liệu sản lượng đã khóa để lập thanh toán (sprint 3\)** {#us-out-08---tiếp-nhận-dữ-liệu-sản-lượng-đã-khóa-để-lập-thanh-toán-(sprint-3)}

**User Story**

Là một nhân viên Kế toán, tôi muốn tiếp nhận dữ liệu sản lượng đã được Phòng Khai thác xác nhận và khóa kỳ để sử dụng làm căn cứ lập bảng thanh toán dịch vụ theo đúng kỳ tính phí.

**Acceptance Criteria**

* **AC-01:** Sau khi kỳ sản lượng được khóa thành công, Phòng Kế toán có thể tiếp nhận thông tin kỳ và phiên bản sản lượng đã khóa.  
* **AC-02:** Kế toán có thể xem số lượng thực hiện theo khách hàng, hợp đồng, dịch vụ, đơn vị tính và kỳ, trong phạm vi được phân quyền.  
* **AC-03:** Dữ liệu sản lượng được sử dụng để lập bảng thanh toán phải thuộc kỳ tương ứng và đã được xác nhận khóa kỳ.  
* **AC-04:** Bảng thanh toán phải tham chiếu đến phiên bản dữ liệu sản lượng đã được sử dụng, để có thể đối chiếu khi dữ liệu nguồn phát sinh điều chỉnh sau này.  
* **AC-05:** Nếu dịch vụ chưa có bảng giá Effective phù hợp, Kế toán được cảnh báo và chưa thể hoàn tất việc lập bảng thanh toán cho phần dịch vụ đó cho đến khi điều kiện bảng giá được đáp ứng.  
* **AC-06:** Việc tiếp nhận dữ liệu đã khóa không trao cho Kế toán quyền chỉnh sửa trực tiếp dữ liệu sản lượng thuộc module OUT.

## **4\. Đề nghị và phê duyệt mở khóa kỳ sản lượng (UC-OUT-04)** {#4.-đề-nghị-và-phê-duyệt-mở-khóa-kỳ-sản-lượng-(uc-out-04)}

### **US-OUT-09 \- Lập và trình đề nghị mở khóa kỳ sản lượng (sprint 3\)** {#us-out-09---lập-và-trình-đề-nghị-mở-khóa-kỳ-sản-lượng-(sprint-3)}

**User Story**

Là một Trưởng phòng Khai thác, tôi muốn lập và trình đề nghị mở khóa khi phát hiện sai sót trong kỳ sản lượng đã khóa để xin phê duyệt điều chỉnh dữ liệu theo đúng thẩm quyền và có căn cứ giải trình.

**Acceptance Criteria**

* **AC-01:** Trưởng phòng Khai thác chỉ có thể lập đề nghị mở khóa đối với kỳ đang ở trạng thái Đã khóa.  
* **AC-02:** Trưởng phòng có thể xem phiên bản sản lượng đã khóa và xác định các bản ghi cần điều chỉnh.  
* **AC-03:** Đề nghị mở khóa phải ghi rõ kỳ sản lượng, nội dung sai lệch, lý do, căn cứ điều chỉnh và phạm vi dự kiến thay đổi.  
* **AC-04:** Trưởng phòng có thể đính kèm chứng từ, biên bản xác nhận hoặc tài liệu giải trình liên quan.  
* **AC-05:** Trước khi trình duyệt, hệ thống hỗ trợ xác định các bảng thanh toán đã sử dụng dữ liệu sản lượng của kỳ và ghi nhận ảnh hưởng dự kiến.  
* **AC-06:** Khi đề nghị hợp lệ và được trình thành công, hồ sơ chuyển sang Chờ phê duyệt và được gửi đến Ban Giám đốc.  
* **AC-07:** Hệ thống không cho phép tạo đề nghị trùng phạm vi với một đề nghị mở khóa khác đang xử lý của cùng kỳ.

### **US-OUT-10 \- Xem xét và phê duyệt đề nghị mở khóa đặc biệt (sprint 3\)** {#us-out-10---xem-xét-và-phê-duyệt-đề-nghị-mở-khóa-đặc-biệt-(sprint-3)}

**User Story**

Là một thành viên Ban Giám đốc có thẩm quyền, tôi muốn xem xét và quyết định đối với đề nghị mở khóa kỳ sản lượng để bảo đảm chỉ những trường hợp có căn cứ hợp lệ mới được phép điều chỉnh dữ liệu đã khóa.

**Acceptance Criteria**

* **AC-01:** Ban Giám đốc có thể xem hồ sơ đề nghị, phiên bản sản lượng đã khóa, nội dung sai lệch, lý do và chứng từ giải trình.  
* **AC-02:** Ban Giám đốc có thể xem thông tin ảnh hưởng dự kiến đến các bảng thanh toán đã sử dụng dữ liệu sản lượng liên quan.  
* **AC-03:** Khi chấp thuận, đề nghị chuyển sang trạng thái Đã chấp thuận và cho phép Trưởng phòng Khai thác thực hiện mở khóa theo phạm vi đã được phê duyệt.  
* **AC-04:** Khi không chấp thuận, người duyệt phải ghi nhận lý do; đề nghị chuyển sang Bị từ chối và kỳ sản lượng tiếp tục giữ trạng thái Đã khóa.  
* **AC-05:** Đề nghị chưa được phê duyệt không được sử dụng để mở khóa hoặc điều chỉnh dữ liệu.  
* **AC-06:** Hệ thống lưu người quyết định, thời điểm, kết quả và ý kiến phê duyệt cùng hồ sơ đề nghị.

### **US-OUT-11 \- Thực hiện mở khóa và khóa lại kỳ sản lượng sau điều chỉnh (sprint 3\)** {#us-out-11---thực-hiện-mở-khóa-và-khóa-lại-kỳ-sản-lượng-sau-điều-chỉnh-(sprint-3)}

**User Story**

Là một Trưởng phòng Khai thác, tôi muốn thực hiện mở khóa kỳ đã được phê duyệt, kiểm soát quá trình điều chỉnh và khóa lại dữ liệu để bảo đảm sản lượng sau điều chỉnh được xác nhận chính xác mà vẫn bảo toàn lịch sử trước đó.

**Acceptance Criteria**

* **AC-01:** Chỉ Trưởng phòng Khai thác được phân quyền mới có thể thực hiện mở khóa dựa trên đề nghị đã được Ban Giám đốc chấp thuận.  
* **AC-02:** Việc mở khóa chỉ được thực hiện trong phạm vi và đối với kỳ sản lượng đã được phê duyệt; không cho phép mở rộng phạm vi điều chỉnh ngoài hồ sơ được duyệt.  
* **AC-03:** Trước khi cho phép điều chỉnh, hệ thống bảo toàn phiên bản sản lượng đã khóa và liên kết phiên bản đó với hồ sơ mở khóa.  
* **AC-04:** Sau khi mở khóa hợp lệ, Nhân viên Khai thác được phân quyền có thể thực hiện UC-OUT-02 để điều chỉnh các bản ghi liên quan.  
* **AC-05:** Nếu điều chỉnh làm thay đổi dữ liệu đã được xác nhận tại khu vực, việc xác nhận lại phải tuân theo UC-ARE-05 trước khi khóa lại.  
* **AC-06:** Sau khi điều chỉnh hoàn tất và dữ liệu đáp ứng điều kiện, Trưởng phòng Khai thác có thể xác nhận khóa lại theo UC-OUT-03.  
* **AC-07:** Khi khóa lại thành công, hệ thống tạo phiên bản sản lượng mới, bảo toàn phiên bản cũ và lưu liên kết với hồ sơ mở khóa cùng lịch sử điều chỉnh.  
* **AC-08:** Sau khi khóa lại, dữ liệu tiếp tục bị hạn chế chỉnh sửa trực tiếp như các kỳ đã khóa thông thường.

### **US-OUT-12 \- Kiểm tra ảnh hưởng của điều chỉnh sản lượng đến bảng thanh toán (sprint 3\)** {#us-out-12---kiểm-tra-ảnh-hưởng-của-điều-chỉnh-sản-lượng-đến-bảng-thanh-toán-(sprint-3)}

**User Story**

Là một nhân viên Kế toán, tôi muốn đối chiếu phiên bản sản lượng trước và sau điều chỉnh để xác định ảnh hưởng đến các bảng thanh toán đã lập và thực hiện xử lý điều chỉnh phù hợp mà không làm mất tính toàn vẹn của hồ sơ thanh toán.

**Acceptance Criteria**

* **AC-01:** Khi một kỳ sản lượng được khóa lại sau điều chỉnh đặc biệt, Kế toán có thể tiếp nhận thông tin phiên bản cũ, phiên bản mới và các nội dung đã thay đổi.  
* **AC-02:** Kế toán có thể xem những bảng thanh toán đang tham chiếu đến phiên bản sản lượng trước điều chỉnh.  
* **AC-03:** Hệ thống hỗ trợ xác định các chênh lệch về số lượng, loại dịch vụ hoặc thông tin liên quan có khả năng ảnh hưởng đến kết quả thanh toán.  
* **AC-04:** Đối với bảng thanh toán chưa được phê duyệt, Kế toán có thể xử lý điều chỉnh theo quy trình chỉnh sửa bảng thanh toán được phép.  
* **AC-05:** Đối với bảng thanh toán đã Approved hoặc Signed, không cho phép sửa trực tiếp nội dung đã duyệt/ký; nếu phát sinh chênh lệch phải lập hồ sơ điều chỉnh theo UC-PAY-06.  
* **AC-06:** Nếu kết quả đối chiếu cho thấy phiên bản sản lượng mới không làm thay đổi nghĩa vụ thanh toán, Kế toán có thể ghi nhận kết luận không cần lập hồ sơ điều chỉnh, kèm căn cứ.  
* **AC-07:** Thông tin đối chiếu và kết quả xử lý được lưu để truy vết quan hệ giữa kỳ sản lượng, các phiên bản dữ liệu và bảng thanh toán liên quan.

## **5\. Tra cứu sản lượng thực hiện (UC-OUT-05)** {#5.-tra-cứu-sản-lượng-thực-hiện-(uc-out-05)}

### **US-OUT-13 \- Tra cứu danh sách và thông tin sản lượng theo quyền hạn (sprint 2\)** {#us-out-13---tra-cứu-danh-sách-và-thông-tin-sản-lượng-theo-quyền-hạn-(sprint-2)}

**User Story**

Là một người dùng được phân quyền truy cập dữ liệu sản lượng, tôi muốn tra cứu danh sách và thông tin chi tiết các bản ghi sản lượng thuộc phạm vi được phép để theo dõi hoạt động thực hiện dịch vụ và phục vụ công tác đối soát, quản lý.

**Acceptance Criteria**

* **AC-01:** Nhân viên Khai thác được xem dữ liệu sản lượng thuộc phạm vi được phân công hoặc được cấp quyền tra cứu.  
* **AC-02:** Trưởng phòng Khai thác được xem dữ liệu sản lượng thuộc phạm vi phòng ban mình quản lý.  
* **AC-03:** Nhân viên Kế toán và các phòng ban liên quan chỉ được xem dữ liệu sản lượng theo phạm vi quyền hạn được cấp.  
* **AC-04:** Người dùng có thể tra cứu sản lượng theo khách hàng, hợp đồng, loại dịch vụ, khu vực, khoảng thời gian hoặc trạng thái khóa kỳ.  
* **AC-05:** Danh sách kết quả hiển thị các thông tin cần thiết như số lượng, đơn vị tính, kỳ ghi nhận, nguồn dữ liệu và trạng thái hiện hành.  
* **AC-06:** Người dùng có thể xem thông tin chi tiết và chứng từ liên quan của bản ghi thuộc phạm vi được phép.  
* **AC-07:** Khi không tìm thấy dữ liệu phù hợp, hệ thống hiển thị kết quả không có dữ liệu và cho phép người dùng điều chỉnh tiêu chí tìm kiếm.  
* **AC-08:** Người dùng không được truy cập dữ liệu ngoài phạm vi phân quyền; việc tra cứu không làm thay đổi dữ liệu hoặc trạng thái kỳ sản lượng.

### **US-OUT-14 \- Tra cứu lịch sử điều chỉnh và phiên bản sản lượng (sprint 3\)** {#us-out-14---tra-cứu-lịch-sử-điều-chỉnh-và-phiên-bản-sản-lượng-(sprint-3)}

**User Story**

Là một người dùng có quyền tra cứu lịch sử sản lượng, tôi muốn xem các phiên bản dữ liệu, lịch sử điều chỉnh và thông tin liên kết với bảng thanh toán để phục vụ kiểm tra, đối soát và giải trình những thay đổi đã phát sinh.

**Acceptance Criteria**

* **AC-01:** Người dùng có quyền có thể xem trạng thái hiện hành của bản ghi và kỳ sản lượng, bao gồm thông tin đã khóa hay chưa khóa.  
* **AC-02:** Đối với dữ liệu chưa khóa, hệ thống thể hiện rõ rằng số liệu chưa phải phiên bản cuối cùng được xác nhận để phục vụ thanh toán.  
* **AC-03:** Khi bản ghi có điều chỉnh, người dùng có thể xem giá trị trước/sau, lý do, người thực hiện và thời điểm thay đổi.  
* **AC-04:** Nếu kỳ sản lượng đã được mở khóa đặc biệt, người dùng có thể tra cứu hồ sơ mở khóa, quyết định phê duyệt và các phiên bản dữ liệu liên quan.  
* **AC-05:** Khi một kỳ có nhiều phiên bản sản lượng đã khóa, người dùng có thể phân biệt phiên bản hiện hành và các phiên bản lịch sử mà không làm mất dữ liệu cũ.  
* **AC-06:** Người dùng có quyền có thể tra cứu chứng từ nguồn và thôn

