using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Outputs;

[ApiController]
[Route("api/v1/outputs")]
[Authorize(Policy = "outputs.view")]
public sealed partial class OutputsController(OutputService service, ICurrentActor actor) : ControllerBase
{
    private const long MaxRequest = 50 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("options")]
    public async Task<OutputOptions> Options(CancellationToken ct) => await service.Options(await actor.Get(ct), ct);

    [HttpGet("filter-options")]
    public async Task<OutputFilterOptions> FilterOptions([FromQuery] OutputFilter filter, CancellationToken ct) =>
        await service.FilterOptions(await actor.Get(ct), filter, ct);

    [HttpGet("entry-options")]
    [Authorize(Policy = "outputs.create")]
    public async Task<OutputInputOptions> EntryOptions([FromQuery] OutputInputQuery query, CancellationToken ct) =>
        await service.InputOptions(await actor.Get(ct), query, null, ct);

    [HttpGet("{id:guid}/entry-options")]
    [Authorize(Policy = "outputs.adjust")]
    public async Task<OutputInputOptions> AdjustmentOptions(Guid id, [FromQuery] OutputInputQuery query, CancellationToken ct) =>
        await service.InputOptions(await actor.Get(ct), query, id, ct);

    [HttpGet]
    public async Task<object> List([FromQuery] OutputFilter filter, CancellationToken ct) => await service.List(await actor.Get(ct), filter, ct);

    [HttpGet("{id:guid}")]
    public async Task<OutputListItem> Get(Guid id, CancellationToken ct) => await service.Get(await actor.Get(ct), id, ct);

    [HttpGet("{id:guid}/files/{file:guid}")]
    public async Task<IActionResult> Download(Guid id, Guid file, CancellationToken ct)
    {
        var result = await service.Download(await actor.Get(ct), id, file, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, "application/octet-stream", result.Name);
    }

    [HttpGet("area-sources")]
    [Authorize(Policy = "outputs.create")]
    public async Task<IReadOnlyList<AreaSourceItem>> AreaSources(CancellationToken ct) =>
        await service.AreaSources(await actor.Get(ct), null, ct);

    [HttpGet("area-sources/{id:guid}/files/{revision:int}")]
    [Authorize(Policy = "outputs.create")]
    public Task<IActionResult> DownloadSource(Guid id, int revision, CancellationToken ct) =>
        DownloadAreaSource(null, id, revision, ct);

    [HttpPost("area-sources/{id:guid}/receive")]
    [Authorize(Policy = "outputs.create")]
    [RequireCsrf]
    public async Task<IActionResult> ReceiveSource(Guid id, AreaSourceReceipt request, CancellationToken ct)
    {
        var line = await service.ReceiveAreaSource(await actor.Get(ct), id, request, false, ct);
        return CreatedAtAction(nameof(Get), new { id = line.Id }, line);
    }

    [HttpPost("area-sources/{id:guid}/revise")]
    [Authorize(Policy = "outputs.adjust")]
    [RequireCsrf]
    public async Task<OutputListItem> ReviseSource(Guid id, AreaSourceReceipt request, CancellationToken ct) =>
        await service.ReceiveAreaSource(await actor.Get(ct), id, request, true, ct);

    [HttpGet("~/api/v1/areas/{areaId:guid}/output-sources")]
    [Authorize(Policy = "areas.view")]
    public async Task<IReadOnlyList<AreaSourceItem>> AreaHandovers(Guid areaId, CancellationToken ct) =>
        await service.AreaSources(await actor.Get(ct), areaId, ct);

    [HttpGet("~/api/v1/areas/{areaId:guid}/output-sources/options")]
    [Authorize(Policy = "areas.manage")]
    public async Task<AreaHandoverOptions> AreaHandoverOptions(Guid areaId, CancellationToken ct) =>
        await service.AreaHandoverOptions(await actor.Get(ct), areaId, ct);

    [HttpGet("~/api/v1/areas/{areaId:guid}/output-sources/{id:guid}/files/{revision:int}")]
    [Authorize(Policy = "areas.view")]
    public Task<IActionResult> DownloadHandover(Guid areaId, Guid id, int revision, CancellationToken ct) =>
        DownloadAreaSource(areaId, id, revision, ct);

    [HttpPost("~/api/v1/areas/{areaId:guid}/output-sources")]
    [HttpPost("~/api/v1/areas/{areaId:guid}/output-sources/{id:guid}")]
    [Authorize(Policy = "areas.manage")]
    [RequireCsrf]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    public async Task<AreaSourceItem> HandOver(Guid areaId, Guid? id, CancellationToken ct)
    {
        var who = await actor.Get(ct);
        var form = await Request.ReadFormAsync(ct);
        var handover = Parse<AreaOutputHandover>(form);
        return await WithFiles(form, 1, uploads => service.HandOverAreaSource(who, areaId, id, handover, uploads[0], ct));
    }

    private async Task<IActionResult> DownloadAreaSource(Guid? areaId, Guid id, int revision, CancellationToken ct)
    {
        var result = await service.AreaSourceFile(await actor.Get(ct), id, revision, areaId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, "application/octet-stream", result.Name);
    }

    [HttpPost("check")]
    [Authorize(Policy = "outputs.create")]
    [RequireCsrf]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    public async Task<object> Check(CancellationToken ct)
    {
        var who = await actor.Get(ct);
        var form = await Request.ReadFormAsync(ct);
        var entry = Parse<OutputEntry>(form);
        var lines = await WithFiles(form, entry.Lines?.Length ?? 0, uploads => service.Check(who, entry, uploads, ct));
        return new { lines };
    }

    [HttpPost]
    [Authorize(Policy = "outputs.create")]
    [RequireCsrf]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var who = await actor.Get(ct);
        var form = await Request.ReadFormAsync(ct);
        var entry = Parse<OutputEntry>(form);
        var items = await WithFiles(form, entry.Lines?.Length ?? 0, uploads => service.Create(who, entry, uploads, ct));
        return CreatedAtAction(nameof(Get), new { id = items[0].Id }, new { items });
    }

    [HttpPost("{id:guid}/adjust")]
    [Authorize(Policy = "outputs.adjust")]
    [RequireCsrf]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    public async Task<OutputListItem> Adjust(Guid id, CancellationToken ct)
    {
        var who = await actor.Get(ct);
        var form = await Request.ReadFormAsync(ct);
        var entry = Parse<OutputAdjustment>(form);
        return await WithFiles(form, 1, uploads => service.Adjust(who, id, entry, uploads[0], ct));
    }

    [HttpGet("periods")]
    public async Task<object> Periods([FromQuery] OutputPeriodFilter filter, [FromQuery] Guid? contractId, CancellationToken ct) =>
        filter.Paged
            ? await service.PeriodsPage(await actor.Get(ct), filter, ct)
            : await service.Periods(await actor.Get(ct), filter.IncludePreparation, ct, contractId);

    [HttpGet("periods/{id:guid}")]
    public async Task<OutputPeriodDetail> Period(Guid id, CancellationToken ct) => await service.Period(await actor.Get(ct), id, ct);

    [HttpPost("periods/{id:guid}/submit")]
    [Authorize(Policy = "outputs.submit")]
    [RequireCsrf]
    public async Task<OutputPeriodDetail> Submit(Guid id, OutputReview review, CancellationToken ct) =>
        await service.Review(await actor.Get(ct), id, review, "submit", ct);

    [HttpPost("periods/{id:guid}/return")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputPeriodDetail> Return(Guid id, OutputReview review, CancellationToken ct) =>
        await service.Review(await actor.Get(ct), id, review, "return", ct);

    [HttpPost("periods/{id:guid}/lock")]
    [Authorize(Policy = "outputs.lock")]
    [RequireCsrf]
    public async Task<OutputPeriodDetail> Lock(Guid id, OutputReview review, CancellationToken ct) =>
        await service.Review(await actor.Get(ct), id, review, "lock", ct);

    private static T Parse<T>(IFormCollection form)
    {
        if (form["payload"].Count != 1 || form["payload"][0] is not { Length: > 0 and <= 32_768 } payload)
            throw new BusinessException("OUTPUT_INVALID", 422);
        try { return JsonSerializer.Deserialize<T>(payload, JsonOptions) ?? throw new BusinessException("OUTPUT_INVALID", 422); }
        catch (JsonException) { throw new BusinessException("OUTPUT_INVALID", 422); }
    }

    private static async Task<T> WithFiles<T>(IFormCollection form, int count, Func<IReadOnlyList<OutputUpload?>, Task<T>> action)
    {
        if (count is < 1 or > 20 || form.Files.Count > count || form.Files.Select(f => f.Name).Distinct().Count() != form.Files.Count)
            throw new BusinessException("OUTPUT_INVALID", 422);
        var uploads = new OutputUpload?[count];
        try
        {
            for (var i = 0; i < count; i++)
            {
                var file = form.Files.GetFile($"file-{i}");
                if (file != null) uploads[i] = new(file.OpenReadStream(), file.FileName, file.Length);
            }
            return await action(uploads);
        }
        finally
        {
            foreach (var upload in uploads)
                if (upload is not null) await upload.Content.DisposeAsync();
        }
    }
}
