using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentSigningAccountingAccessTests
{
    [Theory]
    [InlineData("AccountingManager")]
    [InlineData("Accountant")]
    public async Task Statement_creator_opens_starts_and_retries_signing(string role)
    {
        var fixture = new Fixture(role, ownsStatement: true);
        var id = fixture.Statement.StatementId;

        Assert.Equal(id, (await fixture.Service.Options(fixture.Actor, id, default)).StatementId);
        var started = await fixture.Service.Start(fixture.Actor, id, Guid.NewGuid(), new(null, null), default);

        Assert.Equal(PaymentStatus.Signing, fixture.Statement.Status);
        Assert.Equal(fixture.Actor.Id, fixture.Session!.SentBy);
        fixture.Invitation = new MailOutbox { State = "Failed", Attempts = 2 };
        var retried = await fixture.Service.RetryInvitation(fixture.Actor, id, started.Id, default);

        Assert.Equal(started.Id, retried.Id);
        Assert.Equal("Pending", fixture.Invitation.State);
        Assert.Equal(0, fixture.Invitation.Attempts);
    }

    [Theory]
    [InlineData("AccountingManager", false, true)]
    [InlineData("Accountant", false, true)]
    [InlineData("AccountingManager", true, false)]
    [InlineData("Accountant", true, false)]
    [InlineData("BoardMember", true, true)]
    public async Task Unauthorized_users_cannot_open_start_or_retry_signing(string role, bool ownsStatement, bool grant)
    {
        var fixture = new Fixture(role, ownsStatement, grant);
        var id = fixture.Statement.StatementId;

        foreach (var action in new Func<Task>[]
        {
            () => fixture.Service.Options(fixture.Actor, id, default),
            () => fixture.Service.Start(fixture.Actor, id, Guid.NewGuid(), new(null, null), default),
            () => fixture.Service.RetryInvitation(fixture.Actor, id, Guid.NewGuid(), default)
        })
        {
            var error = await Assert.ThrowsAsync<BusinessException>(action);
            Assert.Equal(403, error.Status);
        }
        Assert.Equal(PaymentStatus.Approved, fixture.Statement.Status);
        Assert.Null(fixture.Session);
    }

    [Theory]
    [InlineData(1, UserRole.BoardChair)]
    [InlineData(2, UserRole.BoardMember)]
    [InlineData(3, UserRole.BoardMember)]
    [InlineData(3, UserRole.BoardChair)]
    public async Task Signing_uses_the_pinned_final_representative(int workflowVersion, UserRole role)
    {
        var fixture = new Fixture("AccountingManager", ownsStatement: true, workflowVersion: workflowVersion, finalRole: role);
        var id = fixture.Statement.StatementId;
        var options = await fixture.Service.Options(fixture.Actor, id, default);
        Assert.Equal(fixture.FinalSigner.Id, options.CompanySignerId);

        var started = await fixture.Service.Start(fixture.Actor, id, Guid.NewGuid(), new(null, null), default);
        Assert.Equal(fixture.FinalSigner.Id, fixture.Session!.CompanySignerId);

        var signer = new Actor(fixture.FinalSigner.Id, role.ToString(), Guid.NewGuid(), fixture.FinalSigner.Name);
        var otherSigner = new Actor(Guid.NewGuid(), role.ToString(), Guid.NewGuid(), "Other signer");
        var otherRole = role == UserRole.BoardMember ? UserRole.BoardChair : UserRole.BoardMember;
        var wrongRole = new Actor(signer.Id, otherRole.ToString(), Guid.NewGuid(), signer.Name);
        foreach (var unauthorized in new[] { otherSigner, wrongRole })
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.CompanySign(unauthorized, id, started.Id, default));
            Assert.Equal(403, error.Status);
        }
        Assert.Null(fixture.Session.CompanySignedAt);

        var signed = await fixture.Service.CompanySign(signer, id, started.Id, default);
        Assert.NotNull(signed.CompanySignedAt);
        Assert.Equal("Pending", fixture.Invitation?.State);
    }

    [Fact]
    public async Task Invalid_modern_snapshot_does_not_fall_back_to_the_legacy_director()
    {
        var fixture = new Fixture("AccountingManager", ownsStatement: true, workflowVersion: 3);
        var id = fixture.Statement.StatementId;
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Options(fixture.Actor, id, default));
        Assert.Equal("PAYMENT_COMPANY_REPRESENTATIVE_REQUIRED", error.Code);
    }

    private sealed class Fixture
    {
        public readonly Actor Actor;
        public readonly PaymentStatement Statement;
        public readonly PaymentSigningService Service;
        public readonly PaymentSigner FinalSigner;
        public SigningSession? Session { get; private set; }
        public MailOutbox? Invitation { get; set; }
        private SigningEvidence? evidence;

        public Fixture(string role, bool ownsStatement, bool grant = true, int workflowVersion = 1, UserRole? finalRole = null)
        {
            Actor = new(Guid.NewGuid(), role, Guid.NewGuid(), "Accounting tester");
            Statement = new()
            {
                StatementId = Guid.NewGuid(), Status = PaymentStatus.Approved,
                CreatedBy = ownsStatement ? Actor.Id : Guid.NewGuid()
            };
            var doc = new PaymentSigningDocument(Guid.NewGuid(), 1, Statement.StatementId, "BTT-1", "HD-1",
                "2026-11", "Customer", "", "", "Customer representative", Guid.NewGuid(), 1, Guid.NewGuid(), 1, 1, 0, 1, []);
            FinalSigner = new PaymentSigner(Guid.NewGuid(), "Company representative", "signer@example.invalid");
            var source = new PaymentSigningSource(doc, "customer@example.invalid", true, false)
            {
                WorkflowVersion = workflowVersion,
                FinalRepresentative = finalRole is { } boardRole ? new(FinalSigner, boardRole) : null
            };
            var repository = DispatchProxy.Create<IPaymentWorkflowRepository, RepositoryDouble>();
            ((RepositoryDouble)(object)repository).Handler = (method, args) => method.Name switch
            {
                nameof(IPaymentWorkflowRepository.Header) => Task.FromResult(new PaymentHeader(
                    Statement.StatementId, "KH-1", doc.Customer, doc.Contract, doc.Period, doc.Total, Statement.Status,
                    false, DateTime.UtcNow, null, doc.Code, Statement.CreatedBy)),
                nameof(IPaymentWorkflowRepository.WithLock) =>
                    ((Func<PaymentStatement, Task<PaymentSigningStatus>>)args[1]!)(Statement),
                nameof(IPaymentWorkflowRepository.HasPermission) => Task.FromResult(grant),
                nameof(IPaymentWorkflowRepository.Director) when workflowVersion == 1 => Task.FromResult<PaymentSigner?>(FinalSigner),
                nameof(IPaymentWorkflowRepository.SigningSource) => Task.FromResult(source),
                nameof(IPaymentWorkflowRepository.SigningRun) => Task.FromResult<PaymentSigningRun?>(
                    Session is { } session && evidence is { } saved ? new(session, saved, Invitation) : null),
                nameof(IPaymentWorkflowRepository.Add) => args[0] is MailOutbox mail
                    ? SaveInvitation(mail)
                    : Save((SigningSession)args[0]!, (SigningEvidence)args[1]!),
                nameof(IPaymentWorkflowRepository.Audit) or nameof(IPaymentWorkflowRepository.Notify) => null,
                _ => throw new InvalidOperationException($"Unexpected repository method {method.Name}")
            };
            Service = new(repository, null!, new SigningOptions { PublicBaseUrl = "https://erp.example.invalid" }, TimeProvider.System, NullLogger<PaymentSigningService>.Instance);
        }

        private object? SaveInvitation(MailOutbox mail)
        {
            Invitation = mail;
            return null;
        }

        private object? Save(SigningSession session, SigningEvidence signingEvidence)
        {
            Session = session;
            evidence = signingEvidence;
            return null;
        }
    }

    public class RepositoryDouble : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args!);
    }
}
