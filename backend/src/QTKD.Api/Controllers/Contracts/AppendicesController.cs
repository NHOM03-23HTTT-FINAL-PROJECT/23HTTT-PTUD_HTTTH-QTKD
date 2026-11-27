using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1/appendices")]
public sealed class AppendicesController(AppendixService service, ICurrentActor actor) : ControllerBase
{
    private string Key => ContractService.Key(Request.Headers["Idempotency-Key"].FirstOrDefault());
    [HttpGet("{code}/submit-check"), Authorize(Policy = "contracts.create")]
    public async Task<object> SubmitCheck(string code, CancellationToken ct) => await service.SubmitCheck(await actor.Get(ct), code, ct);
    [HttpPost("{code}/submit"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Submit(string code, RequestWithdrawal request, CancellationToken ct) =>
        await service.Submit(await actor.Get(ct), code, request.BaseVersion, Key, ct);
    [HttpPost("{code}/resubmit-withdrawn"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> ResubmitWithdrawn(string code, RequestWithdrawal request, CancellationToken ct) =>
        await service.ResubmitWithdrawn(await actor.Get(ct), code, request.BaseVersion, Key, ct);
    [HttpGet] public async Task<object> List([FromQuery] AppendixQuery query, CancellationToken ct) => await service.List(await actor.Get(ct), query, ct);
    [HttpGet("{code}")] public async Task<object> Get(string code, CancellationToken ct) => await service.Get(await actor.Get(ct), code, ct);
    [HttpGet("/api/v1/contracts/{parentCode}/appendix-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<object> Options(string parentCode, CancellationToken ct) => await service.Options(await actor.Get(ct), parentCode, ct);
    [HttpPost("/api/v1/contracts/{parentCode}/appendices")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Create(string parentCode, CreateAppendix request, CancellationToken ct) => await service.Create(await actor.Get(ct), parentCode, request, Key, ct);
    [HttpPut("{code}")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Update(string code, UpdateAppendix request, CancellationToken ct) => await service.Update(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("{code}/cancel")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Cancel(string code, CancelAppendix request, CancellationToken ct) => await service.Cancel(await actor.Get(ct), code, request, Key, ct);
    [HttpPost("{code}/attachments")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<object> Upload(string code, IFormFile file, [FromForm] int baseVersion, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await service.Upload(await actor.Get(ct), code, baseVersion, Key, stream, file.FileName, file.Length, ct);
    }
    [HttpDelete("{code}/attachments/{id:guid}")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> RemoveFile(string code, Guid id, [FromQuery] int baseVersion, CancellationToken ct) => await service.RemoveFile(await actor.Get(ct), code, id, baseVersion, Key, ct);
    [HttpGet("{code}/attachments/{id:guid}")]
    public async Task<IActionResult> Download(string code, Guid id, CancellationToken ct)
    {
        var file = await service.Download(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, "application/octet-stream", file.File.Name);
    }
}
