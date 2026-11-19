using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController, Authorize(Policy = "contracts.view")]
[Route("api/v1/documents/{code}")]
public sealed class DocumentLifecycleController(ContractService contracts, ContractWithdrawalService withdrawal, ICurrentActor actor) : ControllerBase
{
    private string Key => Request.Headers["Idempotency-Key"].FirstOrDefault() ?? "";
    [HttpGet("lifecycle")]
    public async Task<object> Get(string code, CancellationToken ct) => await contracts.Lifecycle(await actor.Get(ct), code, ct);
    [HttpGet("withdrawals")]
    public async Task<object> Withdrawals(string code, CancellationToken ct) => await withdrawal.Get(await actor.Get(ct), code, ct);
    [HttpPost("withdrawals"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> RequestWithdrawal(string code, RequestWithdrawal request, CancellationToken ct) => await withdrawal.Request(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("withdrawals/{id:guid}/decision"), Authorize(Policy = "approvals.approve"), RequireCsrf]
    public async Task<object> Confirm(string code, Guid id, ConfirmWithdrawal request, CancellationToken ct) => await withdrawal.Confirm(await actor.Get(ct), code, id, request, Key, ct);
    [HttpPost("cancellation-requests"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Cancel(string code, CancellationDraft request, CancellationToken ct) => await contracts.RequestCancellation(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("cancellation-requests/{id:guid}/decision"), Authorize(Policy = "approvals.approve"), RequireCsrf]
    public async Task<object> Decide(string code, Guid id, CancellationDecision request, CancellationToken ct) => await contracts.DecideCancellation(await actor.Get(ct), code, id, request, Key, ct);
}
