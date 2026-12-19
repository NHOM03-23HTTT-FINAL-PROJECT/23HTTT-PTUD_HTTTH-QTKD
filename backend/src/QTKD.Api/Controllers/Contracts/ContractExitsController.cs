using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractExits;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController, Authorize, Route("api/v1/contract-exits")]
public sealed class ContractExitsController(ContractExitService service, ICurrentActor current, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet]
    public async Task<object> List(CancellationToken ct) => await service.List(await Actor(ct), ct);

    [HttpGet("options/{contractCode}"), Authorize(Policy = "contracts.create")]
    public async Task<object> Options(string contractCode, CancellationToken ct) =>
        await service.Options(await current.Get(ct), contractCode, ct);

    [HttpGet("{code}")]
    public async Task<object> Detail(string code, CancellationToken ct) => await service.Detail(await Actor(ct), code, ct);

    [HttpPost, Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Create(ContractExitInput input, CancellationToken ct) =>
        await service.Create(await current.Get(ct), input, ct);

    [HttpPut("{code}"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Update(string code, ContractExitInput input, CancellationToken ct) =>
        await service.Update(await current.Get(ct), code, input, ct);

    [HttpPost("{code}/submit"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> Submit(string code, ContractExitVersion input, CancellationToken ct) =>
        await service.Submit(await current.Get(ct), code, input.Version, ct);

    [HttpPost("{code}/approval"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> SubmitApproval(string code, ContractExitVersion input, CancellationToken ct) =>
        await service.SubmitApproval(await current.Get(ct), code, input.Version, ct);

    [HttpGet("{code}/candidates/{stage}")]
    public async Task<object> Candidates(string code, string stage, CancellationToken ct) =>
        await service.Candidates(await Actor(ct), code, stage, ct);

    [HttpGet("{code}/basis/{stage}")]
    public async Task<ContractExitBasis> Basis(string code, string stage, CancellationToken ct) =>
        await service.Basis(await Actor(ct), code, stage, ct);

    [HttpPost("{code}/tasks/{stage}/actions"), RequireCsrf]
    public async Task<object> Act(string code, string stage, ContractExitAction action, CancellationToken ct) =>
        await service.Act(await Actor(ct), code, stage, action, ct);

    [HttpPost("{code}/negotiations/{id:guid}"), Authorize(Policy = "contracts.create"), RequireCsrf]
    public async Task<object> RecordNegotiation(string code, Guid id, ContractExitNegotiation input, CancellationToken ct) =>
        await service.RecordNegotiation(await current.Get(ct), code, id, input, ct);

    [HttpPost("{code}/attachments"), RequireCsrf, RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<object> Upload(string code, IFormFile file, [FromForm] int version, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await service.Upload(await Actor(ct), code, version, stream, file.FileName, file.Length, ct);
    }

    [HttpGet("{code}/context")]
    public async Task<object> Context(string code, CancellationToken ct) => await service.Context(await Actor(ct), code, ct);

    [HttpGet("{code}/contract-files/{id:guid}")]
    public async Task<IActionResult> ContractFile(string code, Guid id, CancellationToken ct)
    {
        var file = await service.ContractFile(await Actor(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, "application/octet-stream", file.File.Name);
    }

    [HttpGet("{code}/attachments/{id:guid}")]
    public async Task<IActionResult> Download(string code, Guid id, CancellationToken ct)
    {
        var file = await service.Download(await Actor(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, file.File.ContentType, file.File.Name);
    }

    private async Task<Actor> Actor(CancellationToken ct)
    {
        var actor = await current.Get(ct);
        var policy = actor.Role switch
        {
            "SalesStaff" => "contracts.create",
            "LegalManager" => "approvals.assign",
            "LegalStaff" => "approvals.review-legal",
            "OperationsManager" => "outputs.lock",
            "OperationsStaff" => "outputs.view",
            "Accountant" => "outputs.view",
            "AccountingManager" => "outputs.view",
            "BoardMember" or "BoardChair" => "approvals.approve",
            _ => null
        };
        if (policy is null || !(await authorization.AuthorizeAsync(User, policy)).Succeeded)
            throw new BusinessException("FORBIDDEN", 403);
        return actor;
    }
}
