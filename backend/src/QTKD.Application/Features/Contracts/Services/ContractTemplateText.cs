namespace QTKD.Application.Features.Contracts;

internal static class ContractTemplateText
{
    public static readonly string LogisticsServices = """
        Điều 1. Đối tượng và phạm vi dịch vụ
        1.1. Bên A cung cấp cho Bên B các dịch vụ logistics và khai thác cảng ghi tại danh mục dịch vụ của hợp đồng này.
        1.2. Khu vực khai thác, đơn vị tính và khối lượng dự kiến theo danh mục dịch vụ; khối lượng thanh toán là sản lượng thực tế được hai bên xác nhận theo từng kỳ.

        Điều 2. Thời hạn hợp đồng
        2.1. Hợp đồng có hiệu lực theo thời hạn ghi trong hồ sơ, kể từ ngày bắt đầu đến hết ngày kết thúc.
        2.2. Chậm nhất 30 ngày trước ngày kết thúc, hai bên trao đổi về việc gia hạn. Việc gia hạn được lập thành phụ lục hợp đồng.

        Điều 3. Đơn giá và giá trị hợp đồng
        3.1. Đơn giá theo bảng giá đính kèm đã được Bên B đồng ý, chưa bao gồm thuế giá trị gia tăng.
        3.2. Mọi thay đổi đơn giá phải được hai bên thống nhất bằng văn bản trước khi áp dụng.

        Điều 4. Xác nhận sản lượng và thanh toán
        4.1. Sản lượng được tổng hợp theo tháng dương lịch, căn cứ chứng từ khai thác có xác nhận.
        4.2. Bên A gửi bảng thanh toán kèm sản lượng để Bên B đối chiếu. Bên B phản hồi trong 05 ngày làm việc kể từ ngày nhận.
        4.3. Bên B thanh toán bằng chuyển khoản theo điều khoản thanh toán ghi trong hồ sơ.

        Điều 5. Quyền và nghĩa vụ của Bên A
        5.1. Bố trí nhân lực, thiết bị và mặt bằng đáp ứng yêu cầu dịch vụ đã thỏa thuận.
        5.2. Bảo quản hàng hóa trong thời gian hàng hóa thuộc phạm vi quản lý của Bên A.
        5.3. Thông báo kịp thời cho Bên B về sự cố ảnh hưởng đến hàng hóa hoặc tiến độ.

        Điều 6. Quyền và nghĩa vụ của Bên B
        6.1. Cung cấp đầy đủ, chính xác thông tin và chứng từ hàng hóa trước khi sử dụng dịch vụ.
        6.2. Tuân thủ quy định về an toàn, an ninh và môi trường tại khu vực khai thác.
        6.3. Thanh toán đúng hạn các khoản đã được xác nhận.

        Điều 7. Vi phạm và bồi thường
        7.1. Bên vi phạm nghĩa vụ phải bồi thường thiệt hại thực tế, trực tiếp phát sinh do hành vi vi phạm.
        7.2. Mức phạt vi phạm do hai bên thỏa thuận nhưng không vượt quá 8% giá trị phần nghĩa vụ bị vi phạm.

        Điều 8. Bất khả kháng
        Bên bị ảnh hưởng bởi sự kiện bất khả kháng được miễn trách nhiệm trong phạm vi bị ảnh hưởng, với điều kiện thông báo cho bên kia trong 48 giờ và áp dụng các biện pháp khắc phục cần thiết.

        Điều 9. Chấm dứt hợp đồng
        9.1. Hợp đồng chấm dứt khi hết thời hạn, khi hai bên thỏa thuận hoặc khi một bên vi phạm nghiêm trọng nghĩa vụ mà không khắc phục.
        9.2. Bên đề nghị chấm dứt trước thời hạn thông báo bằng văn bản ít nhất 30 ngày. Hai bên đối soát sản lượng và công nợ trước khi lập biên bản chấm dứt.

        Điều 10. Bảo mật và giải quyết tranh chấp
        10.1. Hai bên bảo mật thông tin thương mại phát sinh từ hợp đồng, trừ trường hợp pháp luật có quy định khác.
        10.2. Tranh chấp được ưu tiên giải quyết bằng thương lượng; nếu không đạt thỏa thuận, tranh chấp được đưa ra tòa án có thẩm quyền.
        """.ReplaceLineEndings("\n");
}
