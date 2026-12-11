using System.Security.Cryptography;
using System.Text;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>The private link in a price list email. The token is the send id plus a secret; only its hash is stored.</summary>
public sealed partial class PriceConfirmationService
{
    private sealed record ResponseLink(string Url, string TokenHash, DateTime ExpiresAt);

    private ResponseLink? NewLink(Guid sendId, DateTime now)
    {
        if (links == null) return null;
        if (!Uri.TryCreate(links.PublicBaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            throw new BusinessException("SIGNING_NOT_CONFIGURED", 503);
        var token = sendId.ToString("N").ToUpperInvariant() + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return new($"{links.PublicBaseUrl.TrimEnd('/')}/api/v1/price-responses/public/{token}", Hash(token), now.AddHours(links.LinkLifetimeHours));
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<PublicPriceView> PublicView(string token, CancellationToken ct) => (await Resolve(token, ct)).View;

    public async Task<PublicPriceView> PublicRespond(string token, PublicPriceAnswer answer, CancellationToken ct)
    {
        var (view, sendId, senderId) = await Resolve(token, ct);
        if (view.Result != null) return view;
        var reason = (answer.Reason ?? "").Trim();
        var errors = new Dictionary<string, string>();
        if (!Enum.TryParse<CustomerResult>(answer.Result, out var result) || !Enum.IsDefined(result)) errors["result"] = "Chọn Đồng ý hoặc Không đồng ý.";
        if (reason.Length > 2000) errors["reason"] = "Lý do tối đa 2000 ký tự.";
        else if (reason.Length == 0 && result == CustomerResult.Disagreed) errors["reason"] = "Nhập lý do không đồng ý.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var p = view.List;
        var now = time.GetUtcNow().UtcDateTime;
        var receipt = Encoding.UTF8.GetBytes(
            $"Biên nhận phản hồi bảng giá {p.Code} (phiên bản {p.Version})\n" +
            $"Khách hàng: {p.CustomerName}\nNgười nhận liên kết: {view.Recipient}\n" +
            $"Kết quả: {(result == CustomerResult.Agreed ? "Đồng ý" : "Không đồng ý")}\n" +
            $"Lý do: {(reason.Length == 0 ? "—" : reason)}\nThời điểm (UTC): {now:yyyy-MM-dd HH:mm:ss}\n");
        var name = $"bien-nhan-{p.Code}_v{p.Version}.txt";
        var staged = await files.StageAsync(new MemoryStream(receipt), name, receipt.Length, ct);
        var keep = false;
        try
        {
            await repository.RecordResponseAsync(p.Id, p.Version, new PriceListCustomerResponse
            {
                PriceListCustomerResponseId = Guid.NewGuid(), PriceListId = p.Id, Version = p.Version, Result = result, DocumentName = name,
                DocumentPath = staged.StorageKey, DocumentContentType = "text/plain", DocumentSize = receipt.Length,
                Snapshot = Snapshot(p, ContractCalendar.Today(time), reason), RecordedBy = senderId, RecordedAt = now
            }, ct, sendId, result == CustomerResult.Agreed
                ? $"Khách hàng đã đồng ý bảng giá {p.Code}."
                : $"Khách hàng không đồng ý bảng giá {p.Code}. Lý do: {reason}");
            keep = true;
        }
        finally { if (!keep) files.Discard(staged); }
        return view with { Result = result.ToString(), Reason = reason.Length == 0 ? null : reason };
    }

    private async Task<(PublicPriceView View, Guid SendId, Guid SenderId)> Resolve(string token, CancellationToken ct)
    {
        var missing = new BusinessException("NOT_FOUND", 404);
        if (token.Length != 96 || !Guid.TryParseExact(token[..32], "N", out var sendId)) throw missing;
        var link = await repository.LinkAsync(sendId, ct) ?? throw missing;
        var activity = await repository.ActivityAsync([link.List.Id], ct);
        var send = activity.Sends.SingleOrDefault(s => s.Id == sendId) ?? throw missing;
        var stored = Read(send.Payload, "tokenHash");
        if (stored == null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(Hash(token)))) throw missing;

        var response = activity.Responses.LastOrDefault(r => r.SendId == sendId);
        var expires = DateTime.Parse(Read(send.Payload, "expiresAt")!, null, System.Globalization.DateTimeStyles.AdjustToUniversal);
        // An answered link keeps showing the answer; an unanswered one dies with an edit, cancellation, resend or expiry.
        if (response == null && (!Open.Contains(link.List.Status) || send.Version != link.List.Version ||
            activity.Sends.MaxBy(s => s.At)!.Id != sendId || expires < time.GetUtcNow().UtcDateTime))
            throw new BusinessException("LINK_CLOSED", 410);
        var view = new PublicPriceView(link.List, send.Recipient, expires, response?.Result.ToString(),
            response == null ? null : Read(response.Snapshot, "note"));
        return (view, sendId, link.SenderId);
    }
}
