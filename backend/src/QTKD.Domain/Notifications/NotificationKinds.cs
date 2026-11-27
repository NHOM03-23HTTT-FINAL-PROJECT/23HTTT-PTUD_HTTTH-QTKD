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

    public static string SigningAssignedMessage(string code, string title) => $"Bạn được chọn ký hồ sơ {code}: {title}. Hồ sơ đã vào hàng chờ ký của bạn; khách hàng ký trước.";
    public static string SigningDeclinedMessage(string code, string title, string reason) => $"Khách hàng từ chối ký hồ sơ {code}: {title}. Lý do: {reason}";
    public static string SigningReadyMessage(string code, string title) => $"Hồ sơ sẵn sàng để bạn ký: {code}: {title}. Khách hàng đã ký; vui lòng mở hàng chờ ký để hoàn tất.";
    public const string CoordinationRequested = "CoordinationRequested";
    public const string CoordinationReplied = "CoordinationReplied";
    public const string AreaStatusChanged = "AreaStatusChanged";

    private const string CoordinationRequestPrefix = "Bạn có yêu cầu phối hợp cho hồ sơ ";
    private const string CoordinationReplyPrefix = "Bạn có phản hồi phối hợp cho hồ sơ ";

    public static string AreaSuspended(string area, string since) => $"Khu vực {area} đã tạm ngưng từ {since}.";
    public static string AreaReopened(string area, string since) => $"Khu vực {area} đã mở lại hoạt động từ {since}.";
    public static string Assigned(string stepLabel, string title) => $"Bạn được phân công {stepLabel} hồ sơ {title}.";
    public static string AssignmentRequired(string stepLabel, string title) => $"Cần phân công {stepLabel} hồ sơ {title}.";
    public static string Revoked(string stepLabel, string title) => $"Bạn không còn được phân công {stepLabel} hồ sơ {title}.";
    public static string Decision(string title, string status, string? comment) => $"Hồ sơ {title}: {status}. {comment}";
    public static string CoordinationRequest(string code) => $"{CoordinationRequestPrefix}{code}.";
    public static string CoordinationReply(string code) => $"{CoordinationReplyPrefix}{code}.";

    /// <summary>Kind of a stored content. Unknown text (e.g. seed or older messages) is General.</summary>
    public static string Of(string content)
    {
        if (content.StartsWith("Bạn được chọn ký hồ sơ ", StringComparison.Ordinal)) return SigningAssigned;
        if (content.StartsWith("Hồ sơ sẵn sàng để bạn ký: ", StringComparison.Ordinal)) return SigningReady;
        if (content.StartsWith("Khách hàng từ chối ký hồ sơ ", StringComparison.Ordinal)) return SigningDeclined;
        if (content.StartsWith("Cần phân công ", StringComparison.Ordinal)) return ReviewAssignmentRequired;
        if (content.StartsWith("Bạn không còn được phân công ", StringComparison.Ordinal)) return AssignmentRevoked;
        if (content.StartsWith("Bạn được phân công ", StringComparison.Ordinal)) return ReviewAssigned;
        if (content.StartsWith(CoordinationRequestPrefix, StringComparison.Ordinal)) return CoordinationRequested;
        if (content.StartsWith(CoordinationReplyPrefix, StringComparison.Ordinal)) return CoordinationReplied;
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

    [GeneratedRegex(@"^Hồ sơ .*?: (under-review|approved|rejected|revision-requested)\. ", RegexOptions.Singleline)]
    private static partial Regex DecisionPattern();
}
