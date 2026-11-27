**Quản lý bảng giá (UC-PRC-01 → UC-PRC-08)**

# **US-PRC-01 \- Lập bảng giá dự thảo Nguồn: UC-PRC-01 bước 1-4, A1, A2, A3.1, A3.2, A4 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn lập bảng giá dự thảo cho khách hàng theo một phạm vi áp dụng và thời gian hiệu lực rõ ràng, để gửi khách hàng xác nhận và trình duyệt.

Acceptance Criteria

* AC-01: Nhân viên chỉ lập được bảng giá khi khách hàng không bị tạm ngưng và hợp đồng liên quan ở trạng thái Đã duyệt hoặc Có hiệu lực. Nếu hợp đồng chưa duyệt, đã hủy hoặc đã hết hiệu lực thì không được lập bảng giá.  
* AC-02: Bảng giá phải xác định rõ phạm vi áp dụng: khách hàng, hợp đồng, nhóm dịch vụ hoặc loại dịch vụ (PRC-01). Chưa xác định phạm vi thì không lưu được.  
* AC-03: Mỗi dòng bảng giá gồm:  
  * loại dịch vụ thuộc hợp đồng;  
  * khu vực thực hiện (với dịch vụ gắn mặt bằng); danh sách chỉ hiện các khu vực đang Hoạt động thuộc khu vực thực hiện của hợp đồng;  
  * đơn vị tính (container, tấn, chuyến, ngày lưu kho);  
  * đơn giá;  
  * thuế suất.  
* AC-04: Trong một bảng giá, mỗi loại dịch vụ chỉ có một đơn giá.  
* AC-05: Bảng giá có thời gian hiệu lực từ ngày đến ngày. Ngày bắt đầu không được sau ngày kết thúc (PRC-02). Thời gian hiệu lực phải nằm trong thời hạn hợp đồng.  
* AC-06: Trước khi lập, nhân viên xem được các bảng giá cùng đối tượng đang ở trạng thái Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa, Bị từ chối, Đã duyệt hoặc Đang áp dụng.  
* AC-07: Nếu cùng đối tượng đã có bảng giá chưa được duyệt, hệ thống không tạo bảng giá mới mà cho nhân viên tiếp tục xử lý bảng giá đó.  
* AC-08: Nếu cùng đối tượng đã có bảng giá Đã duyệt hoặc Đang áp dụng trùng thời gian: nếu cùng phạm vi áp dụng, đây là thay đổi giá và nhân viên chuyển sang tạo phiên bản mới (US-PRC-13); nếu khác phạm vi áp dụng, hệ thống không cho lưu cho đến khi nhân viên điều chỉnh thời gian hiệu lực hoặc bỏ các dịch vụ trùng (PRC-03).  
* AC-09: Bảng giá mới lập ở trạng thái Dự thảo (Draft). Người lập và thời điểm lập được lưu lại.

# **US-PRC-02 \- Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng Nguồn: UC-PRC-01 bước 5-7, A6; UC-PRC-05 bước 7 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn gửi bảng giá dự thảo cho khách hàng và ghi nhận phản hồi của khách hàng ngay trên bảng giá đó, để chỉ trình duyệt bảng giá khi hai bên đã thống nhất mức giá.

Acceptance Criteria

* AC-01: Bảng giá dự thảo được gửi cho khách hàng (qua email nếu không gặp trực tiếp, còn gặp trực tiếp thì export ra file sau đó gửi cho khách hàng xem); người gửi, thời điểm gửi và hình thức gửi (email / export file) được lưu lại.  
* AC-02: Nhân viên ghi nhận trên bảng giá việc khách hàng đồng ý hay không đồng ý, kèm tài liệu xác nhận (email, văn bản có chữ ký…).  
* AC-03: Nếu khách hàng chưa đồng ý, nhân viên điều chỉnh bảng giá dự thảo (US-PRC-04) và gửi lại. Mỗi lần gửi và phản hồi được lưu trong lịch sử của bảng giá.  
* AC-04: Nếu hai bên không thống nhất, nhân viên hủy bảng giá dự thảo kèm lý do (US-PRC-03).  
* AC-05: Chỉ bảng giá đã được khách hàng xác nhận đồng ý mới được trình duyệt.  
* AC-06: Được gửi và ghi nhận phản hồi khi bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối.  
* AC-07: Xác nhận của khách hàng gắn với nội dung bảng giá tại thời điểm xác nhận. Khi bảng giá được sửa phạm vi áp dụng, dòng giá, dịch vụ hoặc thời gian hiệu lực (US-PRC-04), xác nhận trước đó không còn giá trị để trình duyệt.

# **US-PRC-03 \- Hủy bảng giá dự thảo Nguồn: UC-PRC-07; UC-PRC-01 A6; UC-PRC-02 A4; UC-PRC-05 A7, A8.1; UC-PRC-06 A6 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn hủy bảng giá chưa được duyệt khi hai bên không thống nhất được giá, để đóng hồ sơ và lưu lại lý do.

Acceptance Criteria

* AC-01: Chỉ hủy được bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối. Bảng giá đang Chờ duyệt phải được rút trước (US-PRC-06). Ngoại lệ: khi hợp đồng bị hủy hoặc chấm dứt, bảng giá đang Chờ duyệt được kết thúc lượt duyệt và chuyển sang Đã hủy mà không cần rút (US-PRC-16 AC-05).  
* AC-02: Bảng giá Đã duyệt hoặc Đang áp dụng thì không được hủy.  
* AC-03: Hủy bắt buộc ghi lý do.  
* AC-04: Sau khi hủy, bảng giá chuyển sang Đã hủy, không được sửa hay trình duyệt. Nội dung và lịch sử được giữ nguyên.  
* AC-05: Sau khi hủy, khách hàng được thông báo bảng giá dự thảo không còn giá trị.  
* AC-06: Bảng giá Bị từ chối mà không trình lại phải được hủy để đóng hồ sơ; khi đó mới lập được bảng giá mới hoặc phiên bản mới cho cùng đối tượng (US-PRC-01 AC-07, US-PRC-13 AC-02).

# **US-PRC-04 \- Chỉnh sửa bảng giá chưa được duyệt Nguồn: UC-PRC-02 (dòng cơ bản, A1.1-A1.3, A3, A4, A5) (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn chỉnh sửa bảng giá chưa được duyệt, để khắc phục sai sót hoặc cập nhật theo ý kiến người duyệt hay khách hàng trước khi trình lại.

Acceptance Criteria

* AC-01: Chỉ được sửa bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối.  
* AC-02: Bảng giá đang Chờ duyệt thì không được sửa. Nhân viên phải rút hồ sơ (US-PRC-06) hoặc chờ kết quả duyệt.  
* AC-03: Bảng giá Đã duyệt (kể cả chưa đến ngày áp dụng) hoặc Đang áp dụng thì không được sửa. Nhân viên phải tạo phiên bản mới (US-PRC-13).  
* AC-04: Bảng giá Bị thay thế, Hết hiệu lực hoặc Đã hủy thì không được sửa. Nếu cần giá cho giai đoạn tiếp theo, nhân viên lập bảng giá mới (US-PRC-01).  
* AC-05: Khi sửa bảng giá bị yêu cầu chỉnh sửa hoặc bị từ chối, nhân viên xem được lý do của người duyệt.  
* AC-06: Được phép sửa các nội dung sau: phạm vi áp dụng, thời gian hiệu lực, dòng giá (loại dịch vụ, khu vực thực hiện, đơn vị tính, đơn giá, thuế suất), thêm hoặc bớt dịch vụ, tài liệu căn cứ. Với phiên bản mới (US-PRC-13), không được sửa phạm vi áp dụng.  
* AC-07: Mỗi điều chỉnh bắt buộc có lý do. Nội dung trước và sau, người sửa và thời điểm sửa được lưu lại. Điều chỉnh không có lý do thì không được lưu.  
* AC-08: Điều chỉnh liên quan đến phạm vi áp dụng, dòng giá (đơn giá, thuế suất, đơn vị tính, khu vực thực hiện), dịch vụ hoặc thời gian hiệu lực phải được gửi lại và có xác nhận mới của khách hàng (US-PRC-02); xác nhận trước đó không còn giá trị. Điều chỉnh chỉ là lỗi trình bày hoặc bổ sung tài liệu căn cứ thì không cần xác nhận lại.  
* AC-09: Sau khi sửa, bảng giá được kiểm tra lại như khi lập mới: phạm vi rõ ràng, thời gian hợp lệ, không trùng thời gian với bảng giá Đã duyệt hoặc Đang áp dụng cùng đối tượng (trừ bảng giá sẽ được thay thế), và không trùng đối tượng với một bảng giá chưa được duyệt khác (US-PRC-01 AC-07).

# **US-PRC-05 \- Trình duyệt bảng giá Nguồn: UC-PRC-03 bước 1-2, A1 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn trình bảng giá đã được khách hàng xác nhận kèm căn cứ, để người có thẩm quyền xem xét và phê duyệt theo đúng trình tự.

Acceptance Criteria

* AC-01: Chỉ trình được bảng giá ở trạng thái Dự thảo, Yêu cầu chỉnh sửa hoặc Bị từ chối, đã được khách hàng xác nhận đồng ý.  
* AC-02: Trước khi trình, bảng giá phải đạt tất cả các điều kiện sau:  
  * phạm vi áp dụng rõ ràng (PRC-01);  
  * thời gian hiệu lực hợp lệ và nằm trong thời hạn hợp đồng (PRC-02);  
  * đủ các dịch vụ đã thống nhất;  
  * không trùng thời gian với bảng giá Đã duyệt hoặc Đang áp dụng cùng đối tượng, trừ bảng giá mà bảng này sẽ thay thế (PRC-03).  
  * với phiên bản mới: ngày bắt đầu vẫn thỏa các điều kiện của US-PRC-14 tại thời điểm trình.  
* AC-03: Nếu có bất kỳ điều kiện nào chưa đạt thì không trình được, và nhân viên được báo rõ điều kiện chưa đạt.  
* AC-04: Hồ sơ trình kèm căn cứ: xác nhận của khách hàng, phụ lục hợp đồng (nếu có).  
* AC-05: Từ lúc trình, bảng giá chuyển sang Chờ duyệt và không được sửa.  
* AC-06: Mỗi lần trình là một lượt duyệt riêng theo trình tự Trưởng phòng Kinh doanh → Ban Giám đốc. Lịch sử các lượt trước được giữ nguyên.  
* AC-07: Bấm trình nhiều lần cũng chỉ tạo một lượt duyệt (mục 5.5).  
* AC-08: Người được giao ở bước duyệt đầu tiên được thông báo có hồ sơ cần xử lý (mục 4.9).

# **US-PRC-06 \- Rút bảng giá đang chờ duyệt Nguồn: UC-PRC-03 A2.1, A2.2 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn rút bảng giá đang chờ duyệt khi phát hiện cần điều chỉnh, để sửa lại trước khi người duyệt xử lý.

Acceptance Criteria

* AC-01: Chỉ người đã trình mới được rút hồ sơ.  
* AC-02: Chỉ được rút khi Trưởng phòng Kinh doanh chưa xử lý bước duyệt đầu tiên.  
* AC-03: Khi Trưởng phòng Kinh doanh đã xử lý, không được rút hồ sơ.  
* AC-04: Rút hồ sơ bắt buộc ghi lý do.  
* AC-05: Sau khi rút, lượt duyệt kết thúc, bảng giá trở về Dự thảo và người duyệt được thông báo.  
* AC-06: Lần trình tiếp theo là một lượt duyệt mới.

# **US-PRC-07 \- Xem xét và phê duyệt bảng giá (Trưởng phòng Kinh doanh) Nguồn: UC-PRC-03 bước 3, A3.1-A3.3, A6 (sprint 2\)**

User Story  
 Là một Trưởng phòng Kinh doanh, tôi muốn xem xét bảng giá được giao cho tôi và phê duyệt, yêu cầu chỉnh sửa hoặc từ chối, để chỉ những bảng giá hợp lệ mới được trình Ban Giám đốc.

Acceptance Criteria

* AC-01: Chỉ người được giao ở bước hiện tại mới được xử lý. Người có cùng chức danh nhưng không được giao thì không được thao tác (APR-01).  
* AC-02: Người duyệt xem được đúng nội dung đã trình và đầy đủ tài liệu căn cứ.  
* AC-03: Với phiên bản mới, người duyệt xem được bảng giá gốc để đối chiếu.  
* AC-04: Phê duyệt phải kèm ý kiến (APR-03). Sau khi phê duyệt, hồ sơ chuyển sang bước của Ban Giám đốc và Ban Giám đốc được thông báo.  
* AC-05: Yêu cầu chỉnh sửa bắt buộc ghi lý do. Khi yêu cầu chỉnh sửa, lượt duyệt kết thúc, bảng giá chuyển sang Yêu cầu chỉnh sửa và người trình được thông báo.  
* AC-06: Từ chối bắt buộc ghi lý do; từ chối không có lý do thì không được ghi nhận. Khi từ chối, lượt duyệt kết thúc, bảng giá chuyển sang Bị từ chối và người trình được thông báo.  
* AC-07: Không được duyệt lại bước đã hoàn thành (APR-02).  
* AC-08: Mỗi ý kiến được lưu lại người thực hiện, thời điểm và nội dung.  
* AC-09: Nếu trong thời gian chờ duyệt đã có bảng giá khác cùng đối tượng được duyệt trùng thời gian (trừ bảng giá mà bảng này sẽ thay thế), người duyệt được cảnh báo và không được phê duyệt; bảng giá phải bị từ chối với lý do trùng thời gian.

# **US-PRC-08 \- Phê duyệt bảng giá (Ban Giám đốc) Nguồn: UC-PRC-03 bước 4, A3.1-A3.3, A4, A5, A6 (sprint 2\)**

User Story  
 Là thành viên Ban Giám đốc, tôi muốn phê duyệt bước cuối cùng của bảng giá, để bảng giá được gửi khách hàng và đưa vào áp dụng.

Acceptance Criteria

* AC-01: Ban Giám đốc chỉ xử lý được sau khi Trưởng phòng Kinh doanh đã phê duyệt. Không được bỏ qua bước (APR-02).  
* AC-02: Chỉ người được giao ở bước hiện tại mới được xử lý (APR-01).  
* AC-03: Người duyệt xem được nội dung bảng giá, tài liệu căn cứ và ý kiến của bước trước.  
* AC-04: Nếu trong thời gian chờ duyệt đã có bảng giá khác cùng đối tượng được duyệt trùng thời gian (trừ bảng giá mà bảng này sẽ thay thế), Ban Giám đốc được cảnh báo. Bảng giá này không được phê duyệt mà phải bị từ chối với lý do trùng thời gian. Với phiên bản mới, nếu ngày bắt đầu không còn thỏa US-PRC-14 (đã có bảng thanh toán cho kỳ từ ngày bắt đầu trở đi), Ban Giám đốc được cảnh báo và không được phê duyệt.  
* AC-05: Phê duyệt phải kèm ý kiến. Sau khi phê duyệt, bảng giá chuyển sang Đã duyệt và người trình được thông báo (APR-05).  
* AC-06: Nếu ngày bắt đầu đã đến khi bảng giá được duyệt, bảng giá vẫn ở trạng thái Đã duyệt. Nhân viên Kinh doanh phải gửi chính thức theo US-PRC-10; sau khi gửi thành công cho cả hai bên, bảng giá mới được đưa vào áp dụng ngay (US-PRC-11 AC-02).  
* AC-07: Yêu cầu chỉnh sửa hoặc từ chối bắt buộc ghi lý do; bảng giá chuyển sang Yêu cầu chỉnh sửa hoặc Bị từ chối tương ứng.  
* AC-08: Nếu hai người cùng thao tác trên một bước duyệt, chỉ một kết quả được ghi nhận (mục 5.5).

# **US-PRC-09 \- Theo dõi tiến độ duyệt bảng giá Nguồn: UC-PRC-03 (mục tiêu truy vết), đề bài mục 4.7 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn theo dõi bảng giá mình đã trình đang ở bước nào và ai đang xử lý, để chủ động nhắc người duyệt và báo tiến độ cho khách hàng.

Acceptance Criteria

* AC-01: Nhân viên xem được người đang xử lý, các bước đã hoàn thành và các bước còn lại (mục 4.7).  
* AC-02: Với mỗi bước, nhân viên xem được người xử lý, thời điểm, kết quả và ý kiến.  
* AC-03: Nhân viên xem được lịch sử các lượt duyệt trước, kể cả lượt bị yêu cầu chỉnh sửa, bị từ chối hoặc bị rút.  
* AC-04: Nhân viên được thông báo khi bảng giá được duyệt, bị yêu cầu chỉnh sửa hoặc bị từ chối (mục 4.9).

# **US-PRC-10 \- Gửi bảng giá đã duyệt cho khách hàng và Phòng Kế toán (sprint 2\)**

*Nguồn: UC-PRC-04 bước 1-3, A2.*

User Story

Là một Nhân viên Kinh doanh, tôi muốn gửi chính thức bảng giá đã duyệt cho khách hàng qua email và Phòng Kế toán, đồng thời lưu kết quả gửi cho từng bên, để hai bên được thông báo về mức giá và ngày bắt đầu áp dụng trước khi bảng giá được đưa vào áp dụng.

Acceptance Criteria

* AC-01: Chỉ được gửi chính thức bảng giá ở trạng thái Đã duyệt. Nội dung gửi phải là nội dung đã được phê duyệt.  
* AC-02: Thông báo gửi khách hàng nêu rõ ngày bắt đầu áp dụng qua email. Nếu bảng giá thay thế một bảng giá cũ, thông báo nêu rõ bảng giá cũ thôi áp dụng từ ngày đó.  
* AC-03: Phòng Kế toán được gửi bảng giá đã duyệt và thông báo ngày bắt đầu áp dụng.  
* AC-04: Hệ thống lưu nhật ký gửi riêng cho khách hàng và Phòng Kế toán, gồm bảng giá/phiên bản, người gửi, bên nhận, thời điểm, hình thức và kết quả gửi.  
* AC-05: Chỉ khi có đủ nhật ký gửi thành công đúng bảng giá/phiên bản cho cả khách hàng và Phòng Kế toán thì mới hoàn tất điều kiện gửi để thực hiện US-PRC-11.  
* AC-06: Không yêu cầu khách hàng hoặc Phòng Kế toán xác nhận đã nhận. Việc gửi hoàn tất căn cứ vào kết quả gửi thành công được hệ thống ghi nhận.  
* AC-07: Nếu gửi thất bại hoặc chưa lưu được nhật ký gửi thành công cho một bên, chưa hoàn tất điều kiện gửi. Bảng giá giữ trạng thái Đã duyệt và chưa được chuyển sang Đang áp dụng.  
* AC-08: Nếu mới gửi thành công cho một bên, nhân viên tiếp tục hoàn tất việc gửi cho bên còn thiếu. Nhật ký gửi thành công của bên còn lại được giữ nguyên.  
* AC-09: Sau khi hoàn tất điều kiện gửi, bảng giá được đưa vào áp dụng theo US-PRC-11. Nếu chưa đến ngày bắt đầu, bảng giá tiếp tục ở trạng thái Đã duyệt để chờ đến ngày bắt đầu**.**

# **US-PRC-11 \- Đưa bảng giá vào áp dụng theo ngày hiệu lực (sprint 2\)**

*Nguồn: UC-PRC-04 bước 4, A4.1-A4.4; UC-PRC-03 A5.*

User Story

Là một Nhân viên Kinh doanh, tôi muốn bảng giá đã duyệt được đưa vào áp dụng sau khi đã gửi thành công cho khách hàng và Phòng Kế toán, đồng thời đã đến ngày bắt đầu, để các bên được thông báo trước khi áp dụng và tại mỗi thời điểm, cùng đối tượng chỉ áp dụng một mức giá.

Acceptance Criteria

* AC-01: Đến ngày bắt đầu, bảng giá chỉ chuyển từ Đã duyệt sang Đang áp dụng (Effective) khi hệ thống đã lưu đủ nhật ký gửi thành công đúng bảng giá/phiên bản cho cả khách hàng và Phòng Kế toán theo US-PRC-10.  
* AC-02: Nếu bảng giá được duyệt khi ngày bắt đầu đã đến, Nhân viên Kinh doanh phải hoàn tất việc gửi theo US-PRC-10 trước. Khi có đủ nhật ký gửi thành công cho cả hai bên và chưa qua ngày kết thúc, hệ thống kiểm tra các điều kiện còn lại để đưa bảng giá vào áp dụng ngay.  
* AC-03: Khi phiên bản mới có hiệu lực, bảng giá cũ chuyển sang Bị thay thế (Superseded) và chỉ áp dụng đến ngày liền trước ngày bắt đầu của phiên bản mới (PRC-04). Sản lượng phát sinh trước ngày bắt đầu của phiên bản mới vẫn tính theo bảng giá cũ.  
* AC-04: Nếu bảng giá cũ đã duyệt có cùng ngày bắt đầu với phiên bản mới, phiên bản mới được áp dụng. Bảng giá cũ bị thay thế ngay từ ngày đó và không dùng để tính phí cho kỳ nào.  
* AC-05: Nếu ngày kết thúc cũng đã qua, bảng giá chuyển ngay sang Hết hiệu lực, không chuyển sang Đang áp dụng, nhưng vẫn được dùng cho sản lượng phát sinh trong thời gian hiệu lực.  
* AC-06: Tại mọi thời điểm, không có hai bảng giá Đang áp dụng cho cùng đối tượng (PRC-03).  
* AC-07: Khách hàng và Phòng Kế toán được thông báo khi bảng giá có hiệu lực hoặc bị thay thế.  
* AC-08: Nếu đã đến ngày bắt đầu nhưng còn thiếu nhật ký gửi thành công cho khách hàng hoặc Phòng Kế toán, bảng giá giữ trạng thái Đã duyệt. Hệ thống cảnh báo Nhân viên Kinh doanh hoàn tất việc gửi cho bên còn thiếu. Thời điểm ghi nhật ký gửi không tự thay đổi ngày bắt đầu và ngày kết thúc đã được duyệt.  
* AC-09: Không yêu cầu khách hàng hoặc Phòng Kế toán xác nhận đã nhận để đưa bảng giá vào áp dụng. Điều kiện hoàn tất việc gửi được xác định bằng nhật ký gửi thành công đúng bảng giá/phiên bản cho cả hai bên theo US-PRC-10.  
* AC-10: Nếu bảng giá được đưa vào áp dụng sau ngày bắt đầu (do gửi muộn) và đã có bảng thanh toán lập theo bảng giá cũ cho sản lượng từ ngày bắt đầu trở đi, các bảng thanh toán đó giữ nguyên đơn giá đã lưu (PAY-03); hệ thống cảnh báo và Phòng Kế toán xử lý phần chênh lệch (UC-PAY-06).

# **US-PRC-12 \- Áp dụng đơn giá khi lập bảng thanh toán Nguồn: UC-PRC-04 bước 5, A4.2; UC-PRC-06 bước 6 (sprint 3\)**

User Story  
 Là một nhân viên Kế toán, tôi muốn xác định đúng bảng giá và đơn giá áp dụng cho từng sản lượng theo ngày phát sinh, để tính phí chính xác khi lập bảng thanh toán.

Acceptance Criteria

* AC-01: Với mỗi sản lượng, đơn giá lấy từ bảng giá cùng đối tượng đã có hiệu lực (Đang áp dụng, Bị thay thế hoặc Hết hiệu lực), có thời gian áp dụng thực tế chứa ngày phát sinh sản lượng. Không dùng bảng giá Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa, Bị từ chối, Đã hủy, hoặc Đã duyệt nhưng chưa được đưa vào áp dụng.  
* AC-02: Nếu trong một kỳ tính phí có phiên bản mới có hiệu lực, sản lượng được tính theo hai mức giá chia theo ngày hiệu lực.  
* AC-03: Bảng giá Bị thay thế hoặc Hết hiệu lực vẫn được dùng cho sản lượng phát sinh trong thời gian áp dụng thực tế của nó. Với bảng giá Bị thay thế, thời gian áp dụng thực tế kết thúc vào ngày liền trước ngày bắt đầu của phiên bản mới (PRC-04); bảng giá bị thay thế ngay từ ngày bắt đầu (US-PRC-11 AC-04) không được dùng cho kỳ nào.  
* AC-04: Với sản lượng không có bảng giá phù hợp, Kế toán không lập bảng thanh toán cho phần đó và báo cho Phòng Kinh doanh (PAY-01).  
* AC-05: Bảng thanh toán lưu đơn giá tại thời điểm tính phí, để không bị thay đổi khi có bảng giá phiên bản mới (PAY-03).  
* AC-06: Bảng giá đã dùng để lập bảng thanh toán không được sửa trực tiếp. Muốn thay đổi giá phải tạo phiên bản mới (PRC-05).

# **US-PRC-13 \- Tạo phiên bản mới bảng giá Nguồn: UC-PRC-05 bước 1, 6-8, A1.1, A1.2, A2, A7, A8.1, A8.2; UC-PRC-02 A1.2 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn thay đổi giá của bảng giá đã duyệt hoặc đang áp dụng bằng một phiên bản mới, để không sửa bảng giá cũ và các bảng thanh toán đã lập vẫn đối chiếu đúng đơn giá.

Acceptance Criteria

* AC-01: Chỉ tạo phiên bản mới từ bảng giá gốc ở trạng thái Đã duyệt hoặc Đang áp dụng.  
* AC-02: Mỗi bảng giá gốc chỉ có tối đa một phiên bản điều chỉnh đang được xử lý (chưa được duyệt). Nếu đã có, nhân viên tiếp tục với phiên bản đó.  
* AC-03: Nếu bảng giá được chọn đã Bị thay thế hoặc Hết hiệu lực, nhân viên chọn bảng giá mới nhất đang áp dụng hoặc đã duyệt cùng phạm vi, hoặc lập bảng giá mới (US-PRC-01).  
* AC-04: Phiên bản mới giữ nguyên phạm vi áp dụng. Nếu thay đổi phạm vi thì phải lập bảng giá mới (US-PRC-01), với thời gian hiệu lực không trùng với bảng giá gốc ở các dịch vụ trùng (US-PRC-01 AC-08).  
* AC-05: Phiên bản mới được tạo từ nội dung bảng giá gốc, ở trạng thái Dự thảo, và ghi rõ:  
  * lý do điều chỉnh;  
  * tham chiếu đến bảng giá gốc và số phiên bản;  
  * phụ lục hợp đồng (nếu có).  
* AC-06: Bảng giá gốc giữ nguyên nội dung và tiếp tục áp dụng cho đến khi phiên bản mới có hiệu lực.  
* AC-07: Phiên bản mới phải được khách hàng xác nhận đồng ý (US-PRC-02) trước khi trình duyệt. Nếu hai bên không thống nhất, nhân viên hủy phiên bản mới (US-PRC-03) và bảng giá gốc tiếp tục áp dụng.  
* AC-08: Phiên bản mới được trình duyệt như bảng giá mới (US-PRC-05 → US-PRC-08) và có hiệu lực theo US-PRC-11.  
* AC-09: Nếu phiên bản mới bị từ chối và không được trình lại, nhân viên hủy phiên bản mới (US-PRC-03) để đóng hồ sơ; bảng giá gốc tiếp tục áp dụng.  
* AC-10: Nếu bảng giá gốc đến ngày kết thúc trong lúc phiên bản mới còn chờ duyệt, bảng giá gốc hết hiệu lực theo ngày (US-PRC-16). Phiên bản mới vẫn được xử lý tiếp; khi có hiệu lực, bảng giá gốc giữ trạng thái Hết hiệu lực và chỉ áp dụng đến ngày liền trước ngày bắt đầu của phiên bản mới (PRC-04).  
* AC-11: Khi phụ lục hợp đồng thay đổi đơn giá hoặc bổ sung dịch vụ có hiệu lực (mục 4.3), Phòng Kinh doanh được nhắc tạo phiên bản mới cho bảng giá liên quan.  
* AC-12: Ngày kết thúc của phiên bản mới mặc định bằng ngày kết thúc của bảng giá gốc; nếu thay đổi thì phải nằm trong thời hạn hợp đồng.

# **US-PRC-14 \- Xác định ngày bắt đầu của phiên bản mới Nguồn: UC-PRC-05 bước 2-5, A5 (sprint 2\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn xác định ngày bắt đầu của phiên bản mới dựa trên các kỳ đã lập bảng thanh toán, để giá mới không làm thay đổi những kỳ đã tính phí.

Acceptance Criteria

* AC-01: Nhân viên xem được kỳ tính phí gần nhất đã lập bảng thanh toán theo bảng giá gốc. Bảng thanh toán bị từ chối hoặc đã hủy không được tính.  
* AC-02: Ngày bắt đầu của phiên bản mới phải thỏa tất cả các điều kiện sau:  
  * không sớm hơn ngày bắt đầu của bảng giá gốc;  
  * sau kỳ tính phí đã lập bảng thanh toán;  
  * không sớm hơn ngày hiệu lực của phụ lục hợp đồng (nếu có);  
  * nằm trong thời hạn hợp đồng.  
* AC-03: Nếu có bất kỳ điều kiện nào chưa đạt thì không lưu được.  
* AC-04: Nếu khách hàng muốn áp dụng giá mới cho kỳ đã tính phí, ngày bắt đầu không được lùi về kỳ đó. Đề nghị này được ghi nhận và chuyển cho Phòng Kế toán xử lý phần chênh lệch trên bảng thanh toán (UC-PAY-06).  
* AC-05: Các điều kiện tại AC-02 được kiểm tra lại khi trình duyệt (US-PRC-05) và khi Ban Giám đốc phê duyệt (US-PRC-08), vì trong thời gian chờ, Phòng Kế toán có thể đã lập thêm bảng thanh toán theo bảng giá gốc.

# **US-PRC-15 \- Nhắc và xử lý bảng giá sắp hết hạn Nguồn: UC-PRC-06 bước 1-4, A1.1, A1.2, A3, A4; đề bài mục 4.9 (sprint 3\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn được nhắc về các bảng giá sắp hết hạn trong N ngày, để chủ động làm việc với khách hàng về giá cho giai đoạn tiếp theo, tránh có kỳ không có giá để tính phí.

Acceptance Criteria

* AC-01: Số ngày N do công ty cấu hình.  
* AC-02: Khi một bảng giá Đang áp dụng còn N ngày đến ngày kết thúc, Phòng Kinh doanh được thông báo (mục 4.9).  
* AC-03: Nhân viên xem được danh sách bảng giá sắp hết hạn, gồm khách hàng, hợp đồng, phạm vi, ngày kết thúc, và cho biết đã có bảng giá kế tiếp hay chưa.  
* AC-04: Bảng giá đã bị thay thế trước ngày kết thúc thì không bị nhắc.  
* AC-05: Bảng giá đã có bảng giá kế tiếp được duyệt với ngày bắt đầu nối tiếp thì được đánh dấu là không cần xử lý.  
* AC-06: Nhân viên ghi nhận phản hồi của khách hàng: tiếp tục hay không tiếp tục sử dụng dịch vụ.  
* AC-07: Nếu khách hàng tiếp tục, nhân viên lập bảng giá cho giai đoạn tiếp theo (US-PRC-01). Ngày bắt đầu được gợi ý nối tiếp ngày kết thúc của bảng giá hiện tại. Nếu hợp đồng cũng hết hạn, phải gia hạn hợp đồng trước.  
* AC-08: Nếu khách hàng không tiếp tục, nhân viên ghi nhận và không lập bảng giá kế tiếp.

# **US-PRC-16 \- Kết thúc hiệu lực bảng giá Nguồn: UC-PRC-06 bước 5-6, A3, A5, A6; UC-PRC-05 A8.2; UC-CTR-09 (sprint 3\)**

User Story  
 Là một Nhân viên Kinh doanh, tôi muốn bảng giá ngừng áp dụng đúng ngày kết thúc và các bên liên quan được thông báo, để Phòng Kế toán tính phí đúng giá cho từng giai đoạn.

Acceptance Criteria

* AC-01: Qua ngày kết thúc, bảng giá Đang áp dụng chuyển sang Hết hiệu lực (Expired). Bảng giá Đã duyệt nhưng chưa gửi thành công cho cả khách hàng và Phòng Kế toán giữ trạng thái Đã duyệt và Nhân viên Kinh doanh được cảnh báo; khi hoàn tất gửi thì xử lý theo US-PRC-11 AC-05.  
* AC-02: Khách hàng và Phòng Kế toán được thông báo khi bảng giá hết hiệu lực.  
* AC-03: Nếu khách hàng không tiếp tục sử dụng dịch vụ, Phòng Kế toán được báo ngừng tính phí theo bảng giá này sau ngày kết thúc.  
* AC-04: Nếu hợp đồng còn hiệu lực mà chưa có bảng giá kế tiếp:  
  * Phòng Kinh doanh và Phòng Kế toán được cảnh báo;  
  * Kế toán chưa lập bảng thanh toán cho phần sản lượng chưa có giá cho đến khi có bảng giá mới (PAY-01).  
* AC-05: Khi hợp đồng bị hủy ngang hoặc chấm dứt (UC-CTR-09), bảng giá Đã duyệt hoặc Đang áp dụng gắn với hợp đồng hết hiệu lực từ ngày hủy hoặc chấm dứt, dù chưa đến ngày kết thúc. Bảng giá chưa được duyệt của hợp đồng được hủy (US-PRC-03), kể cả bảng giá đang Chờ duyệt: lượt duyệt kết thúc, bảng giá chuyển sang Đã hủy với lý do hợp đồng đã hủy hoặc chấm dứt, người duyệt đang được giao được thông báo.  
* AC-06: Bảng giá Hết hiệu lực không được sửa và không được tạo phiên bản mới từ nó.  
* AC-07: Bảng giá Hết hiệu lực vẫn được tra cứu và dùng tính phí cho sản lượng phát sinh trong thời gian hiệu lực.

# **US-PRC-17 \- Tra cứu bảng giá và lịch sử phiên bản Nguồn: UC-PRC-08; đề bài mục 4.1, 4.4, 4.10 (sprint 3\)**

User Story  
 Là nhân viên Kinh doanh, nhân viên Kế toán hoặc thành viên Ban Giám đốc, tôi muốn tra cứu bảng giá theo khách hàng, hợp đồng, dịch vụ và xem lịch sử phiên bản cũng như lịch sử thay đổi, để đối chiếu đúng đơn giá đã áp dụng tại bất kỳ thời điểm nào.

Acceptance Criteria

* AC-01: Tra cứu được bảng giá theo khách hàng, hợp đồng, nhóm dịch vụ, loại dịch vụ, trạng thái và thời gian hiệu lực (mục 4.1, 4.4).  
* AC-02: Xem được chuỗi phiên bản của một bảng giá, từ bảng giá gốc đến các phiên bản sau, gồm thời gian hiệu lực và trạng thái của từng phiên bản.  
* AC-03: Tra cứu được đơn giá áp dụng cho một dịch vụ tại một ngày cụ thể. Nếu không có bảng giá áp dụng tại ngày đó, hệ thống báo rõ để Phòng Kinh doanh lập bảng giá (UC-PRC-08 A2).  
* AC-04: Xem được lịch sử xử lý, gồm người thực hiện, thời điểm, hành động, trạng thái trước và sau, ghi chú (mục 4.10).  
* AC-05: Lịch sử được giữ nguyên kể cả khi bảng giá đã Bị thay thế, Hết hiệu lực hoặc Đã hủy, và không ai được sửa hoặc xóa lịch sử.  
* AC-06: Xem được các bảng thanh toán đã lập theo bảng giá đó.

