using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments")]
[Authorize(Policy = "payments.view")]
public sealed class PaymentWorkflowController(PaymentWorkflowService payments, PaymentSigningService signing, ICurrentActor actor) : ControllerBase
{
    [HttpGet("lookup")]
    public async Task<PaymentLookupPage<PaymentHeader>> List([FromQuery] PaymentFilter filter, CancellationToken ct) =>
        await payments.List(await actor.Get(ct), filter, ct);

    [HttpGet("lookup/{id:guid}")]
    public async Task<PaymentLookupDetail> Detail(Guid id, CancellationToken ct) =>
        await payments.Detail(await actor.Get(ct), id, ct);

    [HttpGet("{id:guid}/approval-rounds/{round:guid}")]
    public async Task<PaymentRoundDetail> Round(Guid id, Guid round, CancellationToken ct) =>
        await payments.Round(await actor.Get(ct), id, round, ct);

    [HttpGet("{id:guid}/files/{file:guid}")]
    public async Task<IActionResult> Download(Guid id, Guid file, CancellationToken ct)
    {
        var result = await payments.File(await actor.Get(ct), id, file, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(result.Content, "application/octet-stream", result.Name);
    }

    [HttpGet("assignments")]
    [Authorize(Policy = "approvals.assign")]
    public async Task<IReadOnlyList<PaymentHeader>> AssignmentQueue(CancellationToken ct) =>
        await payments.AssignmentQueue(await actor.Get(ct), ct);

    [HttpGet("{id:guid}/assignments")]
    [Authorize(Policy = "approvals.assign")]
    public async Task<PaymentAssignmentOptions> AssignmentOptions(Guid id, CancellationToken ct) =>
        await payments.AssignmentOptions(await actor.Get(ct), id, ct);

    [HttpPost("{id:guid}/assignments")]
    [Authorize(Policy = "approvals.assign")]
    [RequireCsrf]
    public async Task<PaymentAssignment> Assign(Guid id, AssignPayment request, CancellationToken ct) =>
        await payments.Assign(await actor.Get(ct), id, request, ct);

    [HttpGet("{id:guid}/signing/options")]
    public async Task<PaymentSigningOptions> SigningOptions(Guid id, CancellationToken ct) =>
        await signing.Options(await actor.Get(ct), id, ct);

    [HttpPost("{id:guid}/signing")]
    [RequireCsrf]
    public async Task<PaymentSigningStatus> StartSigning(Guid id, [FromHeader(Name = "Idempotency-Key")] Guid key,
        StartPaymentSigning request, CancellationToken ct) =>
        await signing.Start(await actor.Get(ct), id, key, request, ct);

    [HttpGet("{id:guid}/signing/{session:guid}/company-preview")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<PaymentSigningPreview> CompanyPreview(Guid id, Guid session, CancellationToken ct) =>
        await signing.CompanyPreview(await actor.Get(ct), id, session, ct);

    [HttpPost("{id:guid}/signing/{session:guid}/company-link")]
    [RequireCsrf]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<SigningInboxLink> CompanyLink(Guid id, Guid session, CancellationToken ct) =>
        await signing.OpenCompanyWhiteboard(await actor.Get(ct), id, session, ct);

    [HttpPost("{id:guid}/signing/{session:guid}/company-sign")]
    [RequireCsrf]
    public async Task<PaymentSigningStatus> CompanySign(Guid id, Guid session, CancellationToken ct) =>
        await signing.CompanySign(await actor.Get(ct), id, session, ct);

    [HttpPost("{id:guid}/signing/{session:guid}/retry-invitation")]
    [RequireCsrf]
    public async Task<PaymentSigningStatus> RetryInvitation(Guid id, Guid session, CancellationToken ct) =>
        await signing.RetryInvitation(await actor.Get(ct), id, session, ct);
}
