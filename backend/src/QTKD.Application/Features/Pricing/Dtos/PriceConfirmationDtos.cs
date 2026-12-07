using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-02 send request. <c>Channel</c> is Email or ExportFile (meeting the customer in person, A5).</summary>
public sealed class SendPriceList
{
    public string Channel { get; set; } = "";
    public string? Recipient { get; set; }
    public string? Subject { get; set; }
    public string? Body { get; set; }
    public string? RecipientName { get; set; }
    public string? Format { get; set; }
    public Guid? RecipientContactId { get; set; }
    public int? ContentVersion { get; set; }
    public string? HandoverToken { get; set; }
    public string? HandoverDate { get; set; }
}

/// <summary>Customer response fields posted with the confirmation document (multipart form).</summary>
public sealed class RecordPriceResponse
{
    public string Result { get; set; } = "";
    public string ResponseDate { get; set; } = "";
    public string? Note { get; set; }
}

public sealed record CustomerContact(string? Name, string? Email, Guid? Id = null);

/// <summary>A logged send (mail_outbox row with purpose PriceListDraft).</summary>
public sealed record PriceListSend(Guid Id, Guid PriceListId, string Channel, string Recipient, string? Subject, string Body, int Version,
    string? Payload, DateTime At, string By);

/// <summary>An append-only customer response. <c>Snapshot</c> keeps the responded content plus date and note.</summary>
public sealed record PriceListResponse(Guid Id, Guid PriceListId, Guid? SendId, int Version, CustomerResult Result, string DocumentName,
    string DocumentPath, string DocumentContentType, long DocumentSize, string Snapshot, DateTime RecordedAt, string By);

public sealed record PriceActivity(IReadOnlyList<PriceListSend> Sends, IReadOnlyList<PriceListResponse> Responses);

public enum ConfirmationState { NotSent, Pending, Agreed, Disagreed, NeedsResend }

/// <summary>What the confirmation of the current content version looks like (US-PRC-05 relies on <see cref="ConfirmationState.Agreed"/>).</summary>
public static class PriceConfirmation
{
    public static ConfirmationState Compute(int version, IEnumerable<PriceListSend> sends, IEnumerable<PriceListResponse> responses)
    {
        var lastSend = sends.Where(s => s.Version == version).OrderByDescending(s => s.At).FirstOrDefault();
        var all = responses.ToList();
        var lastResponse = all.Where(r => r.Version == version).OrderByDescending(r => r.RecordedAt).FirstOrDefault();
        if (lastResponse != null && (lastSend == null || lastResponse.RecordedAt >= lastSend.At))
            return lastResponse.Result == CustomerResult.Agreed ? ConfirmationState.Agreed : ConfirmationState.Disagreed;
        if (lastSend != null) return ConfirmationState.Pending;
        return all.Any(r => r.Version < version && r.Result == CustomerResult.Agreed) ? ConfirmationState.NeedsResend : ConfirmationState.NotSent;
    }
}

public sealed record ExportedFile(byte[] Content, string ContentType, string Name, int Version);

public sealed record PriceLink(PriceListView List, Guid SenderId);
public sealed record PublicPriceAnswer(string? Result, string? Reason);
public sealed record PublicPriceView(PriceListView List, string Recipient, DateTime ExpiresAt, string? Result, string? Reason);
