using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Signatures;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentSigningAccountingAccessTests
{
    [Theory]
    [InlineData("AccountingManager", true)]
    [InlineData("Accountant", false)]
    public async Task Eligible_accounting_user_opens_starts_and_retries_signing(string role, bool ownsStatement)
    {
        var fixture = new Fixture(role, ownsStatement);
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
    [InlineData("AccountingManager", true, false)]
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

    private sealed class Fixture
    {
        public readonly Actor Actor;
        public readonly PaymentStatement Statement;
        public readonly PaymentSigningService Service;
        public SigningSession? Session { get; private set; }
        public MailOutbox? Invitation { get; set; }
        private SigningEvidence? evidence;

        public Fixture(string role, bool ownsStatement, bool grant = true)
        {
            Actor = new(Guid.NewGuid(), role, Guid.NewGuid(), "Accounting tester");
            Statement = new()
            {
                StatementId = Guid.NewGuid(), Status = PaymentStatus.Approved,
                CreatedBy = ownsStatement ? Actor.Id : Guid.NewGuid()
            };
            var doc = new PaymentSigningDocument(Guid.NewGuid(), 1, Statement.StatementId, "BTT-1", "HD-1",
                "2026-11", "Customer", "", "", "Customer representative", Guid.NewGuid(), 1, Guid.NewGuid(), 1, 1, 0, 1, []);
            var director = new PaymentSigner(Guid.NewGuid(), "Director", "director@example.invalid");
            var repository = DispatchProxy.Create<IPaymentWorkflowRepository, RepositoryDouble>();
            ((RepositoryDouble)(object)repository).Handler = (method, args) => method.Name switch
            {
                nameof(IPaymentWorkflowRepository.Header) => Task.FromResult(new PaymentHeader(
                    Statement.StatementId, "KH-1", doc.Customer, doc.Contract, doc.Period, doc.Total, Statement.Status,
                    false, DateTime.UtcNow, null, doc.Code, Statement.CreatedBy)),
                nameof(IPaymentWorkflowRepository.WithLock) =>
                    ((Func<PaymentStatement, Task<PaymentSigningStatus>>)args[1]!)(Statement),
                nameof(IPaymentWorkflowRepository.HasPermission) => Task.FromResult(grant),
                nameof(IPaymentWorkflowRepository.Director) => Task.FromResult<PaymentSigner?>(director),
                nameof(IPaymentWorkflowRepository.SigningSource) =>
                    Task.FromResult(new PaymentSigningSource(doc, "customer@example.invalid", true, false)),
                nameof(IPaymentWorkflowRepository.SigningRun) => Task.FromResult<PaymentSigningRun?>(
                    Session is { } session && evidence is { } saved ? new(session, saved, Invitation) : null),
                nameof(IPaymentWorkflowRepository.Add) => Save((SigningSession)args[0]!, (SigningEvidence)args[1]!),
                nameof(IPaymentWorkflowRepository.Audit) or nameof(IPaymentWorkflowRepository.Notify) => null,
                _ => throw new InvalidOperationException($"Unexpected repository method {method.Name}")
            };
            Service = new(repository, null!, new SigningOptions { PublicBaseUrl = "https://erp.example.invalid" }, TimeProvider.System, NullLogger<PaymentSigningService>.Instance);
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
