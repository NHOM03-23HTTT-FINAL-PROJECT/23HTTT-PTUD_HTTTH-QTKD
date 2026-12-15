namespace QTKD.Application.Features.Signatures;

public sealed class SigningOptions
{
    public string PublicBaseUrl { get; set; } = "";
    public int LinkLifetimeHours { get; set; } = 168;
    public SigningCompanyIdentity CompanyIdentity { get; set; } = new();
}

public sealed class SigningCompanyIdentity
{
    public string Name { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string Address { get; set; } = "";
    public string Email { get; set; } = "";
}

public sealed record SigningCustomerContact(string Name, string Title, string Email);
public sealed record SigningFormOptions(string Code, string Title, string Status, int Version, string Snapshot,
    SigningCustomerContact CustomerSigner, IReadOnlyList<SigningCandidate> CompanySigners, SigningCompanyIdentity CompanyIdentity,
    Guid? DefaultCompanySignerId);
public sealed record SigningProgress(string Title, string Status, bool MayViewDocument, IReadOnlyList<SigningSummary> Sessions)
{
    public IReadOnlyList<SigningAttachment> Attachments { get; init; } = [];
    public string? ParentCode { get; init; }
}
public sealed record SigningAttachment(Guid Id, string Name);

public sealed class StartSigningRequest
{
    public int BaseVersion { get; set; }
    public string CustomerSignerName { get; set; } = "";
    public string CustomerSignerTitle { get; set; } = "";
    public string CustomerSignerEmail { get; set; } = "";
}

public sealed class SigningReasonRequest
{
    public string Reason { get; set; } = "";
}

public sealed class SignCanvasRequest
{
    public string Canvas { get; set; } = "";
}

public sealed record SigningSummary(Guid Id, string Status, Guid CompanySignerId, string CompanySignerName,
    string CustomerSignerName, string CustomerSignerEmail, DateTime SentAt, DateTime? CustomerSignedAt,
    DateTime? CompanySignedAt, DateTime? ResultAt, DateTime ExpiresAt, string? Reason,
    Guid? SignedFileId, IReadOnlyList<SigningMailState> Deliveries)
{
    public string? RequestedByName { get; init; }
}
public sealed record SigningMailState(string Party, string State, int Attempts, DateTime? SentAt);
public sealed record SigningCandidate(Guid Id, string Name, string Email);
public sealed class SigningInboxQuery
{
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 10;
    public string? Keyword { get; set; }
    /// <summary>True keeps only sessions the customer has signed, waiting for the company signature.</summary>
    public bool Ready { get; set; }
}
public sealed record SigningInboxItem(Guid SessionId, string Code, string Title, string DocumentType,
    string Status, string SessionStatus, string CustomerName, string RequestedByName, DateTime SentAt,
    DateTime ExpiresAt, DateTime? CustomerSignedAt, bool CanSign, Guid? PaymentId = null);
public sealed record SigningInboxPage(IReadOnlyList<SigningInboxItem> Items, int Total, int Page, int Size);
public sealed record SigningInboxLink(string Url);
public sealed record PublicSigningView(Guid SessionId, string Code, string Title, string Party,
    string SignerName, string Status, bool AlreadySigned, bool CanSign, string Snapshot, DateTime ExpiresAt);

/// <summary>The approval step a company-first session completes when the Board member signs.</summary>
public sealed record SignApproval(Guid RoundId, Guid StepId, int Version);

/// <summary>Records the Board's final approval when its company signature is placed.</summary>
public interface IBoardSignApproval
{
    Task Approve(Guid documentId, Guid roundId, Guid stepId, int version, Guid signerId, string key, CancellationToken ct);
}
