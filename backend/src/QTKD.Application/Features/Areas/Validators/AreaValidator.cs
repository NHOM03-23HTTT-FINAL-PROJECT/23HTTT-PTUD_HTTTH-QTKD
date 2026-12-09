using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Areas;

public static class AreaValidator
{
    private const int DefaultPageSize = 20;

    // A filter value is either a type code or its Vietnamese label; rows store both spellings.
    internal static readonly Dictionary<string, string[]> TypeAliases = new(StringComparer.Ordinal)
    {
        ["CANG"] = ["CANG", "Cảng"],
        ["CAU_BEN"] = ["CAU_BEN", "Cầu bến"],
        ["BAI_CY"] = ["BAI_CY", "Bãi CY"],
        ["KHO_CFS"] = ["KHO_CFS", "Kho CFS"],
        ["KHO_LANH"] = ["KHO_LANH", "Kho lạnh"],
        ["BAI_PHU"] = ["BAI_PHU", "Bãi phụ", "Block"],
    };

    /// <summary>Page or page size below 1 falls back to the defaults (1, 20).</summary>
    public static AreaSearch Search(AreaFilterQuery request)
    {
        string[]? types = null;
        if (!string.IsNullOrWhiteSpace(request.AreaType))
        {
            var raw = request.AreaType.Trim();
            types = TypeAliases.TryGetValue(raw.ToUpperInvariant(), out var aliases) ? aliases : [raw];
        }

        return new AreaSearch(
            string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword.Trim().ToLower(),
            request.Status,
            types,
            request.Level,
            request.ParentAreaId,
            string.IsNullOrWhiteSpace(request.ParentCode) ? null : request.ParentCode.Trim().ToLower(),
            request.PageNumber > 0 ? request.PageNumber : 1,
            request.PageSize > 0 ? request.PageSize : DefaultPageSize,
            request.Incomplete,
            Customer: string.IsNullOrWhiteSpace(request.Customer) ? null : request.Customer.Trim().ToLower(),
            Contract: string.IsNullOrWhiteSpace(request.Contract) ? null : request.Contract.Trim().ToLower());
    }

    /// <summary>The upper-cased code, or null when it is blank and the service generates one.</summary>
    public static string? Code(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var clean = code.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(clean, @"^[A-Z0-9_-]+$"))
            throw Invalid(nameof(CreateAreaDto.AreaCode), "Mã khu vực chỉ được chứa các ký tự viết hoa, chữ số và gạch nối (ví dụ: KV-CANG-A, KV-BEN-01).");
        return clean;
    }

    public static void Technical(string? name, string? type, decimal areaM2, decimal capacity)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw Invalid(nameof(CreateAreaDto.AreaName), "Tên khu vực không được để trống.");
        if (string.IsNullOrWhiteSpace(type))
            throw Invalid(nameof(CreateAreaDto.AreaType), "Loại mặt bằng khu vực không được để trống.");
        if (areaM2 <= 0)
            throw Invalid(nameof(CreateAreaDto.AreaM2), "Diện tích mặt bằng (m²) phải lớn hơn 0.");
        if (capacity <= 0)
            throw Invalid(nameof(CreateAreaDto.Capacity), "Sức chứa khu vực phải lớn hơn 0.");
    }

    private static BusinessException Invalid(string field, string message) =>
        new("VALIDATION", 400, new { field, message });
}
