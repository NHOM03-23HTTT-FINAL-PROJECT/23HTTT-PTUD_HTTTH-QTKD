using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Signatures;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

public interface ISigningRepository
{
    Task<T> LockedAsync<T>(Actor? actor, string code, Func<SigningDocument, Task<T>> action, CancellationToken ct, bool requireLive = false);
    Task<IReadOnlyList<SigningCandidate>> CandidatesAsync(CancellationToken ct);
    Task<Guid?> DefaultSignerAsync(Guid documentId, CancellationToken ct);
    Task<IReadOnlyList<SigningSessionData>> SessionsAsync(Guid documentId, CancellationToken ct);
    Task<(string Code, Guid SessionId)?> SignedWithPriceAsync(string priceCode, CancellationToken ct);
    Task<FileMetadata?> SignedFileAsync(Guid documentId, Guid fileId, CancellationToken ct);
    Task<SigningCandidate?> SignerAsync(Guid id, CancellationToken ct);
    Task<SigningInboxPage> InboxAsync(Actor actor, SigningInboxQuery query, DateTime now, CancellationToken ct);
    Task<string?> AssignedCodeAsync(Guid signerId, Guid sessionId, CancellationToken ct);
    Task<string?> CompanyMailBodyAsync(Guid sessionId, CancellationToken ct);
    Task<SigningSessionRecord?> SessionAsync(Guid documentId, Guid sessionId, CancellationToken ct);
    Task<(string Code, Guid SessionId)?> ResolveTokenAsync(string hash, CancellationToken ct);
    Task CreateAsync(SigningDocument document, Actor actor, Guid sessionId, StartSigningRequest request,
        SigningCandidate company, SigningEvidence evidence, MailOutbox customerMail, MailOutbox companyMail, bool signApproval, CancellationToken ct);
    Task SignAsync(SigningDocument document, SigningSessionRecord session, string party, string canvas,
        StagedContractFile? artifact, DateTime now, CancellationToken ct);
    Task DeclineAsync(SigningDocument document, SigningSessionRecord session, string reason, DateTime now, CancellationToken ct);
    Task CancelAsync(SigningDocument document, SigningSessionRecord session, Actor actor, string reason, DateTime now, CancellationToken ct);
    Task RetryAsync(SigningSessionRecord session, CancellationToken ct);
    Task<IReadOnlyList<Guid>> DueMailAsync(DateTime now, CancellationToken ct);
    Task DeliverAsync(Guid mailId, Func<string, string, CancellationToken, Task> send, DateTime now, CancellationToken ct);
    /// <summary>Notifies the contract's owner, discarding any unsaved changes of a failed signing attempt.</summary>
}

public sealed record SigningDocument(Guid Id, string Code, string Title, string Status, int Version,
    Guid OwnerId, Guid? ParentId, string Snapshot, bool MayViewDocument = true);
public sealed record SigningSessionData(Guid Id, string Status, Guid CompanySignerId, string CompanySignerName,
    string CustomerSignerName, string CustomerSignerEmail, DateTime SentAt, DateTime? CustomerSignedAt,
    DateTime? CompanySignedAt, DateTime? ResultAt, DateTime ExpiresAt, string? Reason,
    Guid? SignedFileId, IReadOnlyList<SigningMailData> Deliveries)
{
    public string? RequestedByName { get; init; }
    public string? SourceSnapshot { get; init; }
}
public sealed record SigningMailData(string Party, string State, int Attempts, DateTime? SentAt);
public sealed record SigningSessionRecord(SigningSessionData Summary, SigningEvidence Evidence);
