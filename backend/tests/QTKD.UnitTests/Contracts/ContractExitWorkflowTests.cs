using System.Text.Json;
using QTKD.Application.Features.ContractExits;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class ContractExitWorkflowTests
{
    [Theory]
    [InlineData(null, null, true)]
    [InlineData(100, null, false)]
    [InlineData(null, 0, false)]
    [InlineData(100, 101, false)]
    public async Task Unknown_preparation_value_is_not_forced_to_zero_but_reference_pair_must_be_consistent(int? gross, int? recovery, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operations");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var result = JsonSerializer.SerializeToElement(new {
            preparationReviewed = true,
            preparationItems = new[] { new { id = "unknown-prep", description = "Chi phí đang đối soát", category = "preparation-cost", scheduledOn = "2026-12-25", grossAmount = gross, recoverableAmount = recovery } },
            stopServiceOn = "2026-12-25", volumeDisposition = "none", settlementBasis = "Chưa thực hiện dịch vụ"
        });
        var service = new ContractExitService(store, new ActivityBasis(false), null!, new FixedClock());
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Giá trị sẽ đối soát", result, "v1", null);
        if (!allowed)
            Assert.Equal("CONTRACT_EXIT_PREPARATION_INVALID", (await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default))).Code);
        else {
            await service.Act(actor, store.Request.Code, "operations", action, default);
            using var saved = JsonDocument.Parse(store.Request.Tasks.Single(t => t.Stage == "operations").Result!);
            Assert.Equal(JsonValueKind.Null, saved.RootElement.GetProperty("preparationItems")[0].GetProperty("grossAmount").ValueKind);
            Assert.False(saved.RootElement.TryGetProperty("totalReceivable", out _));
        }
    }

    [Theory]
    [InlineData("OperationsManager", true)]
    [InlineData("AccountingManager", false)]
    [InlineData("LegalManager", false)]
    public async Task Only_the_manager_of_the_stage_may_work_on_it_once_self_assigned(string role, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "Manager", managedDepartmentId: Guid.NewGuid());
        var store = new CaseStore(actor.Id);
        var action = new ContractExitAction(store.Request.Version, "save", null, "Đang rà soát", null, null, null);
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        if (allowed) await service.Act(actor, store.Request.Code, "operations", action, default);
        else Assert.Contains((await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default))).Code, new[] { "FORBIDDEN", "NOT_FOUND" });
    }

    [Fact]
    public async Task Legacy_ready_case_without_preparation_review_cannot_bypass_new_board_checks()
    {
        var store = new CaseStore(Guid.NewGuid());
        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Sales");
        var legal = store.Request.Tasks.Single(t => t.Stage == "legal");
        legal.Result = JsonSerializer.Serialize(new { clause = "Điều 9", responsibleParty = "customer", obligation = new[] { "cancellation-fee" }, calculationBasis = "Theo thỏa thuận" });
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        operations.Result = "{\"noCosts\":true}";
        store.Request.Tasks.Add(new() { Stage = "accounting", Status = "confirmed", SourceVersion = "v1",
            Result = "{\"noCharges\":true,\"noChargesBasis\":\"Không phát sinh\",\"totalReceivable\":0,\"totalPayable\":0}" });
        store.Request.Status = "ready";
        var error = await Assert.ThrowsAsync<BusinessException>(() => new ContractExitService(store, new Basis(), null!, new FixedClock())
            .SubmitApproval(owner, store.Request.Code, store.Request.Version, default));
        Assert.Equal("CONTRACT_EXIT_PREPARATION_REVIEW_REQUIRED", error.Code);
        Assert.Null(store.Request.DocumentId);
    }

    [Theory]
    [InlineData(false, 0, "2026-12-25", "CONTRACT_EXIT_PREPARATION_REVIEW_REQUIRED")]
    [InlineData(true, 101, "2026-12-25", "CONTRACT_EXIT_PREPARATION_INVALID")]
    [InlineData(true, 0, "2026-12-24", "CONTRACT_EXIT_SCOPE_REQUIRED")]
    [InlineData(true, 0, "2026-12-25", null)]
    public async Task Total_termination_requires_preparation_review_and_exact_contract_end_date(bool reviewed, int recovery, string stop, string? expected)
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operations");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var result = JsonSerializer.SerializeToElement(new {
            preparationReviewed = reviewed,
            preparationItems = new[] { new { id = "prep-1", description = "Xe đã chuẩn bị", category = "preparation-cost", scheduledOn = "2026-12-25", grossAmount = 100m, recoverableAmount = recovery } },
            stopServiceOn = stop, volumeDisposition = "none", settlementBasis = "Chưa thực hiện dịch vụ"
        });
        var service = new ContractExitService(store, new ActivityBasis(false), null!, new FixedClock());
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Đã đối soát", result, "v1", null);
        if (expected is not null)
            Assert.Equal(expected, (await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default))).Code);
        else {
            await service.Act(actor, store.Request.Code, "operations", action, default);
            var task = store.Request.Tasks.Single(t => t.Stage == "operations");
            Assert.Equal("confirmed", task.Status);
            Assert.False(JsonDocument.Parse(task.Result!).RootElement.TryGetProperty("totalReceivable", out _));
        }
    }

    [Theory]
    [InlineData("minimum-commitment", "committed-volume", 0, "prep-1", true)]
    [InlineData("preparation-cost", "preparation-cost", 0, "prep-1", true)]
    [InlineData("minimum-commitment", "committed-volume", -1, "prep-1", false)]
    [InlineData("preparation-cost", "preparation-cost", 0, "another-contract-item", false)]
    public async Task Preparation_money_requires_confirmed_legal_basis_and_scoped_operations_source(string kind, string category, int legalIndex, string referencedId, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = "termination";
        store.Request.Tasks.Single(t => t.Stage == "legal").Result = JsonSerializer.Serialize(new {
            items = new[] { new { clause = "Điều 8", responsibleParty = "customer", obligation = new[] { kind }, calculationBasis = "Chi phí thực tế sau thu hồi", preparationItemIds = new[] { referencedId } } }
        });
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        operations.Result = JsonSerializer.Serialize(new { preparationReviewed = true, preparationItems = new[] { new { id = "prep-1", description = "Cam kết/chuẩn bị", category, scheduledOn = "2026-12-25", quantity = 10m, unit = "tấn", grossAmount = 100m, recoverableAmount = 20m } } });
        store.Request.Tasks.Add(new() { Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var result = JsonSerializer.SerializeToElement(new {
            charges = new[] { new { kind, side = "receivable", amount = 80m, basis = "Đối soát khoản được Pháp lý xác nhận", dueOn = "2026-12-25", legalItemIndex = legalIndex } }, outstandingDebt = 0m,
            selectedStatements = Array.Empty<object>(), settleUnbilled = false
        });
        var service = new ContractExitService(store, new SelectionBasis(), null!, new FixedClock());
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Đã đối soát", result, "v1", null);
        if (!allowed)
            Assert.Equal("CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "accounting", action, default))).Code);
        else {
            await service.Act(actor, store.Request.Code, "accounting", action, default);
            Assert.Equal(80m, JsonDocument.Parse(store.Request.Tasks.Single(t => t.Stage == "accounting").Result!).RootElement.GetProperty("totalReceivable").GetDecimal());
        }
    }

    [Theory]
    [InlineData("in-progress", "review")]
    [InlineData("negotiating", "negotiating")]
    [InlineData("confirmed", "ready")]
    public void Ready_requires_all_three_confirmations(string legalStatus, string expected)
    {
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Tasks.Single(t => t.Stage == "legal").Status = legalStatus;
        store.Request.Tasks.Single(t => t.Stage == "operations").Status = "confirmed";
        store.Request.Tasks.Add(new() { Stage = "accounting", Status = "confirmed" });
        Assert.Equal(expected, ContractExitService.CaseStatus(store.Request));
    }

    [Fact]
    public async Task Editing_upstream_invalidates_old_accounting_confirmation_and_preserves_history()
    {
        var actor = new Actor(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Legal");
        var store = new CaseStore(Guid.NewGuid());
        var legal = store.Request.Tasks.Single(t => t.Stage == "legal");
        legal.Status = "in-progress";
        legal.AssigneeId = actor.Id;
        store.Request.Tasks.Single(t => t.Stage == "operations").Status = "confirmed";
        var accounting = new ContractExitTask { Stage = "accounting", Status = "confirmed", SourceVersion = "v1",
            Result = "{}", ConfirmedAt = DateTime.UtcNow, AssigneeId = Guid.NewGuid() };
        store.Request.Tasks.Add(accounting);
        await new ContractExitService(store, new Basis(), null!, new FixedClock()).Act(actor, store.Request.Code, "legal",
            new(store.Request.Version, "save", null, "Sửa căn cứ", JsonSerializer.SerializeToElement(new { clause = "Changed" }), null, null), default);
        Assert.Equal("in-progress", accounting.Status);
        Assert.Null(accounting.SourceVersion);
        Assert.Null(accounting.ConfirmedAt);
        Assert.NotEqual("ready", store.Request.Status);
        Assert.Single(JsonDocument.Parse(accounting.History).RootElement.EnumerateArray());
    }

    [Fact]
    public async Task No_costs_confirmation_preserves_but_ignores_hidden_draft_costs()
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new {
            preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true,
            costs = new[] { new { description = "Unfinished draft", amount = -100m, date = "2027-01-01" } }
        });
        await service.Act(actor, store.Request.Code, "operations",
            new(store.Request.Version, "confirm", null, "Không phát sinh chi phí theo đối soát", result, "v1", null), default);
        var task = store.Request.Tasks.Single(t => t.Stage == "operations");
        Assert.Equal("confirmed", task.Status);
        using var saved = JsonDocument.Parse(task.Result!);
        Assert.True(saved.RootElement.GetProperty("noCosts").GetBoolean());
        Assert.Single(saved.RootElement.GetProperty("costs").EnumerateArray());
    }

    [Fact]
    public async Task Negotiation_is_a_recorded_state_that_sales_closes()
    {
        var actor = new Actor(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Legal");
        var store = new CaseStore(Guid.NewGuid());
        var legal = store.Request.Tasks.Single(t => t.Stage == "legal");
        legal.AssigneeId = actor.Id;
        legal.Status = "in-progress";
        legal.SourceVersion = null;
        store.Request.Tasks.Single(t => t.Stage == "operations").Status = "confirmed";
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        await service.Act(actor, store.Request.Code, "legal",
            new(store.Request.Version, "negotiate", null, "Hợp đồng chưa có điều khoản phí chấm dứt", null, null, null), default);
        Assert.Equal("negotiating", legal.Status);
        Assert.Equal("negotiating", store.Request.Status);
        Assert.Contains(store.Request.OwnerId, store.Recipients);
        Assert.DoesNotContain(store.Request.Tasks, t => t.Stage == "accounting");
        var round = JsonDocument.Parse(store.Request.Negotiations).RootElement[0];
        Assert.Equal("open", round.GetProperty("status").GetString());

        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Sales");
        await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "legal",
            new(store.Request.Version, "confirm", null, "x", null, "v1", null), default));
        await service.RecordNegotiation(owner, store.Request.Code, round.GetProperty("id").GetGuid(),
            new(store.Request.Version, "agreed", "Khách hàng chịu 1 tháng phí", "Đồng ý", []), default);
        Assert.Equal("in-progress", legal.Status);
        Assert.Equal("review", store.Request.Status);
        Assert.Contains(actor.Id, store.Recipients);
        var closed = JsonDocument.Parse(store.Request.Negotiations).RootElement[0];
        Assert.Equal("closed", closed.GetProperty("status").GetString());
        Assert.Equal("agreed", closed.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Supplement_request_lists_items_and_needs_a_sales_response()
    {
        var actor = new Actor(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Legal");
        var store = new CaseStore(Guid.NewGuid());
        var legal = store.Request.Tasks.Single(t => t.Stage == "legal");
        legal.AssigneeId = actor.Id;
        legal.Status = "in-progress";
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        await service.Act(actor, store.Request.Code, "legal",
            new(store.Request.Version, "supplement", null, null, null, null, null, ["Văn bản đề nghị của khách hàng"]), default);
        Assert.Equal("revision-requested", legal.Status);
        var round = JsonDocument.Parse(store.Request.Negotiations).RootElement[0];
        Assert.Equal("supplement", round.GetProperty("type").GetString());
        Assert.Equal("Văn bản đề nghị của khách hàng", round.GetProperty("items")[0].GetString());

        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Sales");
        var missing = await Assert.ThrowsAsync<BusinessException>(() => service.Submit(owner, store.Request.Code, store.Request.Version, default));
        Assert.Equal("CONTRACT_EXIT_RESPONSE_REQUIRED", missing.Code);
        await service.RecordNegotiation(owner, store.Request.Code, round.GetProperty("id").GetGuid(),
            new(store.Request.Version, "supplemented", "Đã tải văn bản đề nghị ngày 05/12", null, []), default);
        Assert.Equal("in-progress", legal.Status);
        Assert.Contains(actor.Id, store.Recipients);
    }


    [Theory]
    [InlineData(0, false, true)]
    [InlineData(100, false, false)]
    [InlineData(0, true, false)]
    public async Task Accounting_proof_is_optional_only_for_zero_debt_without_supplied_proof(int amount, bool invalidProof, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = "termination";
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var service = new ContractExitService(store, new SelectionBasis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new {
            charges = new[] { new { kind = "termination-fee", side = "receivable", amount = 0m, basis = "Miễn phí" } },
            outstandingDebt = amount, debtSide = "receivable", debtAttachmentId = invalidProof ? Guid.NewGuid().ToString() : null,
            additionalDebtBasis = "Công nợ đối soát", selectedStatements = Array.Empty<object>(),
            noStatementsBasis = "Không có kỳ thanh toán", settleUnbilled = false
        });
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Đã đối soát không còn công nợ", result, "v1", null);
        if (allowed)
        {
            await service.Act(actor, store.Request.Code, "accounting", action, default);
            Assert.Equal("ready", store.Request.Status);
        }
        else
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "accounting", action, default));
            Assert.Equal("CONTRACT_EXIT_DEBT_EVIDENCE_REQUIRED", error.Code);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_activity_confirmation_does_not_require_price_or_locked_period_but_rejects_existing_volume(bool activity)
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var service = new ContractExitService(store, new ActivityBasis(activity), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new {
            preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-25", volumeDisposition = "none", settlementBasis = "Đã kiểm tra, chưa phát sinh dịch vụ"
        });
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Xác nhận không phát sinh", result, "v1", null);
        if (activity)
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default));
            Assert.Equal("CONTRACT_EXIT_VOLUME_ACTIVITY_EXISTS", error.Code);
        }
        else
        {
            await service.Act(actor, store.Request.Code, "operations", action, default);
            Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
            Assert.Contains(store.Request.Tasks, t => t.Stage == "accounting");
        }
    }

    private sealed class ActivityBasis(bool activity) : IContractExitBasis
    {
        public Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct) =>
            Task.FromResult(new ContractExitBasis("v1", true, [], new { hasVolumeActivity = activity }));
    }

    [Fact]
    public async Task Future_termination_can_confirm_scope_with_supplemental_settlement_plan()
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new
        {
            preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-25", volumeDisposition = "supplemental",
            settlementBasis = "Chốt sản lượng đến ngày ngừng dịch vụ",
            supplementalDeadline = "2026-12-28", supplementalResponsible = "company",
            settledPeriodFingerprint = "stale", settledPeriodId = Guid.NewGuid(), settledPeriodRevision = 1
        });
        await service.Act(actor, store.Request.Code, "operations",
            new(store.Request.Version, "confirm", null, "Xác nhận phạm vi", result, "v1", null), default);
        Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
        Assert.Contains(store.Request.Tasks, t => t.Stage == "accounting");
        using var saved = JsonDocument.Parse(store.Request.Tasks.Single(t => t.Stage == "operations").Result!);
        Assert.False(saved.RootElement.TryGetProperty("settledPeriodFingerprint", out _));
        Assert.False(saved.RootElement.TryGetProperty("settledPeriodId", out _));
        Assert.False(saved.RootElement.TryGetProperty("settledPeriodRevision", out _));
    }

    [Fact]
    public async Task Selected_statements_from_another_contract_are_rejected()
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = "termination";
        store.Request.Tasks.Single(t => t.Stage == "operations").Status = "confirmed";
        store.Request.Tasks.Single(t => t.Stage == "operations").SourceVersion = "v1";
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var proof = Guid.NewGuid();
        store.Request.Files.Add(new() { Id = proof, CaseId = store.Request.Id });
        var basis = new SelectionBasis();
        var service = new ContractExitService(store, basis, null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new
        {
            charges = new[] { new { kind = "termination-fee", side = "receivable", amount = 0m, basis = "Miễn phí" } },
            outstandingDebt = 0m, debtSide = "receivable", debtAttachmentId = proof,
            selectedStatements = new[] { new { statementId = Guid.NewGuid(), amount = 100m, basis = "Đối soát", attachmentId = proof } }
        });
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "accounting",
            new(store.Request.Version, "confirm", null, "Đối soát", result, "v1", null), default));
        Assert.Equal("CONTRACT_EXIT_STATEMENT_INVALID", error.Code);
    }

    private sealed class SelectionBasis : IContractExitBasis
    {
        public Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct) =>
            Task.FromResult(new ContractExitBasis("v1", true, [],
                stage == "accounting" ? new { selectionRequired = true, statements = Array.Empty<object>() } : null));
    }

    [Fact]
    public async Task Accounting_can_complete_before_effective_date_with_supplemental_obligations()
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        operations.Result = JsonSerializer.Serialize(new {
            preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-25", volumeDisposition = "supplemental",
            settlementBasis = "Sản lượng đến ngày ngừng dịch vụ",
            supplementalDeadline = "2026-12-28", supplementalResponsible = "company"
        });
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var proof = Guid.NewGuid();
        store.Request.Files.Add(new() { Id = proof, CaseId = store.Request.Id });
        var service = new ContractExitService(store, new SelectionBasis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new {
            charges = new[] { new { kind = "termination-fee", side = "receivable", amount = 100m, basis = "Thỏa thuận chấm dứt", dueOn = "2026-12-25" } },
            outstandingDebt = 0m, debtSide = "receivable", debtAttachmentId = proof,
            selectedStatements = Array.Empty<object>(), settleUnbilled = false
        });
        await service.Act(actor, store.Request.Code, "accounting",
            new(store.Request.Version, "confirm", null, "Xác nhận nghĩa vụ và phần quyết toán bổ sung", result, "v1", null), default);
        Assert.Equal("ready", store.Request.Status);
        var accounting = store.Request.Tasks.Single(t => t.Stage == "accounting");
        Assert.Equal("confirmed", accounting.Status);
        using var saved = JsonDocument.Parse(accounting.Result!);
        Assert.True(saved.RootElement.GetProperty("hasSupplementalSettlement").GetBoolean());
        Assert.Equal(100m, saved.RootElement.GetProperty("totalReceivable").GetDecimal());
        Assert.Contains("supplementalDeadline", operations.Result);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("confirm")]
    public async Task Legal_exemption_can_be_saved_and_confirmed_without_attachment(string action)
    {
        var actor = new Actor(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Legal");
        var store = new CaseStore(Guid.NewGuid());
        var task = store.Request.Tasks.Single(t => t.Stage == "legal");
        task.AssigneeId = actor.Id;
        task.Status = "in-progress";
        var service = new ContractExitService(store, new Basis(), null!, TimeProvider.System);
        var result = JsonSerializer.SerializeToElement(new
        {
            clause = "Điều 5", responsibleParty = "customer", obligation = "Miễn trừ",
            calculationBasis = "Thỏa thuận", exemption = "Hai bên thống nhất miễn trừ"
        });
        await service.Act(actor, store.Request.Code, "legal",
            new(store.Request.Version, action, null, "Đã rà soát", result, "v1", null), default);
        Assert.Empty(store.Request.Files);
        Assert.Equal(action == "confirm" ? "confirmed" : "in-progress", task.Status);
    }


    [Fact]
    public async Task Legal_review_records_several_clauses_and_checks_each()
    {
        var actor = new Actor(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Legal");
        var store = new CaseStore(Guid.NewGuid());
        var task = store.Request.Tasks.Single(t => t.Stage == "legal");
        task.AssigneeId = actor.Id;
        task.Status = "in-progress";
        var service = new ContractExitService(store, new Basis(), null!, TimeProvider.System);
        ContractExitAction Confirm(object result) => new(store.Request.Version, "confirm", null, "Đã rà soát", JsonSerializer.SerializeToElement(result), "v1", null);
        var fee = new { clause = "Điều 9", responsibleParty = "customer", obligation = new[] { "cancellation-fee" }, calculationBasis = "1 tháng phí" };

        var missing = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "legal",
            Confirm(new { items = new object[] { fee, new { clause = "Điều 11", responsibleParty = "customer", obligation = new[] { "penalty" } } } }), default));
        Assert.Equal("CONTRACT_EXIT_LEGAL_RESULT_REQUIRED", missing.Code);
        await service.Act(actor, store.Request.Code, "legal", Confirm(new { items = new object[] { fee,
            new { clause = "Điều 11", responsibleParty = "customer", obligation = new[] { "penalty" }, calculationBasis = "8% giá trị vi phạm" } } }), default);
        Assert.Equal("confirmed", task.Status);
        var text = ContractExitDocumentText.Compose(store.Request, await store.Parent("HD-1", false, default));
        Assert.Contains("Điều 9", text);
        Assert.Contains("Điều 11", text);

        var statementId = Guid.NewGuid();
        var reference = JsonSerializer.SerializeToNode(new
        {
            contract = new { contractValue = 1000000 },
            appendices = new[] { new { code = "PL-1", title = "Gia hạn", status = "Signed", effectiveFrom = "2026-01-01" } },
            priceLists = new[] { new { code = "BG-1", versionNo = 2, status = "Effective", effectiveFrom = "2026-01-01", effectiveTo = "2026-12-31",
                lines = new[] { new { service = "Lưu kho", area = "Kho A", unit = "m2", unitPrice = 100, taxRate = 10 } } } },
            volumePeriods = new[] { new { id = Guid.NewGuid(), billingPeriod = "2026-11", status = "Locked",
                lines = new[] { new { service = "Lưu kho", area = "Kho A", unit = "m2", quantity = 3 } } } },
            statements = new[] { new { id = statementId, billingPeriod = "2026-11", status = "Issued", subtotal = 300, taxAmount = 30, totalAmount = 330, revision = false } },
        });
        var full = ContractExitDocumentText.Compose(store.Request, await store.Parent("HD-1", false, default), reference);
        Assert.Contains("## Phụ lục đã ký", full);
        Assert.Contains("| PL-1 | Gia hạn | Đã ký |", full);
        Assert.Contains("## Bảng giá BG-1 v2", full);
        Assert.Contains("| Lưu kho | Kho A | m2 | 100 đ | 10% |", full);
        Assert.Contains("| 2026-11 | Đã khóa | Lưu kho | Kho A | 3 | m2 |", full);
        Assert.Contains("| 2026-11 | Đã phát hành | 300 đ | 30 đ | 330 đ |", full);
    }

    [Fact]
    public async Task Official_costs_cannot_include_future_estimates()
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        var proof = Guid.NewGuid();
        store.Request.Files.Add(new() { Id = proof, CaseId = store.Request.Id });
        var result = JsonSerializer.SerializeToElement(new
        {
            preparationReviewed = true, preparationItems = Array.Empty<object>(), costs = new[] { new { description = "Estimated handling", amount = 100m, date = "2026-12-10", attachmentId = proof } }
        });
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations",
            new(store.Request.Version, "confirm", null, "Đã kiểm tra", result, "v1", null), default));
        Assert.Equal("CONTRACT_EXIT_INVALID_COST", error.Code);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task Accounting_is_queued_only_once_after_both_official_confirmations()
    {
        var assigned = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var repository = new CaseStore(assigned.Id);
        var service = new ContractExitService(repository, new Basis(), null!, TimeProvider.System);
        var request = repository.Request;
        var result = JsonSerializer.SerializeToElement(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true });
        ContractExitAction Action(string action) => new(request.Version, action, null, "Đã đối chiếu", result, "v1", null);

        var denied = await Assert.ThrowsAsync<BusinessException>(() => service.Act(
            new Actor(Guid.NewGuid(), "OperationsStaff", assigned.DepartmentId, "Other"), request.Code, "operations", Action("confirm"), default));
        Assert.Equal(404, denied.Status);
        await service.Act(assigned, request.Code, "operations", Action("save"), default);
        Assert.Equal("in-progress", request.Tasks.Single(t => t.Stage == "operations").Status);
        Assert.DoesNotContain(request.Tasks, t => t.Stage == "accounting");
        Assert.Equal(0, repository.AccountingNotifications);

        await service.Act(assigned, request.Code, "operations", Action("confirm"), default);
        Assert.Equal("unassigned", Assert.Single(request.Tasks, t => t.Stage == "accounting").Status);
        Assert.Equal(1, repository.AccountingNotifications);
        await Assert.ThrowsAsync<BusinessException>(() => service.Act(assigned, request.Code, "operations", Action("confirm"), default));
        Assert.Equal(1, repository.AccountingNotifications);
    }

    private sealed class Basis : IContractExitBasis
    {
        public Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct) =>
            Task.FromResult(new ContractExitBasis("v1", true, [], null));
    }

    private sealed class CaseStore : IContractExitRepository
    {
        public ContractExitCase Request { get; }
        public int AccountingNotifications { get; private set; }

        public CaseStore(Guid operationsAssignee)
        {
            var id = Guid.NewGuid();
            Request = new()
            {
                Id = id, Code = "HS-1", ContractId = Guid.NewGuid(),
                OwnerId = Guid.NewGuid(), Kind = "cancellation", Status = "review",
                EffectiveOn = new(2026, 12, 13), RequestedOn = new(2026, 12, 7),
                Tasks =
                [
                    new() { CaseId = id, Stage = "legal", Status = "confirmed", SourceVersion = "v1" },
                    new() { CaseId = id, Stage = "operations", Status = "in-progress", AssigneeId = operationsAssignee }
                ]
            };
        }

        public Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<string> NextCode(string prefix, CancellationToken ct) => Task.FromResult(prefix + "000001");
        public Task<ContractExitParent> Parent(Guid id, bool locked, CancellationToken ct) => Parent("HD-1", locked, ct);
        public Task<ContractExitParent> Parent(string code, bool locked, CancellationToken ct) => Task.FromResult(
            new ContractExitParent(Request.ContractId, code, "Contract", "Customer", Request.OwnerId,
                "signed", 1, new(2026, 12, 20), new(2027, 12, 20), new(2026, 12, 1), null));
        public Task<ContractExitCase> Find(string code, bool locked, CancellationToken ct) => Task.FromResult(Request);
        public Task<ContractExitCase?> Open(Guid contractId, CancellationToken ct) => Task.FromResult<ContractExitCase?>(Request);
        public Task<IReadOnlyList<ContractExitCase>> List(Actor actor, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ContractExitCase>>([Request]);
        public Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string stage, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ContractExitCandidate>>([]);
        public ContractExitDocument? Doc;
        public string? SubmittedContent;
        public Task<ContractExitDocument?> Document(Guid? id, CancellationToken ct) => Task.FromResult(id is null ? null : Doc);
        public Task SubmitDocument(ContractExitCase request, Actor actor, string title, string content, decimal value, CancellationToken ct)
        {
            request.DocumentId ??= Guid.NewGuid();
            Doc = new(request.DocumentId.Value, request.Code, "UnderReview", (Doc?.Version ?? 0) + 1, []);
            SubmittedContent = content;
            return Task.CompletedTask;
        }
        public Task NotifyStage(ContractExitCase request, string stage, CancellationToken ct)
        {
            if (stage == "accounting") AccountingNotifications++;
            return Task.CompletedTask;
        }
        public List<Guid> Recipients { get; } = [];
        public void Notify(ContractExitCase request, Guid recipient, string content) => Recipients.Add(recipient);
        public void Audit(ContractExitCase request, Actor actor, string action) { }
        public void Add(ContractExitCase request) => throw new NotSupportedException();
        public Task Save(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task Zero_debt_needs_no_debt_side()
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = "termination";
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var service = new ContractExitService(store, new SelectionBasis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new { noCharges = true, noChargesBasis = "Không có điều khoản phạt", outstandingDebt = 0m });
        await service.Act(actor, store.Request.Code, "accounting",
            new(store.Request.Version, "confirm", null, "Đã đối soát", result, "v1", null), default);
        Assert.Equal("ready", store.Request.Status);
    }

    [Theory]
    [InlineData("cancellation", "termination-fee", "receivable")]
    [InlineData("termination", "cancellation-fee", "receivable")]
    [InlineData("cancellation", "refund", "receivable")]
    [InlineData("cancellation", "deposit", "receivable")]
    public async Task Charge_kind_must_match_request_kind_and_direction(string kind, string chargeKind, string side)
    {
        var actor = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accountant");
        var store = new CaseStore(Guid.NewGuid());
        store.Request.Kind = kind;
        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = actor.Id });
        var service = new ContractExitService(store, new SelectionBasis(), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new
        {
            charges = new[] { new { kind = chargeKind, side, amount = 0m, basis = "Theo hợp đồng" } }, outstandingDebt = 0m
        });
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "accounting",
            new(store.Request.Version, "confirm", null, "Đã đối soát", result, "v1", null), default));
        Assert.Equal("CONTRACT_EXIT_INVALID_CHARGE", error.Code);
    }

    [Fact]
    public async Task Reconfirmation_after_reopen_notifies_the_accountant()
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        var accountant = Guid.NewGuid();
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "in-progress", AssigneeId = accountant });
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        await service.Act(actor, store.Request.Code, "operations", new(store.Request.Version, "confirm", null, "Xác nhận lại",
            JsonSerializer.SerializeToElement(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true }), "v1", null), default);
        Assert.Contains(accountant, store.Recipients);
        Assert.Single(store.Request.Tasks, t => t.Stage == "accounting");
        Assert.Equal(0, store.AccountingNotifications);
    }

    [Theory]
    [InlineData("Locked", true)]
    [InlineData("Confirmed", false)]
    public async Task Settled_volume_requires_every_earlier_period_with_volume_locked(string earlierStatus, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2026, 12, 25);
        var service = new ContractExitService(store, new PeriodsBasis(earlierStatus), null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-25", volumeDisposition = "settled", settlementBasis = "Đến 25/12" });
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Đã chốt", result, "v1", null);
        if (allowed)
        {
            await service.Act(actor, store.Request.Code, "operations", action, default);
            Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
        }
        else
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default));
            Assert.Equal("CONTRACT_EXIT_VOLUME_NOT_SETTLED", error.Code);
        }
    }

    [Theory]
    [InlineData("Open", true)]
    [InlineData("Confirmed", false)]
    public async Task Settled_volume_before_the_stop_date_needs_only_closed_months_locked(string currentMonthStatus, bool allowed)
    {
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Operator");
        var store = new CaseStore(actor.Id);
        store.Request.Kind = "termination";
        store.Request.EffectiveOn = new(2027, 1, 31);
        var basis = new PeriodsBasis("Locked", "2026-12-10", currentMonthStatus, allowed ? "2026-12" : "2026-11");
        var service = new ContractExitService(store, basis, null!, new FixedClock());
        var result = JsonSerializer.SerializeToElement(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2027-01-31", volumeDisposition = "settled", settlementBasis = "Đến 31/01" });
        var action = new ContractExitAction(store.Request.Version, "confirm", null, "Đã chốt", result, "v1", null);
        if (allowed)
        {
            await service.Act(actor, store.Request.Code, "operations", action, default);
            Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
        }
        else
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => service.Act(actor, store.Request.Code, "operations", action, default));
            Assert.Equal("CONTRACT_EXIT_VOLUME_NOT_SETTLED", error.Code);
        }
    }

    private sealed class PeriodsBasis(string earlierStatus, string today = "2026-12-31", string currentStatus = "Locked", string currentPeriod = "2026-12") : IContractExitBasis
    {
        public Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct) =>
            Task.FromResult(new ContractExitBasis("v1", true, [], new
            {
                today,
                officialPeriods = new[] { new { volumePeriodId = Guid.NewGuid(), billingPeriod = "2026-12", revision = 1, fingerprint = "f" } },
                volumePeriods = new[]
                {
                    new { billingPeriod = "2026-11", status = earlierStatus, lineCount = 3 },
                    new { billingPeriod = currentPeriod, status = currentStatus, lineCount = 1 },
                }
            }));
    }

    [Fact]
    public async Task Ready_case_is_sent_to_the_board_and_locked_until_revision()
    {
        var store = new CaseStore(Guid.NewGuid());
        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Sales");
        var service = new ContractExitService(store, new Basis(), null!, new FixedClock());
        var notReady = await Assert.ThrowsAsync<BusinessException>(() => service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default));
        Assert.Equal("CONTRACT_EXIT_NOT_READY", notReady.Code);

        var operations = store.Request.Tasks.Single(t => t.Stage == "operations");
        operations.Status = "confirmed";
        operations.SourceVersion = "v1";
        operations.Result = JsonSerializer.Serialize(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true });
        store.Request.Tasks.Single(t => t.Stage == "legal").Result = JsonSerializer.Serialize(new { clause = "Điều 9", obligation = new[] { "cancellation-fee" }, responsibleParty = "customer", calculationBasis = "Theo thỏa thuận" });
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "confirmed", SourceVersion = "v1",
            Result = JsonSerializer.Serialize(new { charges = new[] { new { kind = "cancellation-fee", side = "receivable", amount = 2000000m, basis = "Thỏa thuận", dueOn = "2026-12-13" } },
                totalReceivable = 2000000m, totalPayable = 0m }) });
        store.Request.Status = ContractExitService.CaseStatus(store.Request);

        await service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default);
        Assert.NotNull(store.Request.DocumentId);
        Assert.Contains("Điều 9", store.SubmittedContent);
        Assert.Contains("Phí hủy ngang", store.SubmittedContent);
        Assert.Contains("2.000.000 đ", store.SubmittedContent);

        var locked = await Assert.ThrowsAsync<BusinessException>(() => service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default));
        Assert.Equal("CONTRACT_EXIT_IN_APPROVAL", locked.Code);
        store.Doc = store.Doc! with { Status = "RevisionRequested" };
        await service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default);
        Assert.Equal(2, store.Doc.Version);
    }

    private sealed class AfterStartClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 21, 5, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task Cancellation_cannot_be_sent_to_the_board_once_the_contract_has_started()
    {
        var store = new CaseStore(Guid.NewGuid());
        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Sales");
        foreach (var task in store.Request.Tasks) { task.Status = "confirmed"; task.SourceVersion = "v1"; }
        store.Request.Tasks.Add(new() { CaseId = store.Request.Id, Stage = "accounting", Status = "confirmed", SourceVersion = "v1",
            Result = JsonSerializer.Serialize(new { noCharges = true, totalReceivable = 0m, totalPayable = 0m }) });
        store.Request.Status = ContractExitService.CaseStatus(store.Request);
        var service = new ContractExitService(store, new Basis(), null!, new AfterStartClock());

        var error = await Assert.ThrowsAsync<BusinessException>(() => service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default));
        Assert.Equal("CONTRACT_EXIT_EFFECTIVE_DATE_PASSED", error.Code);
        Assert.Null(store.Request.DocumentId);
    }
}
