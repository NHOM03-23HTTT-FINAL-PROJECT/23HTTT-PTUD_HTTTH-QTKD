using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts.Renewals;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1")]
public sealed class RenewalsController(ContractRenewalService service, ICurrentActor actor) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpGet("contracts/{code}/renewal")]
    public async Task<ContractRenewalView> Renewal(string code, CancellationToken ct) =>
        await service.ViewAsync(await actor.Get(ct), code, ct);

    [HttpPost("contracts/{code}/renewal-proposals"), RequireCsrf]
    [RequestSizeLimit(ContractRenewalService.MaxFiles * ContractRenewalService.MaxFileSize + 1024 * 1024)]
    public async Task<RenewalProposalView> Create(string code, CancellationToken ct)
    {
        var (input, uploads) = await Form(ct);
        return await service.CreateAsync(await actor.Get(ct), code, input, uploads, ct);
    }

    [HttpPost("contracts/{code}/non-renewal"), RequireCsrf]
    public async Task<ContractRenewalView> RecordNonRenewal(string code, NonRenewalRequest request, CancellationToken ct) =>
        await service.RecordNonRenewalAsync(await actor.Get(ct), code, request, ct);

    [HttpPost("contracts/{code}/end-notices"), RequireCsrf]
    public async Task<ContractRenewalView> ResendNotice(string code, CancellationToken ct) =>
        await service.ResendNoticeAsync(await actor.Get(ct), code, ct);

    [HttpGet("renewal-proposals/pending")]
    public async Task<IReadOnlyList<PendingRenewalItem>> Pending(CancellationToken ct) =>
        await service.PendingAsync(await actor.Get(ct), ct);

    [HttpGet("renewal-proposals/{code}")]
    public async Task<RenewalProposalView> Get(string code, CancellationToken ct) =>
        await service.ProposalAsync(await actor.Get(ct), code, ct);

    [HttpPut("renewal-proposals/{code}"), RequireCsrf]
    [RequestSizeLimit(ContractRenewalService.MaxFiles * ContractRenewalService.MaxFileSize + 1024 * 1024)]
    public async Task<RenewalProposalView> Update(string code, CancellationToken ct)
    {
        var (input, uploads) = await Form(ct);
        return await service.UpdateAsync(await actor.Get(ct), code, input, uploads, ct);
    }

    [HttpPost("renewal-proposals/{code}/cancel"), RequireCsrf]
    public async Task<RenewalProposalView> Cancel(string code, RenewalVersionRequest request, CancellationToken ct) =>
        await service.CancelAsync(await actor.Get(ct), code, request, ct);

    [HttpPost("renewal-proposals/{code}/decide"), RequireCsrf]
    public async Task<RenewalProposalView> Decide(string code, RenewalDecisionRequest request, CancellationToken ct) =>
        await service.DecideAsync(await actor.Get(ct), code, request, ct);

    [HttpPost("renewal-proposals/{code}/appendix"), RequireCsrf]
    public async Task<RenewalProposalView> LinkAppendix(string code, RenewalAppendixRequest request, CancellationToken ct) =>
        await service.LinkAppendixAsync(await actor.Get(ct), code, request, ct);

    [HttpGet("renewal-proposals/{code}/files/{fileId:guid}")]
    public async Task<IActionResult> File(string code, Guid fileId, CancellationToken ct)
    {
        var (name, content) = await service.FileAsync(await actor.Get(ct), code, fileId, ct);
        return File(content, "application/octet-stream", name);
    }

    /// <summary>Multipart body: JSON field "payload" plus zero or more "files".</summary>
    private async Task<(RenewalProposalInput Input, IReadOnlyList<RenewalUpload> Uploads)> Form(CancellationToken ct)
    {
        if (!Request.HasFormContentType) throw new BusinessException("VALIDATION", 422);
        var form = await Request.ReadFormAsync(ct);
        RenewalProposalInput? input;
        try { input = JsonSerializer.Deserialize<RenewalProposalInput>(form["payload"].ToString(), Json); }
        catch (JsonException) { input = null; }
        if (input is null) throw new BusinessException("VALIDATION", 422);
        var uploads = form.Files.GetFiles("files").Select(f => new RenewalUpload(f.OpenReadStream(), f.FileName, f.Length)).ToList();
        return (input, uploads);
    }
}
