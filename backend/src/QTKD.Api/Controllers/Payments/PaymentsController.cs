using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Controllers.Signatures;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments")]
[Authorize(Policy = "payments.view")]
public sealed class PaymentsController(
    PaymentService service,
    PaymentApprovalService approvals,
    PaymentIssueService issuance,
    ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<PaymentPage> List([FromQuery] PaymentListQuery query, CancellationToken ct) =>
        await service.List(await actor.Get(ct), query, ct);

    [HttpGet("options")]
    [Authorize(Policy = "payments.create")]
    public Task<PaymentOptions> Options(CancellationToken ct) => service.Options(ct);

    [HttpPost("check")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public Task<PaymentCheckResult> Check(PaymentCheckRequest request, CancellationToken ct) => service.Check(request, ct);

    [HttpPost]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> Create(PaymentCreateRequest request, CancellationToken ct) =>
        await service.Create(await actor.Get(ct), request, ct);

    [HttpGet("approvals/inbox")]
    [Authorize(Policy = "approvals.approve")]
    public async Task<PaymentApprovalInboxPage> ApprovalInbox([FromQuery] bool done = false, CancellationToken ct = default) =>
        await approvals.Inbox(await actor.Get(ct), done, ct);

    [HttpGet("{code}")]
    public async Task<PaymentDetail> Get(string code, CancellationToken ct) => await service.Get(await actor.Get(ct), code, ct);

    [HttpPost("{code}/calculate")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> Confirm(string code, CancellationToken ct) =>
        await service.Confirm(await actor.Get(ct), code, ct);

    [HttpGet("{code}/submit-preview")]
    [Authorize(Policy = "payments.create")]
    public async Task<PaymentSubmitPreview> SubmitPreview(string code, CancellationToken ct) =>
        await approvals.SubmitPreview(await actor.Get(ct), code, ct);

    [HttpPost("{code}/submit")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentSubmitOutcome> Submit(
        string code,
        PaymentSubmitRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct) =>
        await approvals.Submit(await actor.Get(ct), code, request, idempotencyKey, ct);

    [HttpGet("{code}/approval-whiteboard")]
    [Authorize(Policy = "approvals.approve")]
    public async Task<ActionResult> ApprovalWhiteboard(string code, CancellationToken ct)
    {
        var reviewer = await actor.Get(ct);
        var payment = await service.Get(reviewer, code, ct);
        if (payment.Approval is not { CanApprove: true, CurrentStepRequiresSignature: true, CurrentStepId: { } stepId })
            throw new BusinessException("PAYMENT_BOARD_SIGNATURE_UNAVAILABLE", 409);

        Response.Headers.CacheControl = "no-store";
        var view = new PublicSigningView(stepId, payment.Code, "Ký duyệt bảng thanh toán", "company",
            reviewer.Name, "Signing", false, true, "{}", DateTime.UtcNow);
        return Ok(new { Html = SigningWhiteboard.Render(view, customDocumentHtml: "",
            signingNote: "Chỉ xác nhận sau khi đã đối chiếu đầy đủ số liệu bảng thanh toán.", embeddedApproval: true) });
    }

    [HttpPost("{code}/decisions")]
    [RequestSizeLimit(450000)]
    [Authorize(Policy = "approvals.approve")]
    [RequireCsrf]
    public async Task<PaymentDecisionOutcome> Decide(
        string code,
        PaymentDecisionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct) =>
        await approvals.Decide(await actor.Get(ct), code, request, idempotencyKey, ct);

    [HttpGet("{code}/issue-preview")]
    public async Task<PaymentIssuePreview> IssuePreview(string code, CancellationToken ct) =>
        await issuance.IssuePreview(await actor.Get(ct), code, ct);

    [HttpPost("{code}/issue")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentIssueOutcome> Issue(
        string code,
        PaymentIssueRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct) =>
        await issuance.Issue(await actor.Get(ct), code, request, idempotencyKey, ct);

    [HttpPost("{code}/issue-delivery/retry")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDeliveryView> RetryIssueDelivery(
        string code,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct) =>
        await issuance.RetryDelivery(await actor.Get(ct), code, idempotencyKey, ct);

    [HttpGet("{code}/signed-file")]
    public async Task<IActionResult> DownloadSignedFile(
        string code,
        [FromQuery] bool download = false,
        [FromQuery] Guid? fileId = null,
        CancellationToken ct = default)
    {
        await service.RequireReadable(await actor.Get(ct), code, ct);
        var (file, content) = await issuance.DownloadSignedOrIssuedFile(code, ct, fileId);
        if (download)
            return File(content, file.ContentType, file.Name);

        Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(file.Name)}\"";
        return File(content, file.ContentType);
    }
    [HttpGet("{code}/edit")]
    [Authorize(Policy = "payments.create")]
    public async Task<PaymentEditView> EditView(string code, CancellationToken ct) => await service.EditView(await actor.Get(ct), code, ct);

    [HttpPost("{code}/edit")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> SaveEdit(string code, PaymentEditSave request, CancellationToken ct) =>
        await service.SaveEdit(await actor.Get(ct), code, request, ct);

    [HttpPost("{code}/source-review")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> KeepSource(string code, PaymentSourceKeep request, CancellationToken ct) =>
        await service.KeepSource(await actor.Get(ct), code, request, ct);

    [HttpPost("{code}/volume-reconciliation")]
    [Authorize(Policy = "payments.reconcile")]
    [RequireCsrf]
    public async Task<PaymentDetail> SendVolume(string code, CancellationToken ct) => await service.SendVolume(await actor.Get(ct), code, ct);
}
