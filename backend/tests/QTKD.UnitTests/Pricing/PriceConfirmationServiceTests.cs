using System.Text;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Pricing;

public sealed partial class PriceConfirmationServiceTests
{
    private static readonly Actor Staff = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Nguyễn Văn An");

    private static PriceListView View(PriceListStatus status = PriceListStatus.Draft, int version = 1) =>
        new(Guid.NewGuid(), "BG-000001", "HD-1", "Hợp đồng", new(2026, 1, 1), new(2026, 12, 31), "KH-1", "Khách", 1, status, new(2026, 3, 1), new(2026, 6, 30), "NV", DateTime.UtcNow,
            [new PriceListLineView(Guid.NewGuid(), "Lưu kho", null, null, "container", 85000, 8)], version, DateTime.UtcNow);

    private static (PriceConfirmationService Service, Repo Repo, Files Files) Make(PriceListView? view = null)
    {
        var repo = new Repo(view ?? View());
        var files = new Files();
        return (new PriceConfirmationService(repo, files, new Mail(), TimeProvider.System), repo, files);
    }

    private sealed class Viewable(params PriceListView[] lists) : IAreaPriceListSource
    {
        public Task<IReadOnlyList<PriceListView>> ViewableAsync(Actor actor, CancellationToken ct) => Task.FromResult<IReadOnlyList<PriceListView>>(lists);
        public Task<PriceListView?> NotifiedAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult<PriceListView?>(null);
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    public async Task Accounting_reads_a_viewable_list_without_customer_data_or_actions(string role)
    {
        var view = View(PriceListStatus.Effective);
        var service = new PriceConfirmationService(new Repo(view), new Files(), new Mail(), TimeProvider.System, new Viewable(view));
        var accountant = new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "Kế toán");

        var json = System.Text.Json.JsonSerializer.SerializeToElement(await service.Get(accountant, view.Code, default));

        Assert.Equal(view.Code, json.GetProperty("priceList").GetProperty("Code").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, json.GetProperty("customerContact").GetProperty("Email").ValueKind);
        Assert.False(json.GetProperty("confirmation").GetProperty("canSend").GetBoolean());
        Assert.Equal("NOT_FOUND", (await Fails(() => service.Get(accountant, "BG-KHAC", default))).Code);
        var list = System.Text.Json.JsonSerializer.SerializeToElement(await service.List(accountant, default));
        Assert.Equal(view.Code, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("Code").GetString());
    }

    private static SendPriceList Email() => new() { Channel = "Email", Recipient = "ha.le@minhphat.vn", Subject = "Bảng giá", Body = "Kính gửi" };
    private static Task<BusinessException> Fails(Func<Task> action) => Assert.ThrowsAsync<BusinessException>(action);
    private static string Today() => ContractCalendar.Today(TimeProvider.System).ToString("yyyy-MM-dd");
    private static Stream Doc() => new MemoryStream(Encoding.UTF8.GetBytes("pdf"));

    [Fact]
    public async Task Email_send_is_logged_with_sender_and_version()
    {
        var (service, repo, _) = Make();
        await service.Send(Staff, "BG-000001", Email(), default);
        var mail = Assert.Single(repo.Sends);
        Assert.Equal("Email", mail.Channel);
        Assert.Equal(1, mail.ContentVersion);
        Assert.Equal(Staff.Id, mail.CreatedBy);
        Assert.Equal(PriceConfirmationService.SendPurpose, mail.Purpose);
    }

    [Fact]
    public async Task Export_send_needs_recipient_format_and_valid_date()
    {
        var (service, repo, _) = Make();
        var e = await Fails(() => service.Send(Staff, "BG-000001", new() { Channel = "ExportFile", Format = "xls", HandoverDate = "2999-01-01" }, default));
        Assert.Equal("VALIDATION", e.Code);
        await service.Send(Staff, "BG-000001", new() { Channel = "ExportFile", RecipientName = "Lê Thu Hà", Format = "docx", HandoverDate = Today(), ContentVersion = 1 }, default, Guid.NewGuid());
        Assert.Equal("ExportFile", Assert.Single(repo.Sends).Channel);
    }

    [Fact]
    public async Task Email_needs_valid_recipient_and_subject()
    {
        var (service, repo, _) = Make();
        var bad = Email();
        bad.Recipient = "khong-hop-le";
        bad.Subject = " ";
        Assert.Equal("VALIDATION", (await Fails(() => service.Send(Staff, "BG-000001", bad, default))).Code);
        Assert.Empty(repo.Sends);
    }

    [Theory]
    [InlineData(PriceListStatus.Submitted)]
    [InlineData(PriceListStatus.Approved)]
    [InlineData(PriceListStatus.Cancelled)]
    public async Task Only_unapproved_lists_can_be_sent(PriceListStatus status)
    {
        var (service, _, _) = Make(View(status));
        Assert.Equal("PRICE_LIST_STATUS", (await Fails(() => service.Send(Staff, "BG-000001", Email(), default))).Code);
    }

    [Fact]
    public async Task Only_sales_staff_can_send()
    {
        var (service, _, _) = Make();
        var manager = new Actor(Guid.NewGuid(), "SalesManager", Guid.NewGuid(), "TP");
        Assert.Equal(403, (await Fails(() => service.Send(manager, "BG-000001", Email(), default))).Status);
    }

    [Fact]
    public async Task E1_response_without_document_is_not_saved_for_either_result()
    {
        var (service, repo, files) = Make();
        await service.Send(Staff, "BG-000001", Email(), default);
        foreach (var result in new[] { "Agreed", "Disagreed" })
        {
            var e = await Fails(() => service.Respond(Staff, "BG-000001", new() { Result = result, ResponseDate = Today(), Note = "Ý kiến" }, null, null, 0, default));
            Assert.Equal("DOCUMENT_REQUIRED", e.Code);
        }
        Assert.Empty(repo.Responses);
        Assert.Empty(files.Staged);
    }

    [Fact]
    public async Task Response_before_any_send_is_rejected()
    {
        var (service, repo, _) = Make();
        var e = await Fails(() => service.Respond(Staff, "BG-000001", new() { Result = "Agreed", ResponseDate = Today() }, Doc(), "mail.pdf", 3, default));
        Assert.Equal("NOT_SENT", e.Code);
        Assert.Empty(repo.Responses);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Agreed_list_of_an_unapproved_contract_is_submitted_with_the_contract_not_on_its_own(bool withContract, bool canSubmit)
    {
        var (service, _, _) = Make(View() with { WithContract = withContract });
        await service.Send(Staff, "BG-000001", Email(), default);
        await service.Respond(Staff, "BG-000001", new() { Result = "Agreed", ResponseDate = Today() }, Doc(), "mail.pdf", 3, default);

        var confirmation = System.Text.Json.JsonSerializer.SerializeToElement(await service.Get(Staff, "BG-000001", default)).GetProperty("confirmation");

        Assert.Equal(("Agreed", canSubmit, withContract), (confirmation.GetProperty("state").GetString(),
            confirmation.GetProperty("canSubmit").GetBoolean(), confirmation.GetProperty("withContract").GetBoolean()));
    }

    [Fact]
    public async Task Agreed_response_with_document_is_saved_and_unlocks_submission()
    {
        var (service, repo, _) = Make();
        await service.Send(Staff, "BG-000001", Email(), default);
        await service.Respond(Staff, "BG-000001", new() { Result = "Agreed", ResponseDate = Today(), Note = "OK" }, Doc(), "mail.pdf", 3, default);
        var response = Assert.Single(repo.Responses);
        Assert.Equal(CustomerResult.Agreed, response.Result);
        Assert.Equal(repo.Sends[0].Id, response.MailOutboxId);
        Assert.Contains("\"note\":\"OK\"", response.Snapshot);
    }

    [Fact]
    public async Task Failed_save_discards_the_uploaded_file()
    {
        var (service, repo, files) = Make();
        await service.Send(Staff, "BG-000001", Email(), default);
        repo.FailResponse = true;
        await Fails(() => service.Respond(Staff, "BG-000001", new() { Result = "Agreed", ResponseDate = Today() }, Doc(), "mail.pdf", 3, default));
        Assert.Single(files.Staged);
        Assert.Single(files.Discarded);
    }

    [Fact]
    public async Task Word_export_is_a_well_formed_docx_with_lines_and_response_block()
    {
        var (service, _, _) = Make();
        var file = await service.Export(Staff, "BG-000001", "docx", default);
        Assert.Equal("BG-000001_v1.docx", file.Name);
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(file.Content));
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        using var reader = new StreamReader(zip.GetEntry("word/document.xml")!.Open());
        var xml = reader.ReadToEnd();
        System.Xml.Linq.XDocument.Parse(xml); // throws when not well-formed
        Assert.Contains("BG-000001", xml);
        Assert.Contains("Lưu kho", xml);
        Assert.Contains("KHÔNG ĐỒNG Ý", xml);
        Assert.Contains("91.800", xml); // 85.000 + 8% VAT, vi-VN grouping
    }

    // ---- confirmation state -----------------------------------------------------------------------------------------

    private static PriceListSend Sent(int version, int minute = 0) =>
        new(Guid.NewGuid(), Guid.Empty, "Email", "a@b.vn", "s", "", version, null, new DateTime(2026, 11, 16, 9, minute, 0, DateTimeKind.Utc), "NV");

    private static PriceListResponse Resp(int version, CustomerResult result, int minute) =>
        new(Guid.NewGuid(), Guid.Empty, null, version, result, "d.pdf", "k", "application/pdf", 1, "{}", new DateTime(2026, 11, 16, 9, minute, 0, DateTimeKind.Utc), "NV");

    [Fact]
    public void Confirmation_states_follow_the_history()
    {
        Assert.Equal(ConfirmationState.NotSent, PriceConfirmation.Compute(1, [], []));
        Assert.Equal(ConfirmationState.Pending, PriceConfirmation.Compute(1, [Sent(1, 1)], []));
        Assert.Equal(ConfirmationState.Agreed, PriceConfirmation.Compute(1, [Sent(1, 1)], [Resp(1, CustomerResult.Agreed, 2)]));
        Assert.Equal(ConfirmationState.Disagreed, PriceConfirmation.Compute(1, [Sent(1, 1)], [Resp(1, CustomerResult.Disagreed, 2)]));
        // A resend after "không đồng ý" waits for a new response (A2).
        Assert.Equal(ConfirmationState.Pending, PriceConfirmation.Compute(1, [Sent(1, 1), Sent(1, 3)], [Resp(1, CustomerResult.Disagreed, 2)]));
        // Edited after agreeing (A6): the earlier agreement no longer counts until the new content is sent again.
        Assert.Equal(ConfirmationState.NeedsResend, PriceConfirmation.Compute(2, [Sent(1, 1)], [Resp(1, CustomerResult.Agreed, 2)]));
        Assert.Equal(ConfirmationState.Pending, PriceConfirmation.Compute(2, [Sent(1, 1), Sent(2, 5)], [Resp(1, CustomerResult.Agreed, 2)]));
    }

    // ---- fakes ----------------------------------------------------------------------------------------------------------

    private sealed class Mail : IPriceMailSender
    {
        public string LastHtml { get; private set; } = "";
        public Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct) { LastHtml = htmlBody; return Task.CompletedTask; }
    }

    private sealed class Files : IContractFileStorage
    {
        public List<StagedContractFile> Staged { get; } = [];
        public List<StagedContractFile> Discarded { get; } = [];
        public Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            var f = new StagedContractFile { Name = filename, Size = length, StorageKey = Guid.NewGuid().ToString("N") };
            Staged.Add(f);
            return Task.FromResult(f);
        }
        public void Discard(StagedContractFile file) => Discarded.Add(file);
        public Stream Open(FileMetadata file) => Stream.Null;
    }

    private sealed class Repo(PriceListView view) : IPriceListRepository
    {
        public List<MailOutbox> Sends { get; } = [];
        public List<CustomerResponse> Responses { get; } = [];
        public bool FailResponse { get; set; }
        public List<string> Notices { get; } = [];
        public Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult<PriceListView?>(view);
        public Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct) => Task.FromResult(new CustomerContact("Hà", "ha@x.vn"));
        public Task<PriceLink?> LinkAsync(Guid sendId, CancellationToken ct) =>
            Task.FromResult(Sends.Where(s => s.Id == sendId).Select(s => new PriceLink(view, s.CreatedBy!.Value)).FirstOrDefault());
        public Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult(new PriceActivity(
            Sends.Select(m => new PriceListSend(m.Id, view.Id, m.Channel, m.Recipient, m.Subject, m.Body, m.ContentVersion ?? 1, m.Payload, m.CreatedAt, "NV")).ToList(),
            Responses.Select(r => new PriceListResponse(r.CustomerResponseId, view.Id, r.MailOutboxId, r.Version!.Value, r.Result, r.DocumentName, r.DocumentPath, r.DocumentContentType, r.DocumentSize, r.Snapshot, r.RecordedAt, "NV")).ToList()));
        public async Task RecordSendAsync(Guid priceListId, int version, MailOutbox send, Func<Task>? deliver, CancellationToken ct) { if (deliver != null) await deliver(); Sends.Add(send); }
        public Task RecordResponseAsync(Guid priceListId, int version, CustomerResponse response, CancellationToken ct, Guid? onlySendId = null, string? notice = null)
        {
            if (notice != null) Notices.Add(notice);
            if (FailResponse) throw new BusinessException("PRICE_LIST_CHANGED");
            response.MailOutboxId = Sends[^1].Id;
            Responses.Add(response);
            return Task.CompletedTask;
        }
        public Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct) => Task.FromResult<PriceListResponse?>(null);
        public Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PriceContractItem>> AppendixItemsAsync(Guid contractId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceAppendix?> FindAppendixAsync(Actor actor, string appendixCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceAppendix?> FindAppendixAsync(Actor actor, Guid appendixId, CancellationToken ct) => throw new NotSupportedException();
        public Task<string> CreateAppendixDraftAsync(Actor actor, PriceAppendix appendix, PriceListView source, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct) => Task.FromResult<IReadOnlyList<PriceListView>>([view]);
        public Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct) => throw new NotSupportedException();
        public Task UpdateDraftAsync(Actor actor, Guid priceListId, int baseVersion, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, string reason, Func<Task> validate, CancellationToken ct) => throw new NotSupportedException();
        public Task<(DateOnly Earliest, DateOnly End)?> VersionDateRangeAsync(Guid parentId, DateOnly from, Guid? appendixId, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CancelAsync(Actor actor, Guid priceListId, int baseVersion, string reason, CancellationToken ct) => throw new NotSupportedException();
    }
}
