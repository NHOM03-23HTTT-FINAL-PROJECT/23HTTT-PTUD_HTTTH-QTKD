# Kế hoạch Sprint 3 — Kế toán trưởng và phê duyệt bảng thanh toán

Ngày đối chiếu 12/12/2026 · Nhánh `Minh/sprint-3` · Phạm vi của Minh trong đợt này là tài liệu #795, #798 và #801.

## 1. Tiến độ và cách tiếp tục

| Giai đoạn | Kết quả cần bàn giao | Trạng thái |
| --- | --- | --- |
| 0 | Lưu quyết định, phân công, phụ thuộc và kịch bản nghiệm thu | Đã lưu |
| 1A | #795 · Quy tắc PAY, Identity, UC-CHUNG-01 đến 04 | Đã đồng bộ và kiểm tra tài liệu |
| 1B | #798 · SYS-PAY-04, 05 và AC của US-PAY-04, 05, 06 | Đã đồng bộ và kiểm tra tài liệu |
| 1C | #801 · SYS-PAY-09, SYS-OUT-11, 14 và tài liệu API sản lượng | Đã đồng bộ và kiểm tra tài liệu |
| 1D | Đồng bộ các UC còn lại theo từng ticket | Thành viên phụ trách, ngoài đợt này |
| 2 | Role, quyền, migration, dữ liệu demo và vai trò lúc lập | Chưa nghiệm thu |
| 3 | Backend và API nghiệp vụ | Chưa nghiệm thu |
| 4 | Giao diện, điều hướng và tích hợp | Chưa nghiệm thu |
| 5 | Tương thích dữ liệu, kiểm thử và review | Chưa nghiệm thu |

Đọc [đặc tả Sprint 3](../../../sys-spec-sprint03.md), [Identity](../identity/list_api-auth.md) và [ADR một role](../../decisions/0001-identity-single-role.md) trước khi tiếp tục. Đối chiếu lại issue và nhánh đang làm. Không suy ra trạng thái triển khai từ việc hoàn tất tài liệu. Working tree ban đầu có thay đổi Identity, Payments, migration, seed, test và FE chưa commit. Giữ nguyên các thay đổi đó.

## 2. Quyết định nghiệp vụ

Kế toán trưởng vẫn có thể lập bảng khi cần hỗ trợ phòng. Bảng do KTT lập đi thẳng đến Giám đốc để tránh tự duyệt và tránh giao cấp dưới quyết định bảng của trưởng phòng. Tuyến này chỉ có một bước ngay từ lúc trình, phù hợp APR-02. Quyền xem toàn phòng không cho phép thay người lập sửa số liệu.

### Hai tuyến đã chốt

```mermaid
flowchart LR
    A["NVKT lập và trình"] --> B["KTT phân công hoặc tự nhận"]
    B --> C["Duyệt kế toán"]
    C -->|Đồng ý| D["Tự động giao Giám đốc"]
    D --> E["Giám đốc phê duyệt"]
    E -->|Đồng ý| F["Đã duyệt"]
```

```mermaid
flowchart LR
    A["KTT lập và trình"] --> B["Tự động giao Giám đốc"]
    B --> C["Giám đốc phê duyệt"]
    C -->|Đồng ý| D["Đã duyệt"]
```

Giám đốc không có hàng chờ phân công hay thao tác tự nhận. Sau duyệt, người lập gửi ký. Hệ thống chọn chính Giám đốc đã duyệt làm người ký đại diện công ty. Giám đốc ký trước khách hàng. Chỉ người lập được phát hành bản đủ chữ ký. Trả sửa kết thúc lượt, chuyển về người lập. Từ chối kết thúc hồ sơ và chặn trình lại.

### Ma trận quyền mặc định

| Vai trò | Backend | Frontend | Phòng |
| --- | --- | --- | --- |
| Nhân viên Kế toán (NVKT) | `Accountant` | `NV_KTOAN` | `KTOAN` |
| Kế toán trưởng (KTT) | `AccountingManager` | `TP_KTOAN` | `KTOAN` |

| Quyền mặc định | NVKT | KTT |
| --- | :---: | :---: |
| `areas.view` | Có | Có |
| `outputs.view` | Có | Có |
| `prices.view` | Có | Có |
| `customers.billing-dossier` | Có | Có |
| `payments.view` | Có | Có |
| `payments.create` | Có | Có |
| `payments.reconcile` | Có | Có |
| `payments.cancel` | Có | Có |
| `payments.request-revision` | Có | Có |
| `approvals.track` | Có | Có |
| `approvals.approve` | Có | Có |
| `approvals.assign` | Không | Có |
| `payments.cancel-approve` | Không | Không |
| `payments.approve-revision` | Không | Không |
| **Tổng quyền được cấp** | **11** | **12** |

### Ma trận nghiệp vụ

| Thao tác | NVKT | KTT |
| --- | --- | --- |
| Xem bảng, lịch sử, tệp | Mình lập hoặc được giao trong lượt mới nhất | Toàn phòng, mọi trạng thái |
| Lập bảng thường và điều chỉnh | Có | Có |
| Tính tiền, gửi xác nhận sản lượng, đối soát, sửa trực tiếp | Bảng mình lập | Bảng mình lập |
| Trình, trình lại, gửi ký, theo dõi và gửi lại yêu cầu ký, phát hành | Bảng mình lập | Bảng mình lập |
| Đề nghị hủy hoặc chỉnh sửa | Trong phạm vi xem | Toàn phòng |
| Phân công hoặc tự nhận bước kế toán | Không | Có nếu là quản lý hợp lệ và bước còn chờ phân công |
| Duyệt kế toán | Khi được giao hợp lệ | Khi được giao hợp lệ |
| Tự duyệt, duyệt cuối, quyết định đề nghị hủy hoặc sửa | Không | Không |
| Xem giá, sản lượng đã khóa, lịch sử, bàn giao | Chỉ đọc | Chỉ đọc |
| Hoàn thiện hồ sơ tính phí | Có | Có |
| Xác nhận nghĩa vụ tài chính hợp đồng | Khi được giao | Khi được giao |

### 12 quy tắc dùng chung

| Mã | Quy tắc áp dụng cho bảng thanh toán |
| --- | --- |
| BR-PAY-ROLE-01 | Mỗi tài khoản có một vai trò. Kế toán trưởng (KTT) có 11 quyền mặc định của Nhân viên Kế toán (NVKT) và thêm `approvals.assign`. Từng thao tác vẫn cần quyền hiện hành, đúng hồ sơ và đúng trạng thái. |
| BR-PAY-ROLE-02 | NVKT có `payments.view` xem bảng mình lập hoặc bảng mà mình được giao một bước trong lượt duyệt mới nhất. Phân công ở lượt cũ không cấp quyền xem khi đã có lượt mới. |
| BR-PAY-ROLE-03 | KTT có `payments.view` xem mọi bảng trong phòng Kế toán, kể cả bản nháp. Các vai trò khác giữ phạm vi tra cứu hiện hành. |
| BR-PAY-ROLE-04 | Cả hai vai trò được lập bảng và bảng điều chỉnh. Chỉ người lập được tính tiền, gửi xác nhận sản lượng, đối soát, sửa trực tiếp, trình hoặc trình lại, gửi ký, gửi lại yêu cầu ký và phát hành bảng đó khi đủ điều kiện. |
| BR-PAY-ROLE-05 | Loại người lập và người trình khỏi danh sách người duyệt. Hệ thống từ chối quyết định của họ tại mọi bước, kể cả khi họ đổi chức vụ hoặc được giao nhầm. |
| BR-PAY-ROLE-06 | Bảng do NVKT lập có hai bước. KTT phân công hoặc tự nhận bước Duyệt kế toán. Khi bước này được duyệt, hệ thống tự giao bước Phê duyệt cho Giám đốc. |
| BR-PAY-ROLE-07 | Bảng do KTT lập chỉ có bước Phê duyệt. Hệ thống giao thẳng cho Giám đốc ngay khi trình. Không tạo bước kế toán hoặc bước phân công ở cấp Giám đốc. |
| BR-PAY-ROLE-08 | Lưu vai trò người lập ngay khi tạo từng bảng, kể cả bảng điều chỉnh. Bảng cũ thiếu vai trò được coi là do NVKT lập. Khi trình, lưu nội dung và tuyến của lượt đó. Thay đổi chức vụ hoặc cấu hình không viết lại lịch sử hay đổi tuyến đang chạy. Trình lại sau khi trả sửa tạo lượt mới theo vai trò đã lưu khi lập. |
| BR-PAY-ROLE-09 | Chỉ KTT quản lý phòng được phân công bước Duyệt kế toán đang chờ. Chọn một NVKT đủ điều kiện hoặc tự nhận. Không giao lại bước đã có người nhận. Quyền này không áp dụng cho hợp đồng, bảng giá hay bước Giám đốc. |
| BR-PAY-ROLE-10 | Chỉ người được giao đúng bước hiện tại, đúng vai trò theo loại bước, được duyệt, trả sửa hoặc từ chối. Không suy ra vai trò từ số thứ tự. Giám đốc duyệt cuối cũng ký đại diện công ty trước khách hàng. Lịch sử ghi riêng người thực hiện và thời điểm cho từng hành động duyệt, ký. |
| BR-PAY-ROLE-11 | NVKT có thể đề nghị hủy hoặc yêu cầu chỉnh sửa trong phạm vi ở BR-PAY-ROLE-02, KTT trong phạm vi ở BR-PAY-ROLE-03, khi đúng trạng thái. Chỉ Giám đốc quyết định các yêu cầu này. Thông báo kết quả cho người yêu cầu và người lập bảng. |
| BR-PAY-ROLE-12 | Backend kiểm tra quyền và phạm vi trước khi tìm, đếm, phân trang hoặc trả dữ liệu. Áp dụng cùng quy tắc cho chi tiết, lịch sử, tệp tải xuống, dashboard, thông báo và liên kết từ khách hàng, khu vực hoặc sản lượng. Kiểm tra lại khi mở liên kết và khi ghi dữ liệu. |

## 3. Phân công và phụ thuộc

Đối chiếu [Đồ án nhóm, dòng 101–138](https://docs.google.com/spreadsheets/d/1vvE2HJ4cse8jkwcf2RF9pCEeGcPzZ0aB/edit?gid=1448699704#gid=1448699704) với issue Sprint 03 ngày 12/12. Dùng assignee và tester/reviewer của issue khi khác bảng cũ. Hạn #785–787 là 13/12/2026, #795–808 là 14/12/2026. Cột phụ thuộc ghi các ticket được đánh dấu “Blocked by”.

| Issue và task | Phụ trách | Review/test | Phụ thuộc | Phạm vi |
| --- | --- | --- | --- | --- |
| [#785](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/785) · TASK-179 | Đan Anh | Tuấn | — | Bỏ phân công cấp Giám đốc, tự giao và xử lý hồ sơ đang chờ. Đồng bộ SYS-CTR-10, SYS-PAY-16 và sơ đồ. |
| [#786](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/786) · TASK-180 | Đan Anh | Tuấn | — | Hợp nhất vai trò Giám đốc, chuyển tài khoản, bảo toàn lịch sử và quyền. |
| [#787](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/787) · TASK-181 | Đan Anh | Tuấn | — | Giám đốc đã duyệt ký đại diện công ty, ghi riêng hai hành động. |
| [#795](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/795) · TASK-188 | Minh | Hiếu | #786 | Vai trò, quyền, danh tính, dữ liệu demo, vai trò lúc lập và quy tắc PAY chung. |
| [#796](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/796) · TASK-189 | Lộc | Xuân | #795 | SYS-PAY-17. Phạm vi danh sách, chi tiết, tệp và lịch sử theo từng lượt. |
| [#797](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/797) · TASK-190 | Đan Anh | Tuấn | #795 | SYS-PAY-01, 02-01, 02-02, 03, 14. Lập, tính, đối soát và sửa bảng của mình. |
| [#798](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/798) · TASK-191 | Minh | Hiếu | #795, #785 | SYS-PAY-04, 05. Hai tuyến duyệt, trả sửa, trình lại và chống trùng. |
| [#799](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/799) · TASK-192 | Lộc | Xuân | #798, #796 | SYS-PAY-16. KTT giao hoặc tự nhận bước kế toán. |
| [#800](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/800) · TASK-193 | Lộc | Xuân | #795 | SYS-PAY-07, SYS-PRC-14. Gửi ký bảng mình lập và tra cứu bảng giá. |
| [#801](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/801) · TASK-194 | Minh | Hiếu | #795, #796 | SYS-PAY-09, SYS-OUT-11, 14. Phát hành, thông báo khóa lại và lịch sử. |
| [#802](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/802) · TASK-195 | Đan Anh | Tuấn | #795, #796 | SYS-PAY-18, 19. Đề nghị sửa, Giám đốc quyết định và trả kết quả. |
| [#803](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/803) · TASK-196 | Hiếu | Minh | #795, #796 | SYS-PAY-12, 13. Đề nghị hủy và trả kết quả theo phạm vi. |
| [#804](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/804) · TASK-197 | Hiếu | Minh | #795 | SYS-ADM-01, SYS-CUS-16. Vòng đời tài khoản và hồ sơ tính phí. |
| [#805](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/805) · TASK-198 | Tuấn | Phong | #795 | SYS-ARE-14, 15. Xem sản lượng, bàn giao và nhận thông báo gia hạn, kết thúc hợp đồng. |
| [#806](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/806) · TASK-199 | Phong | Lộc | #795 | SYS-CTR-21. Xác nhận nghĩa vụ tài chính khi được giao. |
| [#807](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/807) · TASK-200 | Xuân | Đan Anh | #795 | SYS-ARE-11, SYS-PRC-03. Tra giá theo khu vực và nhận bảng giá chính thức. |
| [#808](https://github.com/NHOM03-23HTTT-FINAL-PROJECT/23HTTT-PTUD_HTTTH-QTKD/issues/808) · TASK-201 | Xuân | Đan Anh | #796, #799 | UC-CHUNG-07. Dashboard, menu và liên kết thông báo theo quyền. |

#787 phối hợp #798 và #800 về người ký. #796 cung cấp phạm vi dùng chung cho #801, #802, #803, #804 và #808. #785 và #799 cùng chạm SYS-PAY-16, cần tách phần bỏ phân công Giám đốc và phần KTT phân công. #802 đã bao gồm SYS-PAY-19 dù bảng phân công cũ thiếu mã này.

### Checklist cho các pha triển khai

Các ô dưới đây dành cho nghiệm thu triển khai, giữ trống khi mới sửa tài liệu.

- [ ] **Minh** (#795, #798, #801) phối hợp #786 trước khi đổi enum và seed. Dùng migration mới, tách việc thêm giá trị enum và cấp quyền. Chuyển quản lý phòng hiện hữu sang KTT, chuẩn bị ít nhất hai NVKT và một KTT. Kiểm tra quyền thực tế, vai trò lúc lập, đồng thời khi trình/duyệt, phát hành và lịch sử sản lượng.
- [ ] **Lộc** (#796, #799, #800) dùng một quy tắc phạm vi cho danh sách, đếm, tìm kiếm, phân trang, tệp và lịch sử. Kiểm tra ứng viên, phân công một lần, gửi ký của người lập và tra cứu giá.
- [ ] **Đan Anh** (#785–787, #797, #802) chuyển hồ sơ đang chờ phân công cấp cuối sang Giám đốc, bảo toàn lịch sử và phiên ký. Kiểm tra người lập khi tính, sửa, đối soát. Trả cảnh báo và kết quả đúng người, gửi lại thông báo không trùng.
- [ ] **Hiếu** (#803, #804) kiểm tra đề nghị hủy và kết quả, hồ sơ khách hàng tạm ngưng, phạm vi bảng liên kết, tạo/sửa/khóa/kích hoạt tài khoản đúng phòng. Rà soát thêm ADM-02, 03.
- [ ] **Tuấn** (#805) kiểm tra chế độ chỉ đọc và liên kết từ khu vực. Rà soát thông báo gia hạn và kết thúc hợp đồng ở CTR-23, 24.
- [ ] **Phong** (#806) kiểm tra phân công, lịch sử và thông báo của bước xác nhận nghĩa vụ. Giữ nguyên tuyến duyệt hợp đồng.
- [ ] **Xuân** (#807, #808) kiểm tra bảng giá chính thức, menu, số lượng và liên kết theo vai trò. Dashboard KTT có bảng toàn phòng, bảng của tôi, chờ phân công và chờ tôi duyệt. Giám đốc nhận trực tiếp hồ sơ, không có mục phân công. Bỏ phụ thuộc tài khoản demo.

### Điều phối tài liệu

- Minh đồng bộ [PAY-04](SYS-PAY-04.md), [PAY-05](SYS-PAY-05.md), [PAY-09](SYS-PAY-09.md), OUT-11, OUT-14 và [API sản lượng](../outputs/list_api-output.md). UC-CHUNG-01 đến 04 thuộc phần Identity liên quan #795.
- Phase 1D đối chiếu [PAY-16](SYS-PAY-16.md), [PAY-17](SYS-PAY-17.md), [PAY-07](SYS-PAY-07.md), UC-CHUNG-05, 07, 08, sơ đồ và UI theo chủ sở hữu. Phần thông báo dùng chung cần Đan Anh và Xuân phối hợp. UC-CHUNG-08 liên quan #797. Đây là đề xuất phối hợp, không phải ticket riêng.
- Khi đối chiếu bản tổng hợp, lưu ý PAY-02 đã tách thành 02-01 và 02-02 trong thư mục riêng, PAY-19 có file riêng. Kiểm tra mã ARE theo tên nghiệp vụ. US-PAY-16 về cấu hình khác SYS-PAY-16 về phân công. Không sửa UC của nhóm khác trong Phase 1A–1C.

## 4. Kịch bản nghiệm thu

Chuẩn bị NVKT A, NVKT B, KTT và Giám đốc. Dùng các bảng ở trạng thái hợp lệ cho từng thao tác. Kiểm tra cả giao diện và API trực tiếp. Các ca dưới đây là tiêu chí dự kiến, chưa phải kết quả chạy.

| Mã | Tình huống | Kết quả mong đợi |
| --- | --- | --- |
| KTT-01 | A xem bảng A lập | Cho phép |
| KTT-02 | A xem bảng B lập khi chưa được giao | Không lộ bảng trong danh sách, bộ đếm hoặc chi tiết |
| KTT-03 | A được giao duyệt bảng B ở lượt mới nhất | Xem được bảng |
| KTT-04 | KTT xem bảng A và B | Xem cả hai |
| KTT-05 | KTT xem bản nháp của A | Cho phép xem |
| KTT-06 | KTT sửa, tính hoặc đối soát bảng A | Từ chối cả ba thao tác |
| KTT-07 | KTT lập, sửa, tính và đối soát bảng của mình | Cho phép theo trạng thái, lưu đúng vai trò lúc lập |
| KTT-08 | KTT đề nghị hủy bảng của A | Cho phép nếu đúng trạng thái |
| KTT-09 | KTT quyết định yêu cầu hủy hoặc sửa | Từ chối, chỉ Giám đốc được quyết định |
| KTT-10 | A mở URL ngoài phạm vi từ thông báo hoặc hồ sơ | Từ chối, không trả nội dung |
| KTT-11 | A tải tệp ngoài phạm vi | Không trả tệp |
| KTT-12 | A chỉ được giao ở lượt cũ của bảng B | Mất quyền xem theo phân công cũ kể cả qua lịch sử sản lượng |
| KTT-13 | NVKT trình hoặc trình bảng cũ thiếu vai trò | Hai bước, báo KTT trước, sau duyệt kế toán tự giao Giám đốc |
| KTT-14 | KTT trình | Một bước, báo thẳng Giám đốc, không có mục chờ phân công |
| KTT-15 | KTT tự nhận duyệt bảng A | Cho phép khi quản lý hợp lệ và bước chưa có người |
| KTT-16 | Giao cho người lập hoặc trình | Loại khỏi danh sách và từ chối tại backend |
| KTT-17 | KTT tự duyệt bảng mình lập | Từ chối |
| KTT-18 | KTT duyệt thay B đã được giao | Từ chối và giữ nguyên người nhận |
| KTT-19 | Giám đốc duyệt bảng KTT lập | Approved, cùng người ký đại diện, duyệt và ký có hai bản ghi |
| KTT-20 | Giám đốc trả sửa bảng KTT lập | Revision, báo người lập, kết thúc lượt cũ |
| KTT-21 | KTT sửa, đối soát rồi trình lại | Lượt mới một bước, giữ lịch sử cũ |
| KTT-22 | NVKT sửa, đối soát rồi trình lại | Lượt mới hai bước, phân công lại bước kế toán |
| KTT-23 | Thiếu KTT ở tuyến hai bước hoặc thiếu Giám đốc ở tuyến một bước khi trình | Giữ Reconciled, không tạo lượt |
| KTT-24 | Hai yêu cầu trình đồng thời | Chỉ tạo một lượt |
| KTT-25 | Hai quyết định đồng thời cho cùng bước | Chỉ ghi một quyết định và một lần chuyển trạng thái |
| KTT-26 | Đổi vai trò sau khi lập hoặc trong lúc duyệt | Giữ vai trò lúc lập, tuyến đã lưu và lịch sử. Kiểm tra quyền hiện tại khi thao tác |

Kiểm tra tích hợp #801 thêm trên bảng đã ký của A và KTT. Mỗi người chỉ phát hành bảng của mình. Khi khóa lại kỳ, KTT và NVKT liên quan nhận thông báo, chỉ xem phiên bản đã chốt và bảng trong phạm vi. KTT không ghi nhận, xác nhận, khóa hoặc mở khóa sản lượng. Kiểm tra số liệu dashboard khớp danh sách, gửi lại thông báo không trùng, không thay đổi lịch sử hợp đồng và bảng giá.

## 5. Nhật ký bàn giao

- 12/12/2026 · Phase 0 lưu kế hoạch trước khi đồng bộ các đặc tả của Minh.
- 12/12/2026 · Phase 1A (#795) đồng bộ 12 quy tắc, 11/12 quyền, tài khoản demo, Identity và UC-CHUNG-01 đến 04. Áp dụng ADR một vai trò cho mỗi tài khoản.
- 12/12/2026 · Phase 1B (#798) đồng bộ PAY-04, 05 và US-PAY-04 đến 06. Đặc tả xử lý trường hợp thiếu Giám đốc hợp lệ lúc chuyển từ Duyệt kế toán bằng cách giữ nguyên bước hiện tại để thử lại, tránh ghi quyết định dở dang. Đây là cách xử lý đề xuất cho ngoại lệ chuyển bước, cần đối chiếu khi tích hợp #785.
- 12/12/2026 · Phase 1C (#801) đồng bộ PAY-09, OUT-11, OUT-14, AC tương ứng và API sản lượng. Kiểm tra lại quyền người lập khi yêu cầu gửi lại bản đã phát hành.
- Đã đối chiếu ba file PAY với bảng tổng hợp, kiểm tra năm UC thay đổi và 35 bảng UC giữ nguyên. Đã kiểm tra ma trận, mã BR, số thứ tự AC, liên kết nội bộ mới, cú pháp Markdown, cấu trúc hai sơ đồ Mermaid và khoảng trắng bằng `git diff --check`. Chưa chạy 26 ca nghiệp vụ hoặc xác minh trên DB.
- **Dừng sau 1C.** Chỉ đánh dấu hoàn thành phần tài liệu. Khi triển khai, kiểm tra lại #786 trước #795, #785 trước #798 và #796 trước #801. Các UC đang chờ chủ sở hữu đồng bộ ở 1D có thể còn mô tả luồng cũ.
