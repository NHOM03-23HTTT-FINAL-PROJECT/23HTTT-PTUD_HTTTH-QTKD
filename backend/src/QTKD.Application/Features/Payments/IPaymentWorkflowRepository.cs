using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Features.Payments;

public interface IPaymentWorkflowRepository
{
    Task<PaymentLookupPage<PaymentHeader>> List(Actor actor, PaymentFilter filter, CancellationToken ct);
    Task<PaymentLookupDetail> Detail(Actor actor, Guid id, CancellationToken ct);
    Task<PaymentRoundDetail> Round(Actor actor, Guid id, Guid round, CancellationToken ct);
    Task<FileMetadata> File(Actor actor, Guid id, Guid file, CancellationToken ct);
    Task<string?> ManagedApprovalDepartment(Guid actor, CancellationToken ct);
    Task<IReadOnlyList<PaymentHeader>> AssignmentQueue(string department, CancellationToken ct);
    Task<ApprovalRound?> RunningRound(Guid statement, CancellationToken ct);
    Task<IReadOnlyList<ApprovalStep>> Steps(Guid round, CancellationToken ct);
    Task<PaymentHeader> Header(Guid statement, CancellationToken ct);
    Task<IReadOnlyList<PaymentStep>> DescribeSteps(Guid round, bool includeComments, CancellationToken ct);
    Task<IReadOnlyList<Assignee>> Candidates(string department, Guid creator, Guid submitter, Guid? candidate, CancellationToken ct);
    Task<T> WithLock<T>(Guid statement, Func<PaymentStatement, Task<T>> work, CancellationToken ct);
    Task<bool> HasPermission(Guid user, string permission, CancellationToken ct);
    Task<PaymentSigner?> Director(CancellationToken ct);
    Task<PaymentSigningSource> SigningSource(Guid statement, CancellationToken ct);
    Task<PaymentSigningRun?> SigningRun(Guid statement, Guid? session, CancellationToken ct);
    Task<Guid?> StatementForSession(Guid session, CancellationToken ct);
    Task<IReadOnlyList<Guid>> DueInvitations(DateTime now, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ExpiredSessions(DateTime now, CancellationToken ct);
    void Add(SigningSession session, QTKD.Domain.Signatures.SigningEvidence evidence);
    void Add(Attachment file);
    void Add(MailOutbox mail);
    void Notify(Guid statement, Guid recipient, string eventKey, string message, DateTime at);
    void Audit(Guid statement, Guid? actor, string action, DateTime at, string? before, string? after,
        string? note = null, object? details = null);
}
