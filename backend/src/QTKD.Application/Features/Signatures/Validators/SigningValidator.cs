using System.Net.Mail;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Signatures;

public static class SigningValidator
{
    public static void Start(StartSigningRequest request)
    {
        if (request.BaseVersion < 1 || request.CompanySignerId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.CustomerSignerName) || request.CustomerSignerName.Length > 200 ||
            string.IsNullOrWhiteSpace(request.CustomerSignerTitle) || request.CustomerSignerTitle.Length > 200 ||
            request.CustomerSignerEmail.Length > 254 || !MailAddress.TryCreate(request.CustomerSignerEmail, out var address) ||
            address.Address != request.CustomerSignerEmail.Trim())
            throw new BusinessException("VALIDATION", 400);
    }

    public static string Canvas(string? value)
    {
        const string prefix = "data:image/png;base64,";
        if (value is null || value.Length > 400000 || !value.StartsWith(prefix, StringComparison.Ordinal))
            throw new BusinessException("INVALID_SIGNATURE_CANVAS", 400);
        byte[] bytes;
        try { bytes = Convert.FromBase64String(value[prefix.Length..]); }
        catch (FormatException) { throw new BusinessException("INVALID_SIGNATURE_CANVAS", 400); }
        byte[] magic = [137, 80, 78, 71, 13, 10, 26, 10];
        if (bytes.Length < 24 || !bytes.AsSpan(0, 8).SequenceEqual(magic))
            throw new BusinessException("INVALID_SIGNATURE_CANVAS", 400);
        return value;
    }

    public static string Reason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 4000)
            throw new BusinessException("VALIDATION", 400);
        return reason.Trim();
    }
}
