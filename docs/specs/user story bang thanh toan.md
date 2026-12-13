**USER STORY \- QUẢN LÝ BẢNG THANH TOÁN (toàn bộ ở sprint 3\)**

# **US-PAY-01 \- Lập bảng thanh toán**

Nguồn: UC-PAY-01 bước 1-4, A1, A1.1, A2.1, A2.2, A3  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn lập bảng thanh toán cho một khách hàng trong một kỳ tính phí từ hợp đồng, bảng giá và sản lượng đã khóa, để tính đúng phí dịch vụ phải thu của kỳ đó.  
**Acceptance Criteria**  
\-        AC-01: Chỉ lập bảng khi hợp đồng của khách hàng ở trạng thái Có hiệu lực (Hoạt động) trong kỳ và có bảng giá Có hiệu lực (Effective) áp dụng cho hợp đồng trong kỳ (PAY-01). Nếu không, không lập bảng và báo Phòng Kinh doanh bổ sung.  
\-        AC-02: Chỉ lập bảng khi sản lượng của kỳ đã được Phòng Khai thác xác nhận và khóa kỳ (PAY-02). Nếu chưa khóa, đề nghị Phòng Khai thác hoàn tất xác nhận và khóa kỳ trước.  
\-        AC-03: Mỗi hợp đồng và kỳ tính phí chỉ có một bảng thanh toán đang xử lý. Nếu đã có, nhân viên tiếp tục xử lý bảng đó thay vì lập mới.  
\-        AC-04: Mỗi dòng của bảng thanh toán gồm:  
\-        dịch vụ;  
\-        sản lượng tính phí;  
\-        đơn giá;  
\-        thành tiền \= sản lượng tính phí × đơn giá.  
\-        AC-05: Bảng có tiền thuế và tổng tiền (cộng thuế).  
\-        AC-06: Đơn giá áp dụng được ghi trên bảng tại thời điểm tính phí; bảng giá có phiên bản mới không làm thay đổi số liệu của bảng đã lập (PAY-03).  
\-        AC-07: Chỉ xác nhận kết quả tính tiền khi bảng đủ các dòng dịch vụ bắt buộc và tổng tiền không âm (PAY-04). Nếu không, nhân viên bổ sung hoặc sửa dòng dịch vụ và phí được tính lại.  
\-        AC-08: Khi xác nhận kết quả tính tiền, bảng chuyển sang trạng thái Đã tính tiền (Calculated) và sẵn sàng để đối soát.  
\-        AC-09: Bảng điều chỉnh lập từ yêu cầu chỉnh sửa (US-PAY-10) được ghi tham chiếu đến bảng gốc.  
   
**US-PAY-02 \- Xác nhận sản lượng khi đối soát**  
Nguồn: UC-PAY-02 bước 1-2, A2  
**User Story**  
Là một Nhân viên Phòng Khai thác, tôi muốn đối chiếu sản lượng tính phí trên bảng thanh toán với dữ liệu vận hành thực tế, để khách hàng chỉ bị tính phí theo đúng sản lượng đã thực hiện.  
**Acceptance Criteria**  
\-        AC-01: Phòng Khai thác nhận từ Phòng Kế toán danh sách dòng dịch vụ và sản lượng tính phí của bảng thanh toán ở trạng thái Đã tính tiền.  
\-        AC-02: Sản lượng tính phí của từng dòng dịch vụ được đối chiếu với dữ liệu vận hành thực tế của kỳ.  
\-        AC-03: Nếu sản lượng khớp, nhân viên xác nhận sản lượng tính phí.  
\-        AC-04: Nếu sản lượng sai lệch, nhân viên ghi chú sai lệch; bảng thanh toán được chuyển sang chỉnh sửa (US-PAY-14).  
   
**US-PAY-03 \- Đối soát đơn giá và số liệu với khách hàng**  
Nguồn: UC-PAY-02 bước 3-6, A3, A5  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn đối chiếu đơn giá và lấy xác nhận số liệu của khách hàng, để chỉ trình duyệt bảng thanh toán đã được các bên thống nhất.  
**Acceptance Criteria**  
\-        AC-01: Chỉ đối soát bảng thanh toán ở trạng thái Đã tính tiền và sau khi Phòng Khai thác đã xác nhận sản lượng (US-PAY-02).  
\-        AC-02: Đơn giá trên bảng phải khớp với bảng giá có hiệu lực của kỳ. Nếu không khớp, bảng được chuyển sang chỉnh sửa (US-PAY-14).  
\-        AC-03: Số liệu bảng thanh toán được gửi cho khách hàng để đối chiếu, và xác nhận của khách hàng được ghi nhận.  
\-        AC-04: Nếu khách hàng chưa đồng ý số liệu, nhân viên ghi nhận chênh lệch và chuyển bảng sang chỉnh sửa (US-PAY-14).  
\-        AC-05: Chỉ hoàn tất đối soát khi đủ ba điều kiện: sản lượng đã được Phòng Khai thác xác nhận, đơn giá khớp và khách hàng đồng ý số liệu.  
\-        AC-06: Khi hoàn tất, người đối soát, thời điểm và ghi chú được ghi lại; bảng chuyển sang trạng thái Đã đối soát (Reconciled).  
 

# **US-PAY-04 \- Trình duyệt bảng thanh toán**

Nguồn: UC-PAY-03 bước 1–2, A3.6 · [SYS-PAY-04](payments/SYS-PAY-04.md) · #795, #798

**User Story**

Là Nhân viên Kế toán (NVKT) hoặc Kế toán trưởng (KTT), tôi muốn biết tuyến duyệt trước khi trình bảng do mình lập để hồ sơ đến đúng người.

**Acceptance Criteria**

- **AC-01** Chỉ người lập còn quyền trình được trình bảng Đã đối soát, đủ dòng dịch vụ bắt buộc, đủ đơn giá và tổng tiền không âm (PAY-04).
- **AC-02** Mỗi lần trình hợp lệ chỉ tạo một lượt, kể cả khi gửi đồng thời. Lưu bản đã trình và tuyến duyệt, chuyển bảng sang Trình duyệt (Submitted).
- **AC-03** Hộp thoại hiển thị đúng tuyến theo vai trò lưu khi lập. Bảng NVKT lập hoặc bảng cũ thiếu vai trò có hai bước, báo KTT phân công Duyệt kế toán trước, sau đó hệ thống tự giao Giám đốc phê duyệt. Bảng KTT lập chỉ có một bước, giao và báo thẳng Giám đốc.
- **AC-04** Khóa chỉnh sửa trực tiếp khi chờ duyệt. Nếu có sai sót, báo người đang duyệt để yêu cầu sửa. Nếu bảng không còn cần, lập đề nghị hủy (US-PAY-12).
- **AC-05** Thiếu KTT có thể phân công ở tuyến hai bước hoặc Giám đốc đủ điều kiện ở tuyến một bước thì không tạo lượt và giữ nguyên trạng thái.
- **AC-06** Đổi vai trò hoặc cấu hình không thay đổi lượt đang chạy. Trình lại sau trả sửa sử dụng vai trò lưu khi lập, không dùng vai trò mới để rút ngắn tuyến.

# **US-PAY-05 \- Duyệt bảng thanh toán**

Nguồn: UC-PAY-03 bước 3–4, A3.1–A3.5 · [SYS-PAY-05](payments/SYS-PAY-05.md) · #798, #785

**User Story**

Là người được giao bước duyệt hiện tại, tôi muốn kiểm tra bản đã trình để duyệt, yêu cầu chỉnh sửa hoặc từ chối trong phạm vi trách nhiệm của mình.

**Acceptance Criteria**

- **AC-01** Chỉ người được giao bước hiện tại, đúng vai trò theo loại bước mới được quyết định. Người lập và người trình không được duyệt, kể cả khi được giao nhầm (APR-01).
- **AC-02** Không bỏ qua hoặc duyệt lại bước đã hoàn thành (APR-02). Giám đốc có thể được giao ngay bước đầu nếu đó là bước Phê duyệt.
- **AC-03** Mỗi lần duyệt có nhận xét. Duyệt xong bước kế toán, hệ thống tự giao bước Phê duyệt cho Giám đốc và thông báo ngay. Bảng vẫn ở Trình duyệt.
- **AC-04** Trả sửa hoặc từ chối phải có lý do. Thiếu lý do thì giữ nguyên bước (APR-03).
- **AC-05** Trả sửa kết thúc lượt, chuyển bảng về Revision và báo đúng người lập để xử lý (US-PAY-14). Trình lại sau khi sửa và đối soát tạo lượt mới theo cùng loại tuyến, không dùng lại kết quả cũ.
- **AC-06** Từ chối kết thúc lượt ở Rejected, không được trình lại (APR-04). Nếu vẫn cần thu phí thì lập bảng mới (US-PAY-01).
- **AC-07** Hai yêu cầu xử lý đồng thời chỉ ghi một quyết định. Yêu cầu sau nhận thông báo bước đã xử lý.

**US-PAY-06 \- Hoàn tất phê duyệt**

Nguồn: UC-PAY-03 bước 5–6 · [SYS-PAY-05](payments/SYS-PAY-05.md) · #798, #787

**User Story**

Là Giám đốc, tôi muốn phê duyệt bước cuối để bảng đủ điều kiện gửi ký và từng quyết định có thể được truy vết.

**Acceptance Criteria**

- **AC-01** Hoàn tất khi Giám đốc duyệt và mọi bước trong tuyến của lượt này đã được duyệt. Với bảng KTT lập, Phê duyệt là bước duy nhất.
- **AC-02** Chuyển bảng sang Đã duyệt (Approved) và khóa chỉnh sửa trực tiếp. Duyệt kế toán riêng lẻ không làm bảng thành Approved.
- **AC-03** Lưu người duyệt, loại bước, thời điểm, kết quả, ý kiến và phiên bản theo từng lượt. Không tạo bước kế toán giả cho tuyến một bước.
- **AC-04** Hệ thống báo người lập để thông báo kết quả cho khách hàng và gửi ký (US-PAY-07). Chính Giám đốc đã duyệt ký đại diện công ty trước khách hàng. Hệ thống điền sẵn người ký, lưu duyệt và ký thành hai hành động có thời điểm riêng.

**US-PAY-07 \- Gửi ký điện tử và theo dõi phiên ký**  
Nguồn: UC-PAY-04 bước 1, 3-4, A1, A3, A4.1, A4.2  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn gửi bảng thanh toán đã duyệt sang nhà cung cấp dịch vụ ký điện tử và theo dõi phiên ký, để bảng được ký bởi đại diện công ty và khách hàng.  
**Acceptance Criteria**  
\-        AC-01: Chỉ gửi ký khi bảng ở trạng thái Đã duyệt (PAY-06) và đã có thông tin người ký của công ty và người đại diện của khách hàng.  
\-        AC-02: Bảng được gửi kèm danh sách người ký; bảng chuyển sang trạng thái Đang ký (Signing).  
\-        AC-03: Nếu dịch vụ ký điện tử tạm thời không nhận được yêu cầu, bảng vẫn ở trạng thái Đã duyệt, số liệu đã duyệt giữ nguyên và nhân viên gửi lại sau (APR-07).  
\-        AC-04: Tình trạng phiên ký được theo dõi riêng, tách khỏi tình trạng phê duyệt, cho đến khi đại diện khách hàng hoàn tất ký (PAY-07).  
\-        AC-05: Khi nhận kết quả ký thành công, phiên ký hoàn tất và bảng chuyển sang trạng thái Ký hoàn tất (Signed).  
\-        AC-06: Nếu ký thất bại hoặc phiên ký bị hủy, nhân viên ghi nhận kết quả kèm lý do; bảng bị trả về để chỉnh sửa (Revision) và giữ nguyên số liệu đã duyệt (PAY-07).  
\-        AC-07: Nếu cùng một kết quả ký được nhận nhiều lần, chỉ lần đầu được ghi nhận.  
\-        AC-08: Nếu phát hiện sai sót khi bảng đã duyệt hoặc đang ký, nhân viên lập yêu cầu chỉnh sửa (US-PAY-10); nếu bảng không còn cần thì hủy bảng (US-PAY-12).  
   
**US-PAY-08 \- Ký bảng thanh toán**  
Nguồn: UC-PAY-04 bước 2  
**User Story**  
Là một thành viên Ban Giám đốc, tôi muốn ký bảng thanh toán đã duyệt trên dịch vụ ký điện tử, để bảng có chữ ký của đại diện công ty.  
**Acceptance Criteria**  
\-        AC-01: Chỉ ký bảng đang trong phiên ký (Đang ký), tức là đã được duyệt và đã được Phòng Kế toán gửi ký.  
\-        AC-02: Ban Giám đốc ký trên dịch vụ ký điện tử theo danh sách người ký đã gửi.  
\-        AC-03: Chữ ký của Ban Giám đốc được ghi nhận vào phiên ký; phiên ký tiếp tục chờ đại diện khách hàng ký.  
   
**US-PAY-09 \- Phát hành bảng thanh toán**

Nguồn: UC-PAY-05 bước 1–4, A2, A2.1, A4 · [SYS-PAY-09](payments/SYS-PAY-09.md) · #801

**User Story**

Là Nhân viên Kế toán hoặc Kế toán trưởng, tôi muốn phát hành bảng do mình lập sau khi ký đủ để gửi chứng từ chính thức cho khách hàng.

**Acceptance Criteria**

- **AC-01** Chỉ người lập còn quyền phát hành được phát hành bảng Ký hoàn tất (Signed). Kiểm tra lại khi xác nhận. KTT xem được bảng của nhân viên nhưng không được phát hành thay.
- **AC-02** Người lập kiểm tra nội dung khớp bản đã duyệt và chữ ký hợp lệ của Giám đốc đã duyệt cùng đại diện khách hàng, theo đúng thứ tự ký.
- **AC-03** Thiếu chữ ký, chữ ký không hợp lệ hoặc sai nội dung thì chặn phát hành và hướng dẫn xử lý theo SYS-PAY-09, E5.
- **AC-04** Nếu phát hiện sai sót trước khi phát hành, người lập yêu cầu chỉnh sửa (US-PAY-10) hoặc đề nghị hủy khi bảng không còn cần (US-PAY-12). Không phát hành khi các yêu cầu này đang chờ duyệt.
- **AC-05** Khi phát hành, bảng chuyển sang Phát hành (Issued). Nếu giao tài liệu thất bại, giữ Issued và chỉ người lập có quyền phát hành mới được yêu cầu gửi lại bản đã phát hành.
- **AC-06** Sau khi phát hành, khóa chỉnh sửa trực tiếp. Sai lệch phát hiện sau đó phải xử lý bằng hồ sơ điều chỉnh (PAY-05, US-PAY-10).

# **US-PAY-10 \- Lập yêu cầu chỉnh sửa**

Nguồn: UC-PAY-06 bước 1, 3-5, A3.1, A3.2  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn lập yêu cầu chỉnh sửa cho bảng thanh toán đã duyệt có sai sót, để sửa sai bằng một bảng điều chỉnh mà vẫn giữ nguyên bảng gốc để truy vết.  
**Acceptance Criteria**  
\-        AC-01: Chỉ áp dụng cho bảng ở trạng thái Đã duyệt, Đang ký, Ký hoàn tất hoặc Phát hành. Bảng chưa được duyệt thì chỉnh sửa trực tiếp (US-PAY-14).  
\-        AC-02: Yêu cầu chỉnh sửa ghi nhận sai sót, nguồn phát hiện (khách hàng phản hồi hoặc Phòng Kế toán tự phát hiện) và lý do điều chỉnh.  
\-        AC-03: Yêu cầu chỉ được xử lý sau khi Ban Giám đốc duyệt (US-PAY-11).  
\-        AC-04: Sau khi được duyệt: bảng gốc đã phát hành giữ nguyên; bảng gốc chưa phát hành (Đã duyệt, Đang ký, Ký hoàn tất) bị hủy với lý do "thay thế bằng bảng điều chỉnh".  
\-        AC-05: Nếu bảng gốc đang ký, nhân viên đề nghị nhà cung cấp dịch vụ ký điện tử hủy phiên ký trước khi hủy bảng gốc. Nếu dịch vụ tạm thời không xử lý được, bảng gốc vẫn đang ký và nhân viên đề nghị lại sau (APR-07).  
\-        AC-06: Nhân viên lập bảng thanh toán điều chỉnh mới, tham chiếu bảng gốc, và lập số liệu như khi lập bảng (US-PAY-01). Số liệu và lịch sử của bảng gốc được giữ nguyên.  
\-        AC-07: Khi bảng điều chỉnh được phát hành, bảng gốc đã phát hành được ghi chú là đã được điều chỉnh.  
   
**US-PAY-11 \- Duyệt yêu cầu chỉnh sửa**  
Nguồn: UC-PAY-06 bước 2, A2  
**User Story**  
Là một thành viên Ban Giám đốc, tôi muốn xem xét và duyệt yêu cầu chỉnh sửa bảng thanh toán đã duyệt, để việc thay thế hoặc điều chỉnh bảng gốc luôn có sự đồng ý của Ban Giám đốc.  
**Acceptance Criteria**  
\-        AC-01: Ban Giám đốc xem được sai sót, nguồn phát hiện và lý do điều chỉnh của yêu cầu.  
\-        AC-02: Nếu duyệt, Phòng Kế toán xử lý bảng gốc và lập bảng điều chỉnh (US-PAY-10).  
\-        AC-03: Nếu không duyệt, bảng gốc giữ nguyên trạng thái và tiếp tục quy trình đang dở.  
 

# **US-PAY-12 \- Hủy bảng thanh toán**

Nguồn: UC-PAY-07 bước 1-4, A1, A2.1, A2.3  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn hủy bảng thanh toán chưa phát hành không còn cần dùng, để bảng không tiếp tục đi qua quy trình mà vẫn được lưu lại để truy vết.  
**Acceptance Criteria**  
\-        AC-01: Chỉ hủy bảng chưa phát hành. Bảng đã phát hành không được hủy mà phải lập yêu cầu chỉnh sửa (US-PAY-10).  
\-        AC-02: Mỗi lần hủy phải ghi nhận lý do hủy.  
\-        AC-03: Bảng chưa duyệt (Nháp, Đã tính tiền, Đã đối soát, Trình duyệt, Yêu cầu sửa) được hủy trực tiếp. Nếu bảng đang chờ duyệt, việc phê duyệt đang diễn ra dừng lại.  
\-        AC-04: Bảng đã duyệt, đang ký hoặc đã ký chỉ được hủy khi Ban Giám đốc đồng ý đề nghị hủy (PAY-05, US-PAY-13).  
\-        AC-05: Nếu bảng đang ký, nhân viên đề nghị nhà cung cấp dịch vụ ký điện tử hủy phiên ký trước khi hủy bảng; nếu dịch vụ tạm thời không xử lý được thì đề nghị lại sau (APR-07).  
\-        AC-06: Bảng đã hủy chuyển sang trạng thái Đã hủy và được lưu giữ trong hồ sơ cùng số liệu, lịch sử và lý do hủy; bảng không bị xóa.  
\-        AC-07: Nếu đã gửi số liệu cho khách hàng, Phòng Kế toán thông báo việc hủy cho khách hàng.  
   
**US-PAY-13 \- Duyệt đề nghị hủy**  
Nguồn: UC-PAY-07 A2.1, A2.2  
**User Story**  
Là một thành viên Ban Giám đốc, tôi muốn xem xét đề nghị hủy bảng thanh toán đã duyệt, để bảng đã duyệt chỉ bị hủy khi có lý do chính đáng.  
**Acceptance Criteria**  
\-        AC-01: Chỉ xem xét đề nghị hủy cho bảng ở trạng thái Đã duyệt, Đang ký hoặc Ký hoàn tất.  
\-        AC-02: Đề nghị hủy có kèm lý do hủy của Phòng Kế toán.  
\-        AC-03: Nếu Ban Giám đốc đồng ý, Phòng Kế toán hủy bảng (US-PAY-12).  
\-        AC-04: Nếu Ban Giám đốc không đồng ý, bảng thanh toán giữ nguyên trạng thái.  
   
**US-PAY-14 \- Chỉnh sửa bảng thanh toán**  
Nguồn: UC-PAY-08 bước 1-4, A1.1, A1.2, A2.2  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn sửa trực tiếp bảng thanh toán chưa được duyệt khi có sai sót hoặc bị trả về, để số liệu đúng trước khi trình duyệt lại.  
**Acceptance Criteria**  
\-        AC-01: Chỉ sửa trực tiếp bảng ở trạng thái Nháp, Đã tính tiền, Đã đối soát hoặc Yêu cầu sửa.  
\-        AC-02: Nếu bảng đang chờ duyệt, nhân viên không sửa mà báo người duyệt ở bước hiện tại yêu cầu chỉnh sửa. Nếu bảng đã duyệt trở đi, nhân viên lập yêu cầu chỉnh sửa (US-PAY-10).  
\-        AC-03: Nhân viên tiếp nhận bảng cùng lý do cần sửa: ghi chú đối soát, phản hồi của khách hàng, ý kiến người duyệt hoặc kết quả ký, nếu có.  
\-        AC-04: Được sửa sản lượng tính phí, thêm hoặc bớt dòng dịch vụ. Không tự sửa đơn giá đã ghi trên bảng; nếu đơn giá sai thì lấy lại từ bảng giá có hiệu lực của kỳ (PAY-03).  
\-        AC-05: Nếu sửa sản lượng tính phí, Phòng Khai thác phải xác nhận lại sản lượng mới (US-PAY-15).  
\-        AC-06: Sửa xong, kết quả tính tiền và đối soát trước đó không còn giá trị. Trước khi bảng được duyệt, không cần ghi lại từng thay đổi.  
\-        AC-07: Phí được tính lại theo số liệu mới; nhân viên kiểm tra và xác nhận lại kết quả tính tiền như khi lập bảng (US-PAY-01).  
   
**US-PAY-15 \- Xác nhận lại sản lượng khi chỉnh sửa**  
Nguồn: UC-PAY-08 A2.1  
**User Story**  
Là một Nhân viên Phòng Khai thác, tôi muốn xác nhận lại sản lượng tính phí khi Phòng Kế toán sửa sản lượng trên bảng thanh toán, để sản lượng mới vẫn khớp với dữ liệu vận hành.  
**Acceptance Criteria**  
\-        AC-01: Chỉ áp dụng khi Phòng Kế toán sửa sản lượng tính phí trên bảng chưa được duyệt (US-PAY-14).  
\-        AC-02: Sản lượng mới được đối chiếu với dữ liệu vận hành thực tế trước khi xác nhận.  
\-        AC-03: Nếu sản lượng của kỳ đã khóa, việc sửa cần người có thẩm quyền đặc biệt cho phép (mục 4.5).  
   
**US-PAY-16 \- Cấu hình quy trình phê duyệt bảng thanh toán**  
Nguồn: UC-PAY-03 tiền điều kiện, bước 2; đề bài mục 2, 4.3, 4.7  
**User Story**  
Là một Quản trị hệ thống, tôi muốn cấu hình các bước duyệt và người duyệt của từng bước cho bảng thanh toán, để mỗi lần Phòng Kế toán trình bảng, hồ sơ trình duyệt được giao đúng người theo quy trình đã quy định.  
**Acceptance Criteria**  
\-        AC-01: Chỉ người có quyền quản trị quy trình được tạo hoặc cập nhật cấu hình phê duyệt bảng thanh toán.  
\-        AC-02: Cấu hình xác định các bước bắt buộc, thứ tự và người hoặc quy tắc xác định người được giao ở từng bước; mặc định bước đầu là người được giao ở Phòng Kế toán, bước cuối là Ban Giám đốc.  
\-        AC-03: Không kích hoạt được cấu hình thiếu bước bắt buộc, không xác định được thứ tự hoặc bước cuối; hệ thống báo rõ phần cần hoàn thiện.  
\-        AC-04: Bảng đã trình tiếp tục theo cấu hình được xác định lúc trình; cấu hình mới chỉ áp dụng cho các lần trình sau.  
\-        AC-05: Hệ thống lưu người cấu hình, thời điểm và nội dung thay đổi để truy vết.  
   
**US-PAY-17 \- Theo dõi tiến độ và lịch sử phê duyệt, ký bảng thanh toán**  
Nguồn: UC-PAY-03 mục tiêu, bước 5; UC-PAY-04 mục tiêu; đề bài mục 4.7, 4.10  
**User Story**  
Là một Nhân viên Phòng Kế toán, tôi muốn theo dõi bảng thanh toán đang ở bước duyệt hoặc bước ký nào và xem lịch sử các lần duyệt, ký, để biết ai đang xử lý và truy vết được kết quả của từng lần.  
**Acceptance Criteria**  
\-        AC-01: Nhân viên xem được trạng thái hiện tại của bảng (Submitted, Revision, Approved, Rejected, Signing, Signed), bước đang xử lý và người được giao.  
\-        AC-02: Nhân viên xem được các bước đã hoàn thành và các bước còn lại của lượt duyệt hiện tại.  
\-        AC-03: Với mỗi lần duyệt, nhân viên xem được người duyệt, thời điểm, kết quả và ý kiến hoặc lý do.  
\-        AC-04: Nhân viên xem được lịch sử các lần trình trước và các phiên ký, kể cả phiên ký thất bại hoặc bị hủy kèm lý do; tình trạng phiên ký hiển thị tách khỏi tình trạng phê duyệt.  
\-        AC-05: Lịch sử không bị sửa hoặc xóa; mỗi bản ghi giữ người thực hiện, thời điểm, hành động, trạng thái trước và sau, ghi chú (đề bài mục 4.10).  
