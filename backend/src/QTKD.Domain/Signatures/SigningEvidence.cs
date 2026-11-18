namespace QTKD.Domain.Signatures;

// The session uses the existing signing_session table. Evidence pins the exact content and bearer capabilities.
public sealed class SigningEvidence
{
    public Guid SigningSessionId { get; set; }
    public int DocumentVersion { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public string Snapshot { get; set; } = "{}";
    public string CustomerTokenHash { get; set; } = "";
    public string CompanyTokenHash { get; set; } = "";
    public string CompanySignerName { get; set; } = "";
    public string CompanySignerEmail { get; set; } = "";
    public string? CustomerCanvas { get; set; }
    public string? CompanyCanvas { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SigningMail
{
    public Guid Id { get; set; }
    public Guid SigningSessionId { get; set; }
    public string Party { get; set; } = "customer";
    public string Recipient { get; set; } = "";
    // Needed to deliver after a process restart. Never return or log this bearer URL.
    public string Body { get; set; } = "";
    public string State { get; set; } = "Pending";
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public DateTime? SentAt { get; set; }
}
