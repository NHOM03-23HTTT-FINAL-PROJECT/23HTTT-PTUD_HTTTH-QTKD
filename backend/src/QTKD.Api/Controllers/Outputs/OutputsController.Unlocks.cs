using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Api.Controllers.Outputs;

public sealed partial class OutputsController
{
    [HttpGet("unlock-requests")]
    public async Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests([FromQuery] Guid? period, [FromQuery] string? code, [FromQuery] string? status,
        CancellationToken ct) => await service.UnlockRequests(await actor.Get(ct), period, code, status, ct);

    [HttpGet("unlock-requests/{id:guid}")]
    public async Task<OutputUnlockDetail> UnlockDetail(Guid id, CancellationToken ct) => await service.UnlockDetail(await actor.Get(ct), id, ct);

    [HttpGet("unlock-requests/{id:guid}/files/{file:guid}")]
    public async Task<IActionResult> UnlockFile(Guid id, Guid file, CancellationToken ct) =>
        OutputDownload(await service.UnlockFile(await actor.Get(ct), id, file, ct));

    [HttpGet("unlock-requests/{id:guid}/lines/{line:guid}/files/{file:guid}")]
    public async Task<IActionResult> UnlockSourceFile(Guid id, Guid line, Guid file, CancellationToken ct) =>
        OutputDownload(await service.UnlockSourceFile(await actor.Get(ct), id, line, file, ct));

    [HttpGet("periods/{id:guid}/unlock-preview")]
    [Authorize(Policy = "outputs.lock")]
    public async Task<OutputUnlockPreview> UnlockPreview(Guid id, CancellationToken ct) => await service.UnlockPreview(await actor.Get(ct), id, ct);

    [HttpPost("periods/{id:guid}/unlock-impact")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputPaymentImpact> UnlockImpact(Guid id, OutputUnlockSelection selection, CancellationToken ct) =>
        await service.UnlockImpact(await actor.Get(ct), id, selection, ct);

    [HttpPost("periods/{id:guid}/unlock-requests")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    public async Task<OutputUnlockDetail> SubmitUnlock(Guid id, CancellationToken ct)
    {
        var who = await actor.Get(ct);
        var form = await Request.ReadFormAsync(ct);
        var request = Parse<OutputUnlockForm>(form);
        if (Enumerable.Range(0, form.Files.Count).Any(index => form.Files.GetFile($"file-{index}") == null))
            throw new BusinessException("OUTPUT_INVALID", 422);
        return await WithFiles(form, Math.Max(1, form.Files.Count), files => service.SubmitUnlock(who, id, request, files, ct));
    }

    [HttpPost("unlock-requests/{id:guid}/decision")]
    [Authorize(Policy = "outputs.unlock.decide")]
    [RequireCsrf]
    public async Task<OutputUnlockDetail> DecideUnlock(Guid id, OutputUnlockDecision decision, CancellationToken ct) =>
        await service.DecideUnlock(await actor.Get(ct), id, decision, ct);

    [HttpPost("unlock-requests/{id:guid}/open")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputUnlockDetail> OpenUnlock(Guid id, CancellationToken ct) => await service.OpenUnlock(await actor.Get(ct), id, ct);

    [HttpGet("unlock-requests/{id:guid}/relock-preview")]
    [Authorize(Policy = "outputs.lock")]
    public async Task<OutputRelockPreview> RelockPreview(Guid id, CancellationToken ct) => await service.RelockPreview(await actor.Get(ct), id, ct);

    [HttpPost("unlock-requests/{id:guid}/relock")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputLockedVersion> Relock(Guid id, OutputReview request, CancellationToken ct) =>
        await service.Relock(await actor.Get(ct), id, request.Revision, ct);

    [HttpGet("periods/{id:guid}/history")]
    public async Task<OutputHistoryIndex> History(Guid id, [FromQuery] Guid? line, CancellationToken ct) =>
        await service.History(await actor.Get(ct), id, line, ct);

    [HttpGet("periods/{id:guid}/history/detail")]
    public async Task<OutputVersionDetail> VersionDetail(Guid id, [FromQuery] Guid? version, [FromQuery] Guid? line, CancellationToken ct) =>
        await service.VersionDetail(await actor.Get(ct), id, version, line, ct);

    [HttpGet("periods/{id:guid}/history/{version:guid}/payments/{statement:guid}")]
    public async Task<OutputHistoryPayment> HistoryPayment(Guid id, Guid version, Guid statement, [FromQuery] Guid? line, CancellationToken ct) =>
        await service.HistoryPayment(await actor.Get(ct), id, version, line, statement, ct);

    [HttpGet("periods/{id:guid}/history/{version:guid}/lines/{line:guid}/files/{file:guid}")]
    public async Task<IActionResult> HistoricalEvidence(Guid id, Guid version, Guid line, Guid file, CancellationToken ct) =>
        OutputDownload(await service.HistoricalEvidence(await actor.Get(ct), id, version, line, file, ct));

    [HttpGet("{line:guid}/reconciliation")]
    public async Task<OutputReconciliationHold?> CurrentHold(Guid line, CancellationToken ct) =>
        await service.CurrentHold(await actor.Get(ct), line, ct);

    [HttpPost("{line:guid}/reconciliation")]
    [Authorize(Policy = "outputs.adjust")]
    [RequireCsrf]
    public async Task<OutputReconciliationHold> StartHold(Guid line, OutputHoldForm request, CancellationToken ct) =>
        await service.StartHold(await actor.Get(ct), line, request, ct);

    [HttpPost("{line:guid}/reconciliation/close")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputReconciliationHold> FinishHold(Guid line, OutputHoldConclusion request, CancellationToken ct) =>
        await service.FinishHold(await actor.Get(ct), line, request, ct);

    private IActionResult OutputDownload((string Name, Stream Content) result)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, "application/octet-stream", result.Name);
    }
}
