# Sequence diagram — Quản lý hợp đồng

Các sơ đồ theo mẫu **Tác nhân → Giao diện → Dịch vụ → Cơ sở dữ liệu**: đánh số `[001]`, điều kiện trong ngoặc vuông, lời gọi nét liền, phản hồi nét đứt. Mỗi sơ đồ là một use case hoàn chỉnh, có dòng cơ bản, thay thế và ngoại lệ.

“Dịch vụ quản lý hợp đồng” gộp phần kiểm tra phiên/quyền, controller, service và repository. Tệp vật lý được xử lý bên trong dịch vụ, không biểu diễn thành nội dung tệp lưu trong cơ sở dữ liệu.

Phạm vi giữ nguyên 6 use case: SYS-CTR-01, 02, 03, 05, 06 và US-CTR-19. Không bổ sung sơ đồ trình duyệt, duyệt nội dung, ký hoặc phụ lục.

## 1. SYS-CTR-01 · Tạo hồ sơ hợp đồng

Nguồn: US-CTR-01. Nhân viên Kinh doanh tạo Nháp bằng mẫu hoặc dự thảo mới, có thể bổ sung tệp sau khi hồ sơ đã có mã.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title SYS-CTR-01 · Tạo hồ sơ hợp đồng
    actor NV as Nhân viên Kinh doanh
    participant GD@{ "type": "boundary" } as Giao diện tạo hợp đồng
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    NV->>GD: [001] Mở Hợp đồng và chọn Tạo hợp đồng
    GD->>DV: [002] Yêu cầu dữ liệu lập hợp đồng bằng phiên đang dùng
    DV->>DB: [003] Kiểm tra tài khoản, quyền và đọc danh mục được phép sử dụng
    DB-->>DV: [004] Thông tin người dùng, khách hàng, dịch vụ và khu vực
    break Phiên không hợp lệ hoặc không đủ quyền tạo
        DV-->>GD: [005] Từ chối truy cập chức năng tạo
        GD-->>NV: [006] Báo không đủ quyền hoặc yêu cầu đăng nhập lại
    end
    break Không thể tải danh mục
        DV-->>GD: [007] Không tải được dữ liệu lập hợp đồng
        GD-->>NV: [008] Báo lỗi, cho thử lại hoặc rời chức năng
    end
    DV-->>GD: [009] Khách hàng được phép chọn, khu vực Hoạt động và mẫu hợp đồng
    GD-->>NV: [010] Hiển thị biểu mẫu tạo hồ sơ
    NV->>GD: [011] Tìm kiếm khách hàng
    alt Không tìm thấy khách hàng phù hợp
        GD-->>NV: [012] Báo không có kết quả, cho thay đổi từ khóa
        break Người dùng không tiếp tục tìm kiếm
            NV->>GD: [013] Rời chức năng tạo
            GD-->>NV: [014] Kết thúc, không tạo hồ sơ
        end
        NV->>GD: [015] Tìm lại và chọn khách hàng hợp lệ
    else Có khách hàng phù hợp
        NV->>GD: [016] Chọn khách hàng đã có trong danh mục
    end
    GD-->>NV: [017] Điền thông tin định danh, địa chỉ và liên hệ của khách hàng
    alt Lập hợp đồng từ mẫu
        NV->>GD: [018] Chọn mẫu hợp đồng
        GD-->>NV: [019] Nạp điều khoản và nội dung mẫu để hoàn thiện
    else Lập dự thảo mới
        NV->>GD: [020] Chọn lập dự thảo mới
        GD-->>NV: [021] Hiển thị vùng tự nhập nội dung, không gắn mã mẫu
    end
    NV->>GD: [022] Nhập thông tin, dịch vụ, khu vực, thời gian, giá trị và điều khoản
    NV->>GD: [023] Chọn Lưu nháp
    GD->>GD: [024] Kiểm tra dữ liệu nhập và chặn bấm lưu lặp
    break Thiếu trường, thiếu khu vực hoặc dữ liệu nhập không hợp lệ
        GD-->>NV: [025] Chỉ rõ trường và hạng mục lỗi, giữ dữ liệu để bổ sung rồi lưu lại
    end
    GD->>DV: [026] Yêu cầu tạo Nháp kèm nội dung và mã chống xử lý trùng
    DV->>DV: [027] Kiểm tra lại phiên, quyền, vai trò, dữ liệu và mã yêu cầu
    break Không đủ quyền hoặc dữ liệu yêu cầu không hợp lệ
        DV-->>GD: [028] Từ chối tạo, trả nguyên nhân và trường lỗi
        GD-->>NV: [029] Báo lỗi, không ghi nhận hồ sơ
    end
    DV->>DB: [030] Mở giao dịch, kiểm tra mã yêu cầu đã xử lý
    DB-->>DV: [031] Kết quả tra cứu mã yêu cầu
    alt Cùng mã và cùng nội dung đã được xử lý
        DV->>DB: [032] Đọc kết quả đã lưu và kiểm tra lại phạm vi xem hồ sơ
        DB-->>DV: [033] Hồ sơ được phép xem hoặc không còn được truy cập
        break Hồ sơ không còn trong phạm vi
            DV-->>GD: [034] Không tìm thấy hồ sơ được phép truy cập
            GD-->>NV: [035] Không cung cấp dữ liệu ngoài quyền
        end
        DV-->>GD: [036] Trả hồ sơ đã tạo, không tạo thêm bản ghi
    else Mã yêu cầu cũ nhưng nội dung khác
        break Xung đột yêu cầu
            DV-->>GD: [037] Từ chối dùng lại mã cho nội dung khác
            GD-->>NV: [038] Yêu cầu kiểm tra kết quả trước khi tiếp tục
        end
    else Yêu cầu tạo mới
        DV->>DB: [039] Giữ mã yêu cầu và khóa dữ liệu khách hàng, dịch vụ, khu vực
        DB-->>DV: [040] Trạng thái và dữ liệu tham chiếu mới nhất
        DV->>DV: [041] Kiểm tra khách hàng, mẫu, dịch vụ, khu vực và các khu vực cha
        break Khách hàng không còn hợp lệ hoặc hạng mục dùng khu vực không hợp lệ
            DV->>DB: [042] Hoàn tác giao dịch
            DV-->>GD: [043] Chỉ rõ khách hàng hoặc hạng mục cần thay đổi
            GD-->>NV: [044] Giữ nội dung, yêu cầu sửa rồi lưu lại
        end
        DV->>DB: [045] Tạo Draft, sinh mã, gán người tạo làm phụ trách, lưu hạng mục và nhật ký
        break Không thể lưu đầy đủ hồ sơ và kết quả yêu cầu
            DB-->>DV: [046] Lỗi ghi dữ liệu
            DV->>DB: [047] Hoàn tác giao dịch, không để hồ sơ dở dang
            DV-->>GD: [048] Tạo hợp đồng thất bại
            GD-->>NV: [049] Báo lỗi, cho thử lại cùng yêu cầu nếu chưa nhận kết quả
        end
        DV->>DB: [050] Lưu kết quả chống trùng và hoàn tất giao dịch
        DB-->>DV: [051] Hồ sơ Draft đã lưu
        DV-->>GD: [052] Xác nhận tạo thành công và trả hồ sơ
    end
    GD->>GD: [053] Cập nhật hồ sơ và chuyển sang trang chi tiết
    GD-->>NV: [054] Hiển thị mã, người phụ trách và trạng thái Nháp
    opt Bổ sung tài liệu sau khi đã tạo hồ sơ
        NV->>GD: [055] Chọn tệp đính kèm tại hồ sơ vừa tạo
        GD->>DV: [056] Yêu cầu thêm tệp kèm phiên bản hồ sơ và mã chống trùng
        DV->>DV: [057] Kiểm tra tên, định dạng, kích thước rồi lưu tệp tạm và tính dấu kiểm tra
        break Tệp không hợp lệ hoặc không lưu được tệp tạm
            DV-->>GD: [058] Thêm tài liệu thất bại
            GD-->>NV: [059] Báo lỗi, hồ sơ Nháp đã tạo vẫn được giữ
        end
        DV->>DB: [060] Kiểm tra chống trùng, khóa hồ sơ, đọc quyền, trạng thái và phiên bản
        DB-->>DV: [061] Điều kiện thêm tệp hiện tại
        break Không còn được sửa hoặc phiên bản đã thay đổi
            DV->>DV: [062] Dọn tệp tạm chưa được liên kết
            DV-->>GD: [063] Từ chối thêm tài liệu
            GD-->>NV: [064] Yêu cầu tải lại, không hoàn tác lần tạo Nháp
        end
        DV->>DB: [065] Lưu liên kết tài liệu, tăng phiên bản, ghi nhật ký và kết quả trong giao dịch riêng
        break Không thể hoàn tất lưu liên kết tài liệu
            DV->>DB: [066] Hoàn tác giao dịch tài liệu
            DV->>DV: [067] Dọn tệp tạm nếu chắc chắn chưa được liên kết
            DV-->>GD: [068] Không thêm được tài liệu
            GD-->>NV: [069] Báo lỗi, giữ nguyên hồ sơ đã tạo
        end
        DB-->>DV: [070] Hồ sơ và danh sách tài liệu đã lưu
        DV-->>GD: [071] Trả kết quả thêm tài liệu
        GD-->>NV: [072] Hiển thị tài liệu, trạng thái hợp đồng vẫn Nháp
    end
```

## 2. SYS-CTR-02 · Xem danh sách hợp đồng theo quyền

Nguồn: US-CTR-02 AC-01..04, AC-06. Tra cứu áp phạm vi quyền trước điều kiện tìm kiếm, không thay đổi nội dung hợp đồng.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title SYS-CTR-02 · Xem danh sách hợp đồng theo quyền
    actor ND as Người dùng
    participant GD@{ "type": "boundary" } as Giao diện danh sách hợp đồng
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    ND->>GD: [001] Mở danh sách Hợp đồng
    GD->>DV: [002] Yêu cầu danh sách và bộ lọc bằng phiên đang dùng
    DV->>DB: [003] Kiểm tra tài khoản, quyền và phạm vi quản lý hoặc phân công
    DB-->>DV: [004] Thông tin người dùng và phạm vi được xem
    break Phiên không hợp lệ hoặc không có quyền truy cập phân hệ
        DV-->>GD: [005] Từ chối cung cấp danh sách
        GD-->>ND: [006] Báo không đủ quyền hoặc yêu cầu đăng nhập lại
    end
    alt Nhân viên Kinh doanh
        DV->>DV: [007] Giới hạn hồ sơ do chính người dùng phụ trách
    else Trưởng phòng Kinh doanh
        DV->>DV: [008] Giới hạn hồ sơ thuộc phòng đang quản lý
    else Pháp chế hoặc Ban Giám đốc
        DV->>DV: [009] Giới hạn hồ sơ có bước duyệt hoặc đề nghị hủy được giao
    else Không có phạm vi phù hợp
        DV->>DV: [010] Không chọn hồ sơ để trả về
    end
    DV->>DB: [011] Đọc danh sách, tổng số và bộ lọc trong phạm vi được xem
    break Không thể tải danh sách hoặc bộ lọc
        DB-->>DV: [012] Lỗi truy xuất dữ liệu
        DV-->>GD: [013] Không tải được dữ liệu
        GD-->>ND: [014] Hiện lỗi, cho thử lại hoặc kết thúc tra cứu
    end
    DB-->>DV: [015] Trang dữ liệu và điều kiện lọc khả dụng
    DV-->>GD: [016] Danh sách trong phạm vi kèm phân trang
    GD-->>ND: [017] Hiển thị mã, tiêu đề, khách hàng, hiệu lực, trạng thái và người phụ trách
    opt Tiếp tục tìm kiếm, lọc hoặc đổi trang
        ND->>GD: [018] Nhập từ khóa, chọn khu vực, loại, trạng thái hoặc trang cần xem
        GD->>DV: [019] Yêu cầu tra cứu với điều kiện mới
        DV->>DV: [020] Kiểm tra tham số và xác định lại phạm vi hiện tại
        break Điều kiện tìm kiếm hoặc phân trang không hợp lệ
            DV-->>GD: [021] Báo tham số không hợp lệ
            GD-->>ND: [022] Yêu cầu sửa điều kiện, không coi dữ liệu cũ là kết quả mới
        end
        DV->>DB: [023] Áp phạm vi, tìm kiếm, lọc khu vực và phân trang
        break Không thể truy xuất kết quả
            DB-->>DV: [024] Lỗi truy xuất
            DV-->>GD: [025] Tra cứu thất bại
            GD-->>ND: [026] Cho thử lại hoặc kết thúc
        end
        DB-->>DV: [027] Tổng số và trang kết quả
        DV-->>GD: [028] Kết quả tra cứu mới
        alt Không có hợp đồng phù hợp
            GD-->>ND: [029] Báo không có kết quả, cho xóa hoặc đổi điều kiện để tìm lại
        else Có hợp đồng phù hợp
            GD-->>ND: [030] Hiển thị danh sách và bộ lọc đang áp dụng
        end
    end
    alt Người dùng chỉ xem danh sách
        ND->>GD: [031] Kết thúc tra cứu, không chọn hợp đồng
        GD-->>ND: [032] Giữ màn hình danh sách, không thay đổi dữ liệu
    else Chọn hợp đồng để xem
        ND->>GD: [033] Chọn một hợp đồng trong danh sách
        GD->>DV: [034] Yêu cầu xem chi tiết hợp đồng đã chọn
        DV->>DB: [035] Kiểm tra lại quyền, phạm vi và truy xuất hồ sơ
        alt Hồ sơ không tồn tại hoặc không còn được phép xem
            DB-->>DV: [036] Không có hồ sơ trong phạm vi
            DV-->>GD: [037] Không tìm thấy hồ sơ được phép truy cập
            GD-->>ND: [038] Báo không tìm thấy, cho quay về danh sách
        else Không thể đọc chi tiết
            DB-->>DV: [039] Lỗi truy xuất
            DV-->>GD: [040] Không tải được chi tiết
            GD-->>ND: [041] Cho thử lại hoặc quay về danh sách
        else Được phép xem và truy xuất thành công
            DB-->>DV: [042] Chi tiết hợp đồng
            DV-->>GD: [043] Thông tin hồ sơ theo quyền
            GD-->>ND: [044] Chuyển sang chi tiết đúng hợp đồng đã chọn
        end
    end
```

## 3. SYS-CTR-03 · Chỉnh sửa hợp đồng

Nguồn: US-CTR-16, chỉ hợp đồng. Người phụ trách được sửa khi `Draft` hoặc `RevisionRequested` và không có đề nghị hủy chờ. Tài liệu được lưu bằng yêu cầu riêng, không cùng giao dịch với nội dung biểu mẫu.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title SYS-CTR-03 · Chỉnh sửa hợp đồng
    actor NV as Nhân viên Kinh doanh
    participant GD@{ "type": "boundary" } as Giao diện chỉnh sửa hợp đồng
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    NV->>GD: [001] Mở chi tiết hợp đồng và chọn Chỉnh sửa
    GD->>DV: [002] Yêu cầu hồ sơ và danh mục phục vụ chỉnh sửa
    DV->>DB: [003] Kiểm tra phiên, quyền, phạm vi và đọc hồ sơ cùng danh mục
    DB-->>DV: [004] Hồ sơ, phiên bản, danh mục và yêu cầu chỉnh sửa hiện có
    break Không tìm thấy hồ sơ, thiếu quyền hoặc không đủ điều kiện mở sửa
        DV-->>GD: [005] Từ chối chỉnh sửa hoặc trả trạng thái hồ sơ mới nhất
        GD-->>NV: [006] Báo lý do, không cho sửa ngoài điều kiện
    end
    break Không tải được hồ sơ hoặc danh mục
        DV-->>GD: [007] Không tải được dữ liệu chỉnh sửa
        GD-->>NV: [008] Báo lỗi, cho thử lại hoặc về chi tiết
    end
    DV-->>GD: [009] Trả nội dung đã lưu và dữ liệu biểu mẫu
    alt Hồ sơ đang Yêu cầu chỉnh sửa
        GD-->>NV: [010] Hiển thị nội dung, người và thời điểm yêu cầu chỉnh sửa
    else Hồ sơ đang Nháp
        GD-->>NV: [011] Hiển thị nội dung hiện tại để hoàn thiện
    end
    NV->>GD: [012] Sửa thông tin, hạng mục, điều khoản hoặc nội dung
    alt Người dùng hủy chỉnh sửa
        NV->>GD: [013] Chọn Hủy hoặc quay lại
        GD-->>NV: [014] Cảnh báo có nội dung chưa lưu nếu đã thay đổi
        alt Xác nhận bỏ thay đổi
            break Kết thúc không lưu nội dung
                GD-->>NV: [015] Trở về chi tiết, giữ nguyên nội dung đã lưu
            end
        else Tiếp tục chỉnh sửa
            NV->>GD: [016] Đóng cảnh báo và tiếp tục hoàn thiện
        end
    else Tiếp tục lưu hồ sơ
        NV->>GD: [017] Hoàn thiện nội dung cần thay đổi
    end
    opt Bổ sung hoặc loại bỏ tài liệu trong khi chỉnh sửa
        NV->>GD: [018] Chọn thêm tệp mới hoặc xóa tệp đã lưu
        GD->>DV: [019] Yêu cầu thay đổi tài liệu kèm phiên bản và mã chống trùng
        alt Thêm tài liệu
            DV->>DV: [020] Kiểm tra tên, định dạng, kích thước và lưu tệp tạm
        else Xóa tài liệu
            DV->>DV: [021] Xác định mã tài liệu cần bỏ liên kết
        end
        break Tệp không hợp lệ hoặc không lưu được tệp tạm
            DV-->>GD: [022] Từ chối thêm tài liệu
            GD-->>NV: [023] Báo lỗi để chọn lại tệp, không ghi nhận thêm thành công
        end
        DV->>DB: [024] Kiểm tra chống trùng, khóa hồ sơ, đọc owner, trạng thái, phiên bản và đề nghị hủy
        DB-->>DV: [025] Điều kiện ghi và tài liệu thuộc đúng hồ sơ
        break Không được sửa, sai phiên bản hoặc không có tài liệu cần xóa
            DV->>DV: [026] Dọn tệp tạm chưa được liên kết nếu có
            DV-->>GD: [027] Từ chối thay đổi tài liệu, yêu cầu tải lại khi cần
            GD-->>NV: [028] Báo lỗi, giữ dữ liệu đã lưu trước đó
        end
        DV->>DB: [029] Thêm hoặc xóa liên kết tài liệu, tăng phiên bản, lưu nhật ký và kết quả
        break Không thể hoàn tất thay đổi tài liệu
            DV->>DB: [030] Hoàn tác giao dịch tài liệu
            DV->>DV: [031] Dọn tệp tạm nếu chắc chắn chưa được liên kết
            DV-->>GD: [032] Thay đổi tài liệu thất bại
            GD-->>NV: [033] Báo lỗi, không báo thành công
        end
        DB-->>DV: [034] Danh sách tài liệu và phiên bản mới
        DV-->>GD: [035] Xác nhận tài liệu đã được cập nhật
        GD->>GD: [036] Cập nhật phiên bản dùng cho lần lưu nội dung tiếp theo
        GD-->>NV: [037] Hiển thị danh sách tài liệu mới
    end
    NV->>GD: [038] Chọn lưu nội dung
    GD->>GD: [039] Kiểm tra dữ liệu nhập và chặn bấm lưu lặp
    break Thiếu thông tin hoặc dữ liệu không hợp lệ
        GD-->>NV: [040] Chỉ rõ trường lỗi, giữ nội dung để sửa rồi lưu lại
    end
    GD->>DV: [041] Yêu cầu cập nhật nội dung kèm phiên bản đang chỉnh sửa
    DV->>DV: [042] Kiểm tra lại phiên, quyền và dữ liệu đầu vào
    break Phiên, quyền hoặc dữ liệu yêu cầu không hợp lệ
        DV-->>GD: [043] Từ chối cập nhật
        GD-->>NV: [044] Báo lỗi, không ghi nội dung mới
    end
    DV->>DB: [045] Mở giao dịch, khóa hợp đồng trong phạm vi và đọc lại trạng thái
    DB-->>DV: [046] Người phụ trách, trạng thái, phiên bản và đề nghị hủy đang chờ
    alt Không phải Nhân viên Kinh doanh phụ trách
        DV->>DB: [047] Hoàn tác giao dịch
        DV-->>GD: [048] Không đủ quyền chỉnh sửa
        GD-->>NV: [049] Giữ nguyên hồ sơ, kết thúc lần lưu
    else Không còn Nháp hoặc Yêu cầu chỉnh sửa, hoặc có đề nghị hủy chờ
        DV->>DB: [050] Hoàn tác giao dịch
        DV-->>GD: [051] Trạng thái hiện tại không cho phép sửa
        GD-->>NV: [052] Yêu cầu tải lại hồ sơ
    else Phiên bản đã thay đổi
        DV->>DB: [053] Hoàn tác giao dịch
        DV-->>GD: [054] Xung đột cập nhật
        GD-->>NV: [055] Không ghi đè, yêu cầu tải dữ liệu mới nhất
    else Đủ quyền, đúng trạng thái và phiên bản
        DV->>DB: [056] Khóa và đọc khách hàng, dịch vụ, khu vực tham chiếu
        DB-->>DV: [057] Dữ liệu tham chiếu mới nhất
        break Khách hàng hoặc khu vực không còn hợp lệ
            DV->>DB: [058] Hoàn tác giao dịch
            DV-->>GD: [059] Chỉ rõ khách hàng hoặc hạng mục cần sửa
            GD-->>NV: [060] Giữ nội dung đang nhập để hoàn thiện lại
        end
        DV->>DB: [061] Cập nhật nội dung và hạng mục, tăng phiên bản, ghi nhật ký thay đổi
        break Không lưu được đầy đủ thay đổi
            DB-->>DV: [062] Lỗi ghi dữ liệu
            DV->>DB: [063] Hoàn tác giao dịch nội dung
            DV-->>GD: [064] Cập nhật thất bại
            GD-->>NV: [065] Báo lỗi, cho thử lại hoặc kết thúc
        end
        DV->>DB: [066] Hoàn tất giao dịch nội dung
        DB-->>DV: [067] Hồ sơ đã cập nhật, giữ nguyên trạng thái
        DV-->>GD: [068] Xác nhận thành công và trả phiên bản mới
        GD-->>NV: [069] Trở về chi tiết, hiển thị nội dung mới và lịch sử thay đổi
    end
```

Tệp đã lưu bằng yêu cầu riêng vẫn được giữ khi bỏ thay đổi nội dung hoặc lưu nội dung thất bại. Xóa liên kết không đồng nghĩa xóa tệp vật lý. Lưu chỉnh sửa không tự trình duyệt lại.

## 4. SYS-CTR-05 · Hủy hồ sơ Nháp

Nguồn: US-CTR-18. Hủy chuyển `Draft` sang `Cancelled`, không xóa vật lý hồ sơ. Lý do là văn bản tự do, bắt buộc, tối đa 4.000 ký tự.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title SYS-CTR-05 · Hủy hồ sơ Nháp
    actor NV as Nhân viên Kinh doanh
    participant GD@{ "type": "boundary" } as Giao diện chi tiết hợp đồng
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    NV->>GD: [001] Mở chi tiết hợp đồng Nháp do mình phụ trách
    GD->>DV: [002] Yêu cầu thông tin hồ sơ bằng phiên đang dùng
    DV->>DB: [003] Kiểm tra quyền, phạm vi và truy xuất hồ sơ
    DB-->>DV: [004] Hồ sơ, trạng thái, người phụ trách và phiên bản
    break Không tìm thấy, không được xem hoặc không tải được hồ sơ
        DV-->>GD: [005] Không thể cung cấp hồ sơ
        GD-->>NV: [006] Báo lỗi, không cho thực hiện hủy
    end
    DV-->>GD: [007] Chi tiết hợp đồng hiện tại
    GD-->>NV: [008] Hiển thị hồ sơ và thao tác hủy nếu được phép
    NV->>GD: [009] Chọn Hủy hồ sơ
    GD-->>NV: [010] Hiện mã, tên, cảnh báo không thể tiếp tục sửa hoặc trình và ô lý do
    alt Không xác nhận hoặc muốn xem lại hồ sơ
        NV->>GD: [011] Chọn Không hoặc đóng hộp thoại
        break Kết thúc không hủy
            GD-->>NV: [012] Trở lại chi tiết, giữ nguyên trạng thái và phiên bản
        end
    else Tiếp tục hủy
        NV->>GD: [013] Nhập lý do và chọn Xác nhận hủy
    end
    break Lý do rỗng hoặc chỉ có khoảng trắng
        GD-->>NV: [014] Yêu cầu bổ sung lý do rồi xác nhận lại
    end
    GD->>DV: [015] Yêu cầu hủy kèm lý do, phiên bản và mã chống xử lý trùng
    DV->>DV: [016] Kiểm tra phiên, quyền ghi, lý do và mã yêu cầu
    break Phiên, quyền hoặc lý do không hợp lệ
        DV-->>GD: [017] Từ chối hủy, trả nguyên nhân
        GD-->>NV: [018] Báo lỗi, không đổi hồ sơ
    end
    DV->>DB: [019] Mở giao dịch, tra cứu mã yêu cầu và khóa hồ sơ trong phạm vi
    DB-->>DV: [020] Kết quả chống trùng và hồ sơ mới nhất
    alt Yêu cầu hủy đã được xử lý với cùng nội dung
        DV->>DB: [021] Kiểm tra lại phạm vi và đọc kết quả đã lưu
        DB-->>DV: [022] Kết quả còn được phép xem
        DV-->>GD: [023] Trả kết quả trước đó, không hủy thêm lần nữa
        GD-->>NV: [024] Hiển thị hồ sơ đã hủy và dấu vết lần hủy ban đầu
    else Mã yêu cầu cũ nhưng nội dung khác
        DV-->>GD: [025] Từ chối do xung đột yêu cầu
        GD-->>NV: [026] Yêu cầu kiểm tra lại kết quả đã ghi nhận
    else Không phải Nhân viên Kinh doanh phụ trách
        DV->>DB: [027] Hoàn tác giao dịch
        DV-->>GD: [028] Không đủ quyền hủy
        GD-->>NV: [029] Giữ nguyên hồ sơ, thông báo từ chối
    else Hồ sơ không còn Nháp hoặc phiên bản đã thay đổi
        DV->>DB: [030] Hoàn tác giao dịch
        DV-->>GD: [031] Trạng thái không cho phép hủy Nháp hoặc xung đột phiên bản
        GD-->>NV: [032] Yêu cầu tải lại, không ghi nhận lần hủy mới
    else Đủ điều kiện hủy
        DV->>DB: [033] Chuyển Cancelled, tăng phiên bản, lưu lý do, người hủy, thời điểm và nhật ký
        break Không thể hoàn tất cập nhật trạng thái hoặc nhật ký
            DB-->>DV: [034] Lỗi ghi dữ liệu
            DV->>DB: [035] Hoàn tác toàn bộ giao dịch hủy
            DV-->>GD: [036] Hủy thất bại
            GD-->>NV: [037] Báo lỗi, không hiển thị hủy thành công
        end
        DV->>DB: [038] Lưu kết quả chống trùng và hoàn tất giao dịch
        DB-->>DV: [039] Hồ sơ Cancelled đã được lưu
        DV-->>GD: [040] Xác nhận hủy thành công
        GD-->>NV: [041] Thông báo thành công và trở về danh sách
    end
```

## 5. SYS-CTR-06 · Xem chi tiết hợp đồng

Nguồn: US-CTR-02 AC-05. Chi tiết, tài liệu và thao tác khả dụng đều theo quyền. Hồ sơ không tồn tại và ngoài phạm vi cùng được trả về như hồ sơ không tìm thấy.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title SYS-CTR-06 · Xem chi tiết hợp đồng
    actor ND as Người dùng
    participant GD@{ "type": "boundary" } as Giao diện chi tiết hợp đồng
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    alt Mở từ danh sách hợp đồng
        ND->>GD: [001] Chọn một hợp đồng trong danh sách
    else Mở bằng đường dẫn trực tiếp
        ND->>GD: [002] Truy cập đường dẫn chi tiết hợp đồng
    end
    GD->>DV: [003] Yêu cầu chi tiết hồ sơ bằng phiên đang dùng
    DV->>DB: [004] Kiểm tra tài khoản, quyền và phạm vi truy cập hợp đồng
    DB-->>DV: [005] Thông tin quyền và hồ sơ trong phạm vi nếu có
    break Phiên không hợp lệ hoặc không có quyền xem phân hệ
        DV-->>GD: [006] Từ chối truy cập
        GD-->>ND: [007] Báo không đủ quyền hoặc yêu cầu đăng nhập lại
    end
    break Hợp đồng không tồn tại hoặc nằm ngoài phạm vi
        DV-->>GD: [008] Không tìm thấy hồ sơ được phép truy cập
        GD-->>ND: [009] Không hiển thị nội dung, cho quay về danh sách
    end
    DV->>DB: [010] Đọc khách hàng, người phụ trách, nội dung, hạng mục, tài liệu và lịch sử hiện có
    break Không thể truy xuất đầy đủ chi tiết
        DB-->>DV: [011] Lỗi truy xuất
        DV-->>GD: [012] Không tải được chi tiết hợp đồng
        GD-->>ND: [013] Báo lỗi, cho thử lại hoặc về danh sách
    end
    DB-->>DV: [014] Dữ liệu chi tiết hồ sơ
    DV->>DV: [015] Giới hạn ý kiến Pháp chế theo vai trò, dùng tên lịch sử từ nhật ký
    DV-->>GD: [016] Trả chi tiết được phép xem và trạng thái hiện tại
    GD-->>ND: [017] Hiện hồ sơ, khách hàng, hiệu lực, giá trị, dịch vụ, khu vực và điều khoản
    alt Chưa có tài liệu đính kèm
        GD-->>ND: [018] Hiển thị chưa có tài liệu, giữ các thông tin khác
    else Có tài liệu đính kèm
        GD-->>ND: [019] Hiển thị danh sách tên và thông tin tài liệu
        opt Người dùng chọn tải một tài liệu
            ND->>GD: [020] Chọn tài liệu cần tải
            GD->>DV: [021] Yêu cầu tải tài liệu thuộc hợp đồng
            DV->>DB: [022] Kiểm tra lại quyền, phạm vi và liên kết tài liệu với hồ sơ
            DB-->>DV: [023] Tài liệu được phép tải hoặc không có dữ liệu phù hợp
            alt Không còn quyền hoặc không tìm thấy tài liệu thuộc hồ sơ
                DV-->>GD: [024] Không tìm thấy tài liệu được phép truy cập
                GD-->>ND: [025] Báo lỗi, không tải dữ liệu ngoài quyền
            else Có tài liệu trong phạm vi
                DV->>DV: [026] Mở tệp vật lý theo khóa lưu trữ
                alt Tệp vật lý không tồn tại hoặc khóa không hợp lệ
                    DV-->>GD: [027] Tài liệu không khả dụng
                    GD-->>ND: [028] Báo không thể tải tệp, vẫn cho xem hồ sơ
                else Đọc được tệp
                    DV-->>GD: [029] Trả nội dung tệp và tên tải xuống
                    GD-->>ND: [030] Tải tài liệu về máy
                end
            end
        end
    end
    alt Hồ sơ chưa từng trình duyệt
        GD-->>ND: [031] Hiện trạng thái Nháp, không dựng quy trình chưa khởi tạo
    else Có thông tin xử lý hoặc yêu cầu chỉnh sửa
        GD-->>ND: [032] Hiển thị thông tin hiện có trong phạm vi được xem
    end
    alt Chỉ có quyền xem hoặc trạng thái không cho phép ghi
        GD-->>ND: [033] Không hiển thị thao tác sửa, hủy hoặc quản lý tệp ngoài quyền
    else Có quyền và đủ điều kiện thao tác
        GD-->>ND: [034] Hiển thị chức năng phù hợp với người dùng và trạng thái
    end
    ND->>GD: [035] Quay về danh sách hoặc kết thúc xem
    GD-->>ND: [036] Kết thúc, không thay đổi dữ liệu hoặc phiên bản hợp đồng
```

## 6. US-CTR-19 · Đề nghị và quyết định hủy hồ sơ chưa ký

Chưa có mã SYS riêng trong đặc tả được cung cấp. Nhân viên phụ trách lập đề nghị, Trưởng phòng Kinh doanh được giao quyết định trước, BGĐ quyết định tiếp nếu hợp đồng đã `Approved` lúc lập đề nghị.

```mermaid
%%{init: {"theme":"base","themeVariables":{"fontFamily":"Arial","fontSize":"13px","primaryColor":"#eeeeee","primaryTextColor":"#111111","primaryBorderColor":"#777777","lineColor":"#777777","actorBkg":"#eeeeee","actorBorder":"#777777","actorTextColor":"#111111","actorLineColor":"#999999","signalColor":"#444444","signalTextColor":"#111111","labelBoxBkgColor":"#ffffff","labelBoxBorderColor":"#444444","labelTextColor":"#111111","loopTextColor":"#111111"},"themeCSS":".actor-line{stroke-dasharray:5 5;} .loopLine{stroke-dasharray:none;} .titleText{font-weight:700;} .labelText,.loopText{font-weight:600;}","sequence":{"mirrorActors":false,"actorMargin":120,"width":200,"messageMargin":16,"actorFontSize":13,"messageFontSize":13,"noteFontSize":13,"messageAlign":"left","wrap":true}}}%%
sequenceDiagram
    title US-CTR-19 · Đề nghị và quyết định hủy hồ sơ chưa ký
    actor NV as Nhân viên Kinh doanh
    actor QD as Người được giao quyết định
    participant GD@{ "type": "boundary" } as Giao diện đề nghị hủy
    participant DV@{ "type": "control" } as Dịch vụ quản lý hợp đồng
    participant DB@{ "type": "database" } as Cơ sở dữ liệu

    NV->>GD: [001] Mở chi tiết hợp đồng và chọn Đề nghị hủy
    GD->>DV: [002] Yêu cầu thông tin hợp đồng và các đề nghị hiện có
    DV->>DB: [003] Kiểm tra quyền, phạm vi và đọc hồ sơ
    DB-->>DV: [004] Hồ sơ, người phụ trách, trạng thái và đề nghị hiện có
    break Không được xem, không tải được hoặc không đủ điều kiện mở đề nghị
        DV-->>GD: [005] Không thể cung cấp thao tác đề nghị hủy
        GD-->>NV: [006] Báo nguyên nhân, không tạo đề nghị
    end
    DV-->>GD: [007] Thông tin hồ sơ hiện tại
    GD-->>NV: [008] Hiện bên đề nghị, lý do, Đóng và Xác nhận
    alt Không tiếp tục lập đề nghị
        NV->>GD: [009] Chọn Đóng
        break Kết thúc chưa gửi
            GD-->>NV: [010] Giữ nguyên hợp đồng, không phát sinh đề nghị
        end
    else Tiếp tục gửi đề nghị
        NV->>GD: [011] Chọn Công ty ABC hoặc Khách hàng, nhập lý do và xác nhận
    end
    break Chưa nhập lý do
        GD-->>NV: [012] Yêu cầu bổ sung lý do rồi xác nhận lại
    end
    GD->>DV: [013] Yêu cầu lập đề nghị kèm phiên bản hợp đồng và mã chống trùng
    DV->>DV: [014] Kiểm tra phiên, quyền ghi, bên đề nghị, lý do và mã yêu cầu
    break Phiên, quyền hoặc dữ liệu yêu cầu không hợp lệ
        DV-->>GD: [015] Từ chối lập đề nghị
        GD-->>NV: [016] Báo lỗi, giữ nội dung để chỉnh lại khi phù hợp
    end
    DV->>DB: [017] Kiểm tra chống trùng, mở giao dịch, khóa và đọc lại hợp đồng
    DB-->>DV: [018] Kết quả chống trùng, trạng thái, phiên bản, chữ ký và đề nghị chờ
    break Cùng mã yêu cầu nhưng nội dung khác
        DV-->>GD: [019] Xung đột yêu cầu
        GD-->>NV: [020] Yêu cầu kiểm tra kết quả trước khi tiếp tục
    end
    alt Cùng yêu cầu đã được ghi nhận
        DV->>DB: [021] Kiểm tra lại phạm vi và đọc kết quả đề nghị đã lưu
        DB-->>DV: [022] Hồ sơ và đề nghị được phép xem
        DV-->>GD: [023] Trả kết quả trước đó, không tạo đề nghị hoặc thông báo trùng
    else Lập đề nghị mới
        DV->>DV: [024] Kiểm tra đúng người phụ trách, đúng phiên bản, chưa ký và không có đề nghị chờ
        break Sai người phụ trách, đã ký, sai phiên bản, trùng đề nghị hoặc trạng thái không cho phép
            DV->>DB: [025] Hoàn tác giao dịch
            DV-->>GD: [026] Từ chối lập đề nghị, trả nguyên nhân
            GD-->>NV: [027] Giữ hợp đồng và danh sách đề nghị đã lưu trước đó
        end
        DV->>DB: [028] Xác định Trưởng phòng Kinh doanh và BGĐ phù hợp nếu cần
        DB-->>DV: [029] Người quyết định Hoạt động theo phòng và vai trò
        break Thiếu người quyết định phù hợp hoặc người đề nghị tự được giao quyết định
            DV->>DB: [030] Hoàn tác giao dịch
            DV-->>GD: [031] Chưa xác định được người có thẩm quyền
            GD-->>NV: [032] Báo lỗi, không tạo đề nghị thiếu cấp quyết định
        end
        DV->>DB: [033] Lưu pending-sales, chụp trạng thái, phiên bản, assignee, ghi thông báo và nhật ký
        break Không thể lưu đầy đủ đề nghị
            DB-->>DV: [034] Lỗi ghi dữ liệu
            DV->>DB: [035] Hoàn tác giao dịch đề nghị
            DV-->>GD: [036] Gửi đề nghị thất bại
            GD-->>NV: [037] Báo lỗi, cho thử lại cùng yêu cầu
        end
        DV->>DB: [038] Lưu kết quả chống trùng và hoàn tất giao dịch
        DB-->>DV: [039] Đề nghị đã lưu, hợp đồng chưa đổi trạng thái hoặc phiên bản
        DV-->>GD: [040] Xác nhận gửi đề nghị thành công
    end
    GD-->>NV: [041] Hiện đề nghị chờ Kinh doanh, khóa sửa nội dung và tài liệu khi đang chờ
    loop Mỗi cấp được giao, đến khi có kết quả cuối hoặc dừng chờ xử lý
        QD->>GD: [042] Mở hợp đồng có đề nghị được giao
        GD->>DV: [043] Yêu cầu xem hồ sơ và đề nghị bằng phiên người quyết định
        DV->>DB: [044] Kiểm tra quyền và đọc lại đề nghị trong phạm vi
        DB-->>DV: [045] Hồ sơ, đề nghị, assignee và quyết định các cấp trước
        break Không được xem hoặc không tải được đề nghị
            DV-->>GD: [046] Không thể cung cấp đề nghị
            GD-->>QD: [047] Báo lỗi, cho thử lại hoặc kết thúc
        end
        DV-->>GD: [048] Nội dung đề nghị và thông tin giao việc
        GD-->>QD: [049] Hiện Xem xét đề nghị nếu có quyền và đúng người được giao
        QD->>GD: [050] Chọn xem xét đề nghị
        GD-->>QD: [051] Hiện chấp thuận, không chấp thuận và ô lý do
        alt Đóng hộp thoại, chưa quyết định
            QD->>GD: [052] Chọn Đóng
            break Dừng ở cấp hiện tại
                GD-->>QD: [053] Giữ đề nghị đang chờ, không ghi quyết định
            end
        else Không chấp thuận
            QD->>GD: [054] Chọn không chấp thuận, nhập lý do và xác nhận
        else Chấp thuận
            QD->>GD: [055] Chọn chấp thuận, nhập ghi chú nếu có và xác nhận
        end
        break Không chấp thuận nhưng thiếu lý do
            GD-->>QD: [056] Yêu cầu nhập lý do rồi xác nhận lại
        end
        GD->>DV: [057] Yêu cầu ghi quyết định kèm phiên bản đề nghị và mã chống trùng
        DV->>DV: [058] Kiểm tra lại phiên, quyền quyết định và dữ liệu
        break Phiên, quyền hoặc lý do không hợp lệ
            DV-->>GD: [059] Từ chối ghi quyết định
            GD-->>QD: [060] Báo lỗi, chưa ghi nhận quyết định mới
        end
        DV->>DB: [061] Kiểm tra chống trùng, khóa hợp đồng và đề nghị, đọc dữ liệu mới nhất
        DB-->>DV: [062] Kết quả yêu cầu trước, trạng thái, assignee và phiên bản
        alt Quyết định cùng mã và nội dung đã được xử lý
            DV->>DB: [063] Kiểm tra lại phạm vi và đọc kết quả đã lưu
            DB-->>DV: [064] Kết quả được phép xem
            DV-->>GD: [065] Trả quyết định đã ghi nhận, không thực hiện lại
        else Quyết định mới hoặc yêu cầu không hợp lệ
            DV->>DV: [066] Kiểm tra assignee, vai trò, phòng quản lý, bước đang chờ và các phiên bản
            break Mã trùng khác nội dung, sai assignee, đã xử lý, mất phạm vi hoặc xung đột
                DV->>DB: [067] Hoàn tác giao dịch nếu đã mở
                DV-->>GD: [068] Không chấp nhận quyết định, trả nguyên nhân
                GD-->>QD: [069] Báo lỗi, yêu cầu tải lại khi cần
            end
            alt Không chấp thuận tại Kinh doanh hoặc BGĐ
                DV->>DB: [070] Lưu rejected, lý do, người, thời điểm quyết định, tăng phiên bản đề nghị
                DV->>DV: [071] Giữ nguyên trạng thái và phiên bản hợp đồng
            else Kinh doanh chấp thuận, hợp đồng gốc đã Approved
                DV->>DB: [072] Lưu quyết định Kinh doanh, chuyển pending-board, thông báo BGĐ được giao
                DV->>DV: [073] Giữ hợp đồng Approved, chuyển sang cấp BGĐ ở lượt xử lý tiếp
            else Chấp thuận tại cấp quyết định cuối
                DV->>DB: [074] Kiểm tra lại chữ ký và khóa phiên ký đang chạy nếu có
                DB-->>DV: [075] Trạng thái ký hiện tại
                break Đã có chữ ký hoặc phiên ký đang chạy
                    DV->>DB: [076] Hoàn tác giao dịch quyết định
                    DV-->>GD: [077] Chưa thể hoàn tất hủy, cần xử lý trạng thái ký
                    GD-->>QD: [078] Giữ đề nghị chờ tại cấp hiện tại, không tự dừng ký
                end
                DV->>DB: [079] Lưu approved, chuyển hợp đồng Cancelled, lưu người, thời điểm, lý do hủy, tăng phiên bản
                DV->>DB: [080] Kết thúc lượt duyệt Running thành Withdrawn, thông báo người đang xử lý dừng việc
            end
            opt Đề nghị đã approved hoặc rejected
                DV->>DB: [081] Ghi thông báo cho người phụ trách và bản ghi gửi kết quả cho khách hàng
            end
            DV->>DB: [082] Lưu nhật ký quyết định và kết quả chống trùng
            break Không ghi được đầy đủ quyết định và các tác động liên quan
                DB-->>DV: [083] Lỗi ghi dữ liệu
                DV->>DB: [084] Hoàn tác toàn bộ quyết định và tác động của lần xử lý này
                DV-->>GD: [085] Quyết định chưa được ghi nhận thành công
                GD-->>QD: [086] Báo lỗi, cho kiểm tra và thử lại cùng yêu cầu
            end
            DV->>DB: [087] Hoàn tất giao dịch quyết định
            DB-->>DV: [088] Hồ sơ và đề nghị đã được cập nhật
            DV-->>GD: [089] Xác nhận quyết định thành công
        end
        GD-->>QD: [090] Hiển thị kết quả hiện tại của đề nghị và hợp đồng
    end
    NV->>GD: [091] Mở lại hồ sơ để xem kết quả đề nghị
    GD->>DV: [092] Yêu cầu trạng thái mới nhất trong phạm vi được xem
    DV->>DB: [093] Đọc hợp đồng, đề nghị và dấu vết quyết định
    DB-->>DV: [094] Kết quả hiện tại
    DV-->>GD: [095] Chi tiết được phép xem
    alt Đề nghị được chấp thuận cuối cùng
        GD-->>NV: [096] Hiện Cancelled, lý do, người, thời điểm hủy và các quyết định
    else Đề nghị bị từ chối
        GD-->>NV: [097] Hiện lý do từ chối, hợp đồng giữ nguyên trạng thái
    else Đề nghị còn chờ xử lý
        GD-->>NV: [098] Hiện cấp đang chờ và người được giao, chưa báo hủy thành công
    end
```

Thông báo khách hàng hiện mới ghi vào `contract_delivery`: có email là `Pending`, thiếu email là `Failed`, không khẳng định đã gửi email. Phiên ký đang chạy làm quyết định hủy cuối bị chặn, không có thao tác tự dừng dịch vụ ký.

## Ghi chú đối chiếu

- `break` kết thúc lần thực hiện đang xét. Sửa dữ liệu hoặc thử lại là quay lại bước tương ứng, không chạy tiếp xuống nhánh thành công sau khi bị từ chối.
- Các số bước bắt đầu từ `[001]` trong từng sơ đồ, không dùng `autonumber` để tránh hai hệ số.
- Ký hiệu giao diện, dịch vụ và cơ sở dữ liệu dùng participant `boundary`, `control`, `database`. Cần trình xem Mermaid hỗ trợ khai báo participant mở rộng để hiển thị đúng hình dạng.
- Thao tác ghi luôn kiểm tra quyền ở backend. Nút bị ẩn không thay thế kiểm tra người phụ trách, assignee, trạng thái hoặc phiên bản.
- Với thao tác tệp gửi lặp cùng nội dung và mã yêu cầu, dịch vụ trả kết quả đã lưu, bỏ tệp tạm mới và không thêm/xóa liên kết lần nữa. Nếu không chắc giao dịch đã commit hay chưa, dịch vụ giữ tệp để tránh mất tài liệu có thể đã được liên kết.
- Các lỗi không có dữ liệu phù hợp trong phạm vi được biểu diễn là không tìm thấy, không tiết lộ hồ sơ ngoài quyền.

Nguồn đối chiếu: [ContractsController](../../../../backend/src/QTKD.Api/Controllers/Contracts/ContractsController.cs), [ContractManagementService](../../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractManagementService.cs), [ContractCancellationService](../../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractCancellationService.cs), [ContractFileService](../../../../backend/src/QTKD.Application/Features/Contracts/Services/ContractFileService.cs) và [ContractRepository](../../../../backend/src/QTKD.Infrastructure/Repositories/ContractRepository.cs).
