using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Features.ContractExits;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class ContractExitClassificationTests
{
    [Fact]
    public async Task No_other_charges_ignores_preserved_drafts_without_ignoring_selected_debt()
    {
        var fixture = new Fixture();
        var result = fixture.Result();
        result["noCharges"] = true;
        result["noChargesBasis"] = "Hai bên thống nhất không có phí hay nghĩa vụ khác";
        result["charges"]![0]!["amount"] = -100m;
        result["statementResolutions"]![0]!["disposition"] = "payable";
        result["selectedStatements"] = fixture.Selected();
        result["outstandingDebt"] = 25m;
        result["additionalDebtBasis"] = "Khoản công nợ riêng đã đối soát";
        await fixture.Confirm(result);
        using var saved = JsonDocument.Parse(fixture.Request.Tasks.Single(t => t.Stage == "accounting").Result!);
        Assert.Equal(125m, saved.RootElement.GetProperty("totalReceivable").GetDecimal());
        Assert.Equal(0m, saved.RootElement.GetProperty("totalPayable").GetDecimal());
        Assert.Equal(-100m, saved.RootElement.GetProperty("charges")[0].GetProperty("amount").GetDecimal());
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "No fee")]
    public async Task Empty_charges_requires_explicit_no_charges_confirmation_and_basis(bool noCharges, string basis)
    {
        var fixture = new Fixture();
        var result = fixture.Result();
        result["noCharges"] = noCharges;
        result["noChargesBasis"] = basis;
        result["charges"] = new JsonArray();
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Equal(noCharges ? "CONTRACT_EXIT_NO_CHARGES_BASIS_REQUIRED" : "CONTRACT_EXIT_CHARGES_REQUIRED", error.Code);
    }

    [Theory]
    [InlineData("company", true)]
    [InlineData("customer", true)]
    [InlineData("Operations", false)]
    public async Task Supplemental_responsibility_is_a_known_party(string responsible, bool allowed)
    {
        var fixture = new Fixture();
        var result = fixture.Result();
        var row = result["periodResolutions"]![0]!;
        row["disposition"] = "supplemental";
        row["deadline"] = "2026-12-31";
        row["responsible"] = responsible;
        if (allowed) await fixture.Confirm(result);
        else
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
            Assert.Equal("CONTRACT_EXIT_RESOLUTION_INVALID", error.Code);
        }
    }

    [Theory]
    [InlineData("missing-statement")]
    [InlineData("missing-period")]
    [InlineData("duplicate-statement")]
    [InlineData("foreign-period")]
    [InlineData("supplemental-without-plan")]
    [InlineData("payable-not-selected")]
    [InlineData("completed-selected")]
    public async Task Accounting_cannot_silently_skip_or_misclassify_obligations(string scenario)
    {
        var fixture = new Fixture();
        var result = fixture.Result();
        switch (scenario)
        {
            case "missing-statement": result.Remove("statementResolutions"); break;
            case "missing-period": result.Remove("periodResolutions"); break;
            case "duplicate-statement": result["statementResolutions"]!.AsArray().Add(result["statementResolutions"]![0]!.DeepClone()); break;
            case "foreign-period": result["periodResolutions"]![0]!["volumePeriodId"] = Guid.NewGuid(); break;
            case "supplemental-without-plan": result["periodResolutions"]![0]!["disposition"] = "supplemental"; break;
            case "payable-not-selected": result["statementResolutions"]![0]!["disposition"] = "payable"; break;
            case "completed-selected": result["selectedStatements"] = fixture.Selected(); break;
        }
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Contains(error.Code, new[] { "CONTRACT_EXIT_RESOLUTION_REQUIRED", "CONTRACT_EXIT_RESOLUTION_INVALID" });
    }

    [Fact]
    public async Task Classified_supplemental_period_can_continue_without_price_or_locked_volume()
    {
        var fixture = new Fixture();
        var result = fixture.Result();
        result["periodResolutions"]![0]!["disposition"] = "supplemental";
        result["periodResolutions"]![0]!["deadline"] = "2026-12-31";
        result["periodResolutions"]![0]!["responsible"] = "company";
        await fixture.Confirm(result);
        Assert.Equal("ready", fixture.Request.Status);
    }

    [Fact]
    public async Task Draft_statement_cannot_be_selected_as_payable()
    {
        var fixture = new Fixture(canSelect: false);
        var result = fixture.Result();
        result["statementResolutions"]![0]!["disposition"] = "payable";
        result["selectedStatements"] = fixture.Selected();
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Contains(error.Code, new[] { "CONTRACT_EXIT_STATEMENT_INVALID", "CONTRACT_EXIT_RESOLUTION_INVALID" });
    }

    [Fact]
    public async Task Original_and_revision_cannot_both_be_charged()
    {
        var fixture = new Fixture(includeRevision: true);
        var result = fixture.Result();
        result["selectedStatements"] = fixture.Selected();
        foreach (var row in result["statementResolutions"]!.AsArray()) row!["disposition"] = "payable";
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Equal("CONTRACT_EXIT_DUPLICATE_STATEMENT_FAMILY", error.Code);
    }

    [Theory]
    [InlineData("supplemental")]
    [InlineData("excluded")]
    [InlineData("completed")]
    public async Task Unbilled_amount_cannot_include_period_deferred_or_excluded(string disposition)
    {
        var fixture = new Fixture(unbilled: true);
        var result = fixture.Result();
        result["settleUnbilled"] = true;
        var row = result["periodResolutions"]![0]!;
        row["disposition"] = disposition;
        row["deadline"] = "2026-12-31";
        row["responsible"] = "company";
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Equal("CONTRACT_EXIT_UNBILLED_RESOLUTION_CONFLICT", error.Code);
    }

    [Fact]
    public async Task Payable_period_can_contribute_its_unbilled_amount()
    {
        var fixture = new Fixture(unbilled: true);
        var result = fixture.Result();
        result["settleUnbilled"] = true;
        result["periodResolutions"]![0]!["disposition"] = "payable";
        await fixture.Confirm(result);
        using var saved = JsonDocument.Parse(fixture.Request.Tasks.Single(t => t.Stage == "accounting").Result!);
        Assert.Equal(75m, saved.RootElement.GetProperty("totalReceivable").GetDecimal());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Payable_period_requires_included_unbilled_amount(bool includeUnbilled, bool available)
    {
        var fixture = new Fixture(unbilled: available);
        var result = fixture.Result();
        result["settleUnbilled"] = includeUnbilled;
        result["periodResolutions"]![0]!["disposition"] = "payable";
        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Confirm(result));
        Assert.Contains(error.Code, new[] { "CONTRACT_EXIT_UNBILLED_RESOLUTION_CONFLICT", "CONTRACT_EXIT_BASIS_UNAVAILABLE" });
    }

    private sealed class Fixture(bool canSelect = true, bool includeRevision = false, bool unbilled = false) : IContractExitRepository, IContractExitBasis
    {
        private readonly Actor actor = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        private readonly Guid statementId = Guid.NewGuid(), revisionId = Guid.NewGuid(), periodId = Guid.NewGuid(), proof = Guid.NewGuid();
        public ContractExitCase Request { get; } = new() { Id = Guid.NewGuid(), Code = "HS-TEST", Kind = "termination", Status = "review", EffectiveOn = new(2026, 12, 25) };
        public JsonObject Result() => new()
        {
            ["charges"] = JsonSerializer.SerializeToNode(new[] { new { kind = "termination-fee", side = "receivable", amount = 0m, basis = "Waived" } }),
            ["outstandingDebt"] = 0m, ["debtSide"] = "receivable", ["debtAttachmentId"] = proof,
            ["selectedStatements"] = new JsonArray(), ["noStatementsBasis"] = "All reconciled", ["settleUnbilled"] = false,
            ["statementResolutions"] = JsonSerializer.SerializeToNode((includeRevision ? new[] { statementId, revisionId } : new[] { statementId }).Select(id => new { statementId = id, disposition = "completed", basis = "Paid per reconciliation" })),
            ["periodResolutions"] = JsonSerializer.SerializeToNode(new[] { new { volumePeriodId = periodId, disposition = "completed", basis = "Reconciled" } })
        };
        public JsonNode Selected() => JsonSerializer.SerializeToNode((includeRevision ? new[] { statementId, revisionId } : new[] { statementId }).Select(id => new { statementId = id, amount = 100m, basis = "Outstanding balance", attachmentId = proof }))!;
        public Task Confirm(JsonObject result)
        {
            Request.Tasks.Add(new() { Stage = "legal", Status = "confirmed", SourceVersion = "v1" });
            Request.Tasks.Add(new() { Stage = "operations", Status = "confirmed", SourceVersion = "v1", Result = "{\"volumeDisposition\":\"supplemental\"}" });
            Request.Tasks.Add(new() { Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
            Request.Files.Add(new() { Id = proof });
            return new ContractExitService(this, this, null!, TimeProvider.System).Act(actor, Request.Code, "accounting",
                new(Request.Version, "confirm", null, "Reconciled", JsonSerializer.SerializeToElement(result), "v1", null), default);
        }
        public Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct) => Task.FromResult(new ContractExitBasis("v1", true, [], stage == "accounting" ? new
        {
            selectionRequired = true,
            statements = (includeRevision ? new[] { statementId, revisionId } : new[] { statementId }).Select(id => new { statementId = id, totalAmount = 100m, canSelect, originalStatementId = id == revisionId ? (Guid?)statementId : null }),
            unbilledTotal = unbilled ? 75m : (decimal?)null,
            unbilledPeriodIds = unbilled ? new[] { periodId } : Array.Empty<Guid>(),
            periods = new[] { new { volumePeriodId = periodId, billingPeriod = "2026-11" } }
        } : null));
        public Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<string> NextCode(string prefix, CancellationToken ct) => Task.FromResult(prefix + "000001");
        public Task<ContractExitParent> Parent(string code, bool locked, CancellationToken ct) => Task.FromResult(new ContractExitParent(Request.ContractId, "HD-TEST", "Contract", "Customer", Request.OwnerId, "active", 1, new(2026, 1, 1), new(2027, 1, 1), new(2025, 12, 1), null));
        public Task<ContractExitParent> Parent(Guid id, bool locked, CancellationToken ct) => Parent("", locked, ct);
        public Task<ContractExitCase> Find(string code, bool locked, CancellationToken ct) => Task.FromResult(Request);
        public Task<ContractExitCase?> Open(Guid id, CancellationToken ct) => Task.FromResult<ContractExitCase?>(Request);
        public Task<IReadOnlyList<ContractExitCase>> List(Actor actor, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContractExitCase>>([Request]);
        public Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string stage, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContractExitCandidate>>([]);
        public Task NotifyStage(ContractExitCase request, string stage, CancellationToken ct) => Task.CompletedTask;
        public Task<ContractExitDocument?> Document(Guid? id, CancellationToken ct) => Task.FromResult<ContractExitDocument?>(null);
        public Task SubmitDocument(ContractExitCase request, Actor actor, string title, string content, decimal value, CancellationToken ct) => Task.CompletedTask;
        public void Notify(ContractExitCase request, Guid recipient, string content) { }
        public void Audit(ContractExitCase request, Actor actor, string action) { }
        public void Add(ContractExitCase request) => throw new NotSupportedException();
        public Task Save(CancellationToken ct) => Task.CompletedTask;
    }
}
