using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Signatures;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class PaymentWorkflowRepository
{
    private const string InvitationPurpose = "SigningInvitation";
    private IQueryable<MailOutbox> Invitations => db.Set<MailOutbox>()
        .Where(m => m.RecordType == DocumentRecordType.PaymentStatement && m.Purpose == InvitationPurpose);

    public async Task<PaymentSigner?> Director(CancellationToken ct) =>
        (await Share(from u in Eligible
                     join d in db.Departments on u.DepartmentId equals d.DepartmentId
                     where u.Role == UserRole.BoardChair && d.Code == "BGD" && d.ManagerId == u.UserId
                     select new PaymentSigner(u.UserId, u.FullName, u.CompanyEmail)).ToListAsync(ct)).SingleOrDefault();

    public async Task<PaymentSigningSource> SigningSource(Guid statement, CancellationToken ct)
    {
        var round = await Rounds.AsNoTracking().Where(r => r.StatementId == statement)
            .OrderByDescending(r => r.RoundNo).FirstOrDefaultAsync(ct);
        if (round?.Result != ApprovalResult.Completed)
            throw new BusinessException("PAYMENT_APPROVAL_REQUIRED");

        var source = await (from p in Statements.AsNoTracking()
                            join contract in db.Contracts on p.ContractId equals contract.ContractId
                            join customer in db.Set<Customer>() on contract.CustomerId equals customer.CustomerId
                            join price in db.Set<PriceList>() on p.PriceListId equals price.PriceListId
                            join volume in db.Set<VolumePeriod>() on p.VolumePeriodId equals volume.VolumePeriodId
                            where p.StatementId == statement
                            select new { Payment = p, contract.ContractCode, contract.Status, customer.Email,
                                volume.LockedAt, volume.ActiveUnlockId, VolumeStatus = volume.Status, PriceVersion = price.VersionNo, price.PriceListCode,
                                Revision = db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == volume.VolumePeriodId)
                                    .Max(v => (int?)v.Revision) ?? Math.Max(volume.Revision, 1),
                                PriceStatus = price.Status }).SingleAsync(ct);
        var payment = source.Payment;
        var lines = await ReadLines(statement, true, ct);
        var amounts = await db.Set<PaymentStatementLine>().AsNoTracking().Where(l => l.StatementId == statement).ToListAsync(ct);
        var matchesApproval = ApprovedPaymentSnapshot.Matches(round.RecordSnapshot, payment, amounts, source.Revision, source.PriceVersion);
        var pending = await Requests.AnyAsync(r => r.StatementId == statement && r.Status == ChangeRequestStatus.Pending, ct);
        var approvedChange = await Requests.AnyAsync(r => r.StatementId == statement && r.Status == ChangeRequestStatus.Approved &&
            r.DecidedAt >= round.EndedAt, ct);
        var document = new PaymentSigningDocument(round.RoundId, round.RecordVersion, statement, payment.Code,
            source.ContractCode, payment.BillingPeriod, payment.CustomerNameSnapshot, payment.TaxCodeSnapshot, payment.AddressSnapshot,
            payment.RepresentativeSnapshot, payment.PriceListId, source.PriceVersion, payment.VolumePeriodId, source.Revision, payment.Subtotal, payment.TaxAmount,
            payment.TotalAmount, lines);
        var (representative, finalRole, signature) = await FindFinalBoardRepresentative(round, ct);
        return new(document, source.Email, matchesApproval && !approvedChange && source.VolumeStatus == VolumeStatus.Locked && source.ActiveUnlockId == null && source.Revision == payment.VolumeRevision &&
            (source.LockedAt == null || source.LockedAt <= round.SubmittedAt) &&
            source.PriceStatus != PriceListStatus.Cancelled && source.Status != ContractStatus.Cancelled && lines.Count > 0,
            pending, round.RecordSnapshot, source.PriceListCode)
        {
            WorkflowVersion = PaymentApprovalRoute.WorkflowVersion(round.RecordSnapshot),
            FinalRepresentative = representative,
            FinalBoardRole = finalRole,
            BoardSignature = signature
        };
    }

    internal async Task<(PaymentCompanyRepresentative? Representative, UserRole? Role, PaymentBoardSignature? Signature)> FindFinalBoardRepresentative(
        ApprovalRound round, CancellationToken ct)
    {
        if (PaymentApprovalRoute.WorkflowVersion(round.RecordSnapshot) < PaymentApprovalRoute.DirectBoardRoutingMinVersion)
            return (null, null, null);

        var finalStep = await ApprovalSteps.AsNoTracking().Where(step => step.RoundId == round.RoundId)
            .OrderByDescending(step => step.StepOrder).FirstOrDefaultAsync(ct);
        if (finalStep?.AssigneeId is not Guid assignee || finalStep.DecidedBy != assignee ||
            finalStep.StepStatus != ApprovalStepStatus.Completed || finalStep.Decision != ApprovalDecision.Approve)
            return (null, null, null);

        var stage = PaymentApprovalRoute.ResolveStage(round.RecordSnapshot, finalStep.StepOrder, finalStep.StepName);
        if (stage is not { Department: "BGD", Type: PaymentApprovalRoute.BoardSignApprovalType,
                RequiresSignature: true, Role: UserRole.BoardMember or UserRole.BoardChair })
            return (null, null, null);

        var role = stage.Role.Value;
        var signers = await Share(from user in Eligible
                                  join department in db.Departments on user.DepartmentId equals department.DepartmentId
                                  where department.Code == "BGD" && user.UserId == assignee && user.Role == role
                                  select new PaymentSigner(user.UserId, user.FullName, user.CompanyEmail)).ToListAsync(ct);
        var signer = signers.SingleOrDefault();
        var signedRuns = await (from session in Sessions.AsNoTracking()
                                join evidence in db.Set<SigningEvidence>().AsNoTracking() on session.SigningSessionId equals evidence.SigningSessionId
                                where session.StatementId == round.StatementId && session.CompanySignerId == assignee &&
                                    session.CompanySignedAt != null && evidence.DocumentVersion == round.RecordVersion
                                orderby session.SentAt descending
                                select new { session.CompanySignedAt, evidence.CompanyCanvas, evidence.Snapshot }).ToListAsync(ct);
        var signedRun = signedRuns.FirstOrDefault(run =>
        {
            var approval = JsonNode.Parse(run.Snapshot)?["signApproval"]?.Deserialize<SignApproval>();
            return approval?.RoundId == round.RoundId && approval.StepId == finalStep.StepId;
        });
        if (signedRun is { CompanyCanvas: { Length: > 0 } canvas, CompanySignedAt: { } signedAt })
        {
            var signedBy = signer ?? await db.UserAccounts.AsNoTracking().Where(user => user.UserId == assignee)
                .Select(user => new PaymentSigner(user.UserId, user.FullName, user.CompanyEmail)).SingleAsync(ct);
            return (signer is null ? null : new PaymentCompanyRepresentative(signer, role), role, new(signedBy, signedAt, canvas));
        }
        if (signer is not null)
            return (new PaymentCompanyRepresentative(signer, role), role, null);

        // An inactive signer can still appear on the customer's copy if the account matches the recorded signing role.
        var roleMatches = await db.UserAccounts.AsNoTracking().AnyAsync(user => user.UserId == assignee && user.Role == role, ct);
        return (null, roleMatches ? role : null, null);
    }

    public async Task<PaymentSigningRun?> SigningRun(Guid statement, Guid? session, CancellationToken ct)
    {
        var query = from s in Sessions
                    join e in db.Set<SigningEvidence>() on s.SigningSessionId equals e.SigningSessionId
                    join m in Invitations on s.SigningSessionId equals m.SigningSessionId into mail
                    from m in mail.DefaultIfEmpty()
                    where s.StatementId == statement && (session == null || s.SigningSessionId == session)
                    orderby s.SentAt descending, s.SigningSessionId
                    select new PaymentSigningRun(s, e, m);
        return await (db.Database.CurrentTransaction is null ? query.AsNoTracking() : query).FirstOrDefaultAsync(ct);
    }

    public Task<Guid?> StatementForSession(Guid session, CancellationToken ct) => Sessions.AsNoTracking()
        .Where(s => s.SigningSessionId == session).Select(s => s.StatementId).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> DueInvitations(DateTime now, CancellationToken ct) =>
        await Invitations.AsNoTracking().Where(m => m.SigningSessionId.HasValue && (m.State == "Pending" || m.State == "Failed") &&
            m.NextAttemptAt <= now && m.Attempts < 5)
            .OrderBy(m => m.NextAttemptAt).Select(m => m.SigningSessionId!.Value).Take(10).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ExpiredSessions(DateTime now, CancellationToken ct) =>
        await (from s in Sessions.AsNoTracking()
               join e in db.Set<SigningEvidence>().AsNoTracking() on s.SigningSessionId equals e.SigningSessionId
               where s.Status == SigningStatus.Signing && e.ExpiresAt <= now
               orderby e.ExpiresAt
               select s.SigningSessionId).Take(30).ToListAsync(ct);

    public void Add(SigningSession session, SigningEvidence evidence)
    {
        db.Add(session);
        db.Add(evidence);
    }

    public void Add(Attachment file) => db.Add(file);
    public void Add(MailOutbox mail) => db.Add(mail);
}
