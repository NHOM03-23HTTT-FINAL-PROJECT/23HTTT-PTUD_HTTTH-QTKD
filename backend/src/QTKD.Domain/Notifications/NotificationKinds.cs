using System.Text.RegularExpressions;

namespace QTKD.Domain.Notifications;

/// <summary>
/// Message templates and the notification kind read back from them. The kind is not stored: it is
/// derived from the content, so every producer must build content through these templates.
/// The kind is a display label only; which screen and actions to show is decided by the record's current state.
/// </summary>
public static partial class NotificationKinds
{
    public const string General = "General";
    public const string ReviewAssigned = "ReviewAssigned";
    public const string ReviewAssignmentRequired = "ReviewAssignmentRequired";
    public const string AssignmentRevoked = "AssignmentRevoked";
    public const string ReviewRequired = "ReviewRequired";
    public const string ApprovalResult = "ApprovalResult";
    public const string RevisionRequested = "RevisionRequested";
    public const string SigningAssigned = "SigningAssigned";
    public const string SigningReady = "SigningReady";
    public const string SigningDeclined = "SigningDeclined";
    public const string SigningInvited = "SigningInvited";
    public const string SigningCompleted = "SigningCompleted";
    public const string PriceListOfficial = "PriceListOfficial";

    public static string SigningAssignedMessage(string code, string title) => $"Bạn được chọn ký hồ sơ {code}: {title}. Hồ sơ đã vào hàng chờ ký của bạn; khách hàng ký trước.";
    public static string SigningDeclinedMessage(string code, string title, string reason) => $"Khách hàng từ chối ký hồ sơ {code}: {title}. Lý do: {reason}";
    public static string SigningInvitedMessage(string code, string title) =>
        $"Đã gửi khách hàng ký hồ sơ {code}: {title}. Ban Giám đốc đã ký; khách hàng xem văn bản kèm bảng giá và ký trên trang ký.";
    public static string SigningCompletedMessage(string code, string title, bool priced) =>
        $"Khách hàng đã ký hồ sơ {code}: {title}. Hồ sơ đã hoàn tất ký" + (priced ? "; bảng giá đi kèm đã được gửi Kế toán trưởng." : ".");
    public static string PriceListOfficialMessage(string code, int version, string document, DateOnly from, DateOnly to) =>
        $"Bảng giá chính thức {code} · phiên bản {version} kèm hồ sơ {document} đã được hai bên ký. Áp dụng từ {from:dd/MM/yyyy} đến {to:dd/MM/yyyy}.";
    public static string SigningReadyMessage(string code, string title) => $"Hồ sơ sẵn sàng để bạn ký: {code}: {title}. Khách hàng đã ký; vui lòng mở hàng chờ ký để hoàn tất.";
    public const string CoordinationRequested = "CoordinationRequested";
    public const string CoordinationReplied = "CoordinationReplied";
    public const string AreaStatusChanged = "AreaStatusChanged";
    public const string ContractAreaRequired = "ContractAreaRequired";
    public const string ContractAreaAssigned = "ContractAreaAssigned";
    public const string CancellationRequest = "CancellationRequest";
    public const string ContractExit = "ContractExit";
    public const string SupplementRequested = "SupplementRequested";
    public const string VolumeReconciliation = "VolumeReconciliation";
    public const string PaymentRevision = "PaymentRevision";

    private const string CoordinationRequestPrefix = "Bạn có yêu cầu phối hợp cho hồ sơ ";
    private const string CoordinationReplyPrefix = "Bạn có phản hồi phối hợp cho hồ sơ ";
    private const string CancellationPrefix = "Đề nghị hủy ";
    private const string ContractAreaRequiredPrefix = "Cần gán khu vực thực hiện cho ";
    private const string ContractAreaAssignedPrefix = "Đã gán khu vực thực hiện cho ";
    private const string ContractExitPrefix = "Hồ sơ hủy ngang/chấm dứt ";
    private const string SupplementPrefix = "Đề nghị bổ sung hồ sơ ";
    private const string VolumePrefix = "Đối soát sản lượng ";
    private const string PaymentRevisionPrefix = "Yêu cầu chỉnh sửa bảng thanh toán ";

    public static string VolumeRequested(string code, string period, string by) =>
        $"{VolumePrefix}{code}: {by} đề nghị xác nhận sản lượng kỳ {period}.";
    public static string VolumeConfirmed(string code, string by, int revision) =>
        $"{VolumePrefix}{code}: {by} đã xác nhận sản lượng phiên bản v{revision}.";
    public static string VolumeDiscrepancy(string code, string by, string note) =>
        $"{VolumePrefix}{code}: {by} báo sai lệch sản lượng. Ghi chú: {note}";
    public static string PaymentRevisionSubmitted(string code, string by, string reason) =>
        $"{PaymentRevisionPrefix}{code} từ {by} chờ Giám đốc duyệt. Lý do: {reason}";
    public static string PaymentRevisionPaused(string code) =>
        $"{PaymentRevisionPrefix}{code} đang chờ Giám đốc duyệt; việc duyệt, ký và phát hành bảng tạm dừng.";
    public static string PaymentRevisionWithdrawn(string code, string by, string reason) =>
        $"{PaymentRevisionPrefix}{code} đã được {by} rút. Lý do: {reason}";
    public static string PaymentRevisionApproved(string code, string comment) =>
        $"{PaymentRevisionPrefix}{code} đã được Giám đốc duyệt; bảng chuyển sang Yêu cầu sửa để chỉnh sửa. Ý kiến: {comment}";
    public static string PaymentRevisionAdjust(string code, string comment) =>
        $"{PaymentRevisionPrefix}{code} đã được Giám đốc duyệt; nội dung đã ký giữ nguyên, hãy lập bảng điều chỉnh. Ý kiến: {comment}";
    public static string PaymentRevisionStopped(string code) =>
        $"{PaymentRevisionPrefix}{code} đã được Giám đốc duyệt; lượt duyệt bảng dừng lại.";
    public static string PaymentRevisionRejected(string code, string comment) =>
        $"{PaymentRevisionPrefix}{code} không được Giám đốc duyệt; bảng giữ nguyên trạng thái. Ý kiến: {comment}";
    public static string PaymentRevisionClosed(string code, string status) =>
        $"{PaymentRevisionPrefix}{code} đã đóng vì bảng đã {status}; bảng không thay đổi.";
    public static string AreaSuspended(string area, string since) => $"Khu vực {area} đã tạm ngưng từ {since}.";
    public static string AreaReopened(string area, string since) => $"Khu vực {area} đã mở lại hoạt động từ {since}.";
    public static string AreaRequired(string code, string title) => $"{ContractAreaRequiredPrefix}{code}: {title}.";
    public static string AreaAssigned(string code, string by, string areas) => $"{ContractAreaAssignedPrefix}{code}: {areas}. Người gán: {by}.";
    public static string Assigned(string stepLabel, string title) => $"Bạn được phân công {stepLabel} hồ sơ {title}.";
    public static string AssignmentRequired(string stepLabel, string title) => $"Cần phân công {stepLabel} hồ sơ {title}.";
    public static string Revoked(string stepLabel, string title) => $"Bạn không còn được phân công {stepLabel} hồ sơ {title}.";
    public static string Decision(string title, string status, string? comment) => $"Hồ sơ {title}: {status}. {comment}";
    public static string CoordinationRequest(string code) => $"{CoordinationRequestPrefix}{code}.";
    public static string CoordinationReply(string code) => $"{CoordinationReplyPrefix}{code}.";
    public static string ContractExitMessage(string code, string message) => $"{ContractExitPrefix}{code}: {message}";
    public static string CancellationSubmitted(string code, string reason) => $"{CancellationPrefix}{code} chờ Trưởng phòng Kinh doanh xem xét. Lý do: {reason}";
    public static string SupplementRequest(string code, string by, string content) => $"{SupplementPrefix}{code} từ {by}: {content}";
    public static string CancellationForwarded(string code) => $"{CancellationPrefix}{code} chờ Ban Giám đốc quyết định.";
    public static string PaymentCancellationSubmitted(string code, string reason) => $"{CancellationPrefix}{code} chờ Ban Giám đốc quyết định. Lý do: {reason}";
    public static string CancellationDecided(string code, bool approved, string reason)
    {
        var result = approved ? "đã được chấp thuận" : "không được chấp thuận";
        return $"{CancellationPrefix}{code} {result}." + (reason.Length == 0 ? "" : $" Ý kiến: {reason}");
    }

    public static string RenewalSubmitted(string proposal, string contract, string customer) =>
        $"Đề xuất gia hạn {proposal} cho hợp đồng {contract} ({customer}) chờ bạn quyết định.";
    public static string RenewalCancelled(string proposal, string contract, string reason) =>
        $"Đề xuất gia hạn {proposal} cho hợp đồng {contract} đã bị hủy. Lý do: {reason}";
    public static string RenewalDecided(string proposal, string contract, string decision, string? comment)
    {
        var result = decision switch
        {
            "approve" => "đã được chấp thuận. Lập phụ lục gia hạn để hoàn tất",
            "require-payment" => "chờ khách hàng thanh toán công nợ quá hạn trước khi quyết định",
            "return" => "được trả lại để bổ sung",
            _ => "không được chấp thuận; hợp đồng được ghi nhận không gia hạn",
        };
        return $"Đề xuất gia hạn {proposal} cho hợp đồng {contract} {result}." + (string.IsNullOrEmpty(comment) ? "" : $" Ý kiến: {comment}");
    }
    public static string ContractEnding(string contract, string customer, string end, string areas, string services) =>
        $"Hợp đồng {contract} ({customer}) không gia hạn, kết thúc ngày {end}. Khu vực: {areas}. Dịch vụ: {services}. " +
        "Ngừng ghi nhận sản lượng có ngày thực hiện sau ngày kết thúc và chốt thanh toán kỳ cuối.";
    public static string ContractExpired(string contract, string since, string? pendingAppendix) =>
        $"Hợp đồng {contract} đã hết hiệu lực từ {since}." +
        (pendingAppendix is null ? "" : $" Phụ lục gia hạn {pendingAppendix} chưa ký xong nên không kéo dài hợp đồng; báo cáo Trưởng phòng Kinh doanh hướng xử lý.");

    /// <summary>Kind of a stored content. Unknown text (e.g. seed or older messages) is General.</summary>
    public static string Of(string content)
    {
        if (content.StartsWith(ContractExitPrefix, StringComparison.Ordinal)) return ContractExit;
        if (content.StartsWith("Bạn được chọn ký hồ sơ ", StringComparison.Ordinal)) return SigningAssigned;
        if (content.StartsWith("Hồ sơ sẵn sàng để bạn ký: ", StringComparison.Ordinal)) return SigningReady;
        if (content.StartsWith("Khách hàng từ chối ký hồ sơ ", StringComparison.Ordinal)) return SigningDeclined;
        if (content.StartsWith("Đã gửi khách hàng ký hồ sơ ", StringComparison.Ordinal)) return SigningInvited;
        if (content.StartsWith("Khách hàng đã ký hồ sơ ", StringComparison.Ordinal)) return SigningCompleted;
        if (content.StartsWith("Bảng giá chính thức ", StringComparison.Ordinal)) return PriceListOfficial;
        if (content.StartsWith("Cần phân công ", StringComparison.Ordinal)) return ReviewAssignmentRequired;
        if (content.StartsWith("Bạn không còn được phân công ", StringComparison.Ordinal)) return AssignmentRevoked;
        if (content.StartsWith("Bạn được phân công ", StringComparison.Ordinal)) return ReviewAssigned;
        if (content.StartsWith(CoordinationRequestPrefix, StringComparison.Ordinal)) return CoordinationRequested;
        if (content.StartsWith(CoordinationReplyPrefix, StringComparison.Ordinal)) return CoordinationReplied;
        if (content.StartsWith(CancellationPrefix, StringComparison.Ordinal)) return CancellationRequest;
        if (content.StartsWith(SupplementPrefix, StringComparison.Ordinal)) return SupplementRequested;
        if (content.StartsWith(VolumePrefix, StringComparison.Ordinal)) return VolumeReconciliation;
        if (content.StartsWith(PaymentRevisionPrefix, StringComparison.Ordinal)) return PaymentRevision;
        if (content.StartsWith(ContractAreaRequiredPrefix, StringComparison.Ordinal)) return ContractAreaRequired;
        if (content.StartsWith(ContractAreaAssignedPrefix, StringComparison.Ordinal)) return ContractAreaAssigned;
        if (content.StartsWith("Khu vực ", StringComparison.Ordinal)) return AreaStatusChanged;
        var decision = DecisionPattern().Match(content);
        if (!decision.Success) return General;
        return decision.Groups[1].Value switch
        {
            "under-review" => ReviewRequired,
            "revision-requested" => RevisionRequested,
            _ => ApprovalResult,
        };
    }

    private static readonly Dictionary<string, string> StatusPhrases = new(StringComparer.Ordinal)
    {
        ["draft"] = "đã chuyển về bản nháp",
        ["submitted"] = "đã được trình duyệt",
        ["under-review"] = "đang chờ rà soát",
        ["revision-requested"] = "đã bị yêu cầu chỉnh sửa",
        ["rejected"] = "đã bị từ chối",
        ["step-approved"] = "đã hoàn tất bước duyệt",
        ["approved"] = "đã được phê duyệt",
        ["cancelled"] = "đã bị hủy",
        ["signing"] = "đang trong quá trình ký",
        ["signed"] = "đã được ký",
        ["active"] = "đã có hiệu lực",
        ["expired"] = "đã hết hiệu lực",
        ["terminated"] = "đã chấm dứt",
        ["effective"] = "đã có hiệu lực",
        ["superseded"] = "đã được thay thế",
    };

    /// <summary>Readable text of a stored content; decision messages are reworded, others are returned as is.</summary>
    public static string Display(string content)
    {
        if (Of(content) is not (General or ReviewRequired or ApprovalResult or RevisionRequested)) return content;
        var match = StoredDecisionPattern().Match(content);
        if (!match.Success) return content;
        var status = PascalBoundary().Replace(match.Groups[3].Value, "-$1").ToLowerInvariant();
        var phrase = StatusPhrases.GetValueOrDefault(status, "đã được cập nhật trạng thái");
        var reason = match.Groups[4].Value.Trim();
        var text = $"{match.Groups[1].Value} \"{match.Groups[2].Value}\" {phrase}.";
        return reason.Length == 0 ? text : $"{text} Lý do: {reason}";
    }

    [GeneratedRegex(@"^Hồ sơ .*?: (under-review|step-approved|approved|rejected|revision-requested)\. ", RegexOptions.Singleline)]
    private static partial Regex DecisionPattern();

    [GeneratedRegex(@"^(Hồ sơ|Bảng giá) (.+?): ([A-Za-z-]+)\.(?: (.*))?$", RegexOptions.Singleline)]
    private static partial Regex StoredDecisionPattern();

    [GeneratedRegex(@"(?<=[a-z])([A-Z])")]
    private static partial Regex PascalBoundary();
}
