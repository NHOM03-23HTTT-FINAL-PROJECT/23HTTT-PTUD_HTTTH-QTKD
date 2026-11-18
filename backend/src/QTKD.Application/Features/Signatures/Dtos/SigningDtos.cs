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
    SigningCustomerContact CustomerSigner, IReadOnlyList<SigningCandidate> CompanySigners, SigningCompanyIdentity CompanyIdentity);

public sealed class StartSigningRequest
{
    public int BaseVersion { get; set; }
    public Guid CompanySignerId { get; set; }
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
    Guid? SignedFileId, IReadOnlyList<SigningMailState> Deliveries);
public sealed record SigningMailState(string Party, string State, int Attempts, DateTime? SentAt);
public sealed record SigningCandidate(Guid Id, string Name, string Email);
public sealed record PublicSigningView(Guid SessionId, string Code, string Title, string Party,
    string SignerName, string Status, bool AlreadySigned, bool CanSign, string Snapshot, DateTime ExpiresAt);
