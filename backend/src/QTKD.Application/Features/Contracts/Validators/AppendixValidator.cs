using System.Globalization;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

public static class AppendixValidator
{
    public static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>
    {
        ["extension"] = "Gia hạn hợp đồng", ["services"] = "Điều chỉnh dịch vụ và khu vực",
        ["terms"] = "Điều chỉnh điều khoản", ["other"] = "Khác"
    };

    public static void Validate(AppendixDraft? draft)
    {
        if (draft == null) throw new BusinessException("VALIDATION", 422);
        var errors = new Dictionary<string, string>();
        Required(draft.Title, 500, "title");
        Required(draft.Reason, 4000, "reason");
        var types = draft.AdjustmentTypes ?? [];
        if (types.Length is < 1 or > 4 || types.Any(t => t == null || !Types.ContainsKey(t)) || types.Distinct().Count() != types.Length)
            errors["adjustmentTypes"] = "Chọn loại điều chỉnh hợp lệ, không trùng.";
        var validStart = Date(draft.EffectiveFrom, out var start);
        if (!validStart) errors["effectiveFrom"] = "Nhập ngày hiệu lực theo yyyy-MM-dd.";
        if (draft.ApplicableUntil != null && (!Date(draft.ApplicableUntil, out var end) || validStart && end < start))
            errors["applicableUntil"] = "Ngày kết thúc áp dụng phải từ ngày hiệu lực trở đi.";
        if (types.Contains("extension"))
        {
            if (!Date(draft.NewContractEndDate, out _)) errors["newContractEndDate"] = "Nhập ngày kết thúc hợp đồng mới.";
            if (!Date(draft.ExtensionBaseEndDate, out _)) errors["extensionBaseEndDate"] = "Chọn mốc kết thúc hiện hành cần gia hạn.";
        }
        else if (draft.NewContractEndDate != null || draft.ExtensionBaseEndDate != null) errors["newContractEndDate"] = "Chọn loại Gia hạn hợp đồng.";
        var changes = draft.ServiceChanges ?? [];
        if (types.Contains("services"))
        {
            if (changes.Length is < 1 or > 500 || changes.Any(c => c == null || string.IsNullOrWhiteSpace(c.ServiceCode) || c.ServiceCode.Length > 80 || c.AreaCode?.Length > 80 || c.Operation is not ("add" or "remove")))
                errors["serviceChanges"] = "Nhập các thay đổi dịch vụ/khu vực hợp lệ.";
            else if (changes.Select(c => (c.ServiceCode, c.AreaCode ?? "")).Distinct().Count() != changes.Length)
                errors["serviceChanges"] = "Không lặp cặp dịch vụ và khu vực.";
        }
        else if (changes.Length > 0) errors["serviceChanges"] = "Chọn loại điều chỉnh dịch vụ và khu vực.";
        if (types.Contains("terms")) { Optional(draft.TermsBefore, 100000, "termsBefore"); Required(draft.TermsAfter, 100000, "termsAfter"); }
        else if (draft.TermsBefore != null || draft.TermsAfter != null) errors["termsAfter"] = "Chọn loại Điều chỉnh điều khoản.";
        if (types.Contains("other")) { Required(draft.OtherName, 500, "otherName"); Optional(draft.OtherBefore, 100000, "otherBefore"); Required(draft.OtherAfter, 100000, "otherAfter"); }
        else if (draft.OtherName != null || draft.OtherBefore != null || draft.OtherAfter != null) errors["otherName"] = "Chọn loại Khác.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });
        void Required(string? value, int max, string field)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) errors[field] = $"Nhập nội dung, tối đa {max} ký tự.";
        }
        void Optional(string? value, int max, string field)
        {
            if (value?.Length > max) errors[field] = $"Nội dung không vượt quá {max} ký tự.";
        }
    }
    public static bool Date(string? value, out DateOnly date) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
