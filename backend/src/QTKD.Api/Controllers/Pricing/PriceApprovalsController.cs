using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1/price-lists/{code}/approval")]
public sealed class PriceApprovalsController(PriceApprovalService service, ICurrentActor actor) : ControllerBase
{
    private string Key => Request.Headers["Idempotency-Key"].FirstOrDefault() ?? "";
    [HttpGet]
    public async Task<object> Progress(string code, CancellationToken ct) => await service.Progress(await actor.Get(ct), code, ct);
    [HttpGet("submit-preview"), Authorize(Policy = "contracts.create")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<PriceSubmitPreview> SubmitPreview(string code, [FromQuery] int version, CancellationToken ct) =>
        await service.SubmitPreview(await actor.Get(ct), code, version, ct);
    [HttpGet("rounds/{roundId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> BasisFile(string code, Guid roundId, Guid attachmentId, CancellationToken ct)
    {
        var result = await service.BasisFile(await actor.Get(ct), code, roundId, attachmentId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, "application/octet-stream", result.File.Name);
    }
    [HttpPost("submit"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Submit(string code, PriceSubmitRequest request, CancellationToken ct) => await service.Submit(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("withdraw"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Withdraw(string code, PriceWithdrawRequest request, CancellationToken ct) => await service.Withdraw(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("decisions"), Authorize(Policy = "approvals.approve"), RequireCsrf]
    public async Task<object> Decide(string code, PriceReviewRequest request, CancellationToken ct) => await service.Decide(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("assign"), Authorize(Policy = "approvals.assign"), RequireCsrf]
    public async Task<object> Assign(string code, PriceAssignRequest request, CancellationToken ct) => await service.Assign(await actor.Get(ct), code, request, Key, ct);
}
