using System.Text.RegularExpressions;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Pricing;

public sealed partial class PriceConfirmationServiceTests
{
    private static async Task<(PriceConfirmationService Service, Repo Repo, Mail Mail, string Token)> SentWithLink()
    {
        var repo = new Repo(View());
        var mail = new Mail();
        var service = new PriceConfirmationService(repo, new Files(), mail, TimeProvider.System,
            links: new() { PublicBaseUrl = "https://qtkd.test", LinkLifetimeHours = 1 });
        await service.Send(Staff, "BG-000001", Email(), default);
        return (service, repo, mail, Regex.Match(mail.LastHtml, "price-responses/public/([0-9A-F]+)").Groups[1].Value);
    }

    [Fact]
    public async Task Customer_agrees_through_the_emailed_link_once()
    {
        var (service, repo, _, token) = await SentWithLink();
        Assert.Null((await service.PublicView(token, default)).Result);

        var answered = await service.PublicRespond(token, new("Agreed", null), default);
        await service.PublicRespond(token, new("Disagreed", "Đổi ý"), default);

        Assert.Equal("Agreed", answered.Result);
        var saved = Assert.Single(repo.Responses);
        Assert.Equal((CustomerResult.Agreed, Staff.Id), (saved.Result, saved.RecordedBy));
        Assert.True(saved.DocumentSize > 0);
        Assert.Equal("Khách hàng đã đồng ý bảng giá BG-000001.", Assert.Single(repo.Notices));
        Assert.DoesNotContain(token, repo.Sends[0].Payload!);
    }

    [Fact]
    public async Task Customer_must_give_a_reason_to_disagree()
    {
        var (service, repo, _, token) = await SentWithLink();

        Assert.Equal("VALIDATION", (await Fails(() => service.PublicRespond(token, new("Disagreed", " "), default))).Code);
        Assert.Empty(repo.Responses);

        Assert.Equal("Giá cao", (await service.PublicRespond(token, new("Disagreed", "Giá cao"), default)).Reason);
        Assert.Equal("Khách hàng không đồng ý bảng giá BG-000001. Lý do: Giá cao", Assert.Single(repo.Notices));
    }

    [Fact]
    public async Task Unknown_or_replaced_links_are_refused()
    {
        var (service, _, _, token) = await SentWithLink();
        var forged = token[..32] + new string('0', token.Length - 32);
        Assert.Equal(404, (await Fails(() => service.PublicView(forged, default))).Status);

        await service.Send(Staff, "BG-000001", Email(), default);
        Assert.Equal(410, (await Fails(() => service.PublicView(token, default))).Status);
    }
}
