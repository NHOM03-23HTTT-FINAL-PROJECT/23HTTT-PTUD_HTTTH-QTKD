using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Drafts;

/// <summary>Bản nháp tự lưu của mọi biểu mẫu tạo/sửa hồ sơ, riêng cho từng người dùng.</summary>
[ApiController]
[Authorize]
[Route("api/v1/drafts/{formKey}")]
public sealed class DraftsController(DocumentDraftService service, ICurrentActor actor, IAuthorizationService authorization) : ControllerBase
{
    private Guid Session => Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : throw new BusinessException("SESSION_ENDED", 401);

    [HttpGet]
    public async Task<object> Get(string formKey, CancellationToken ct)
    {
        await Authorize(formKey);
        return new { draft = await service.Get(await actor.Get(ct), Session, formKey, ct) };
    }

    [HttpPut]
    [RequireCsrf]
    public async Task<DocumentDraftSaved> Save(string formKey, [FromBody] SaveDocumentDraft request, CancellationToken ct)
    {
        await Authorize(formKey);
        return await service.Save(await actor.Get(ct), Session, formKey, request, ct);
    }

    [HttpDelete]
    [RequireCsrf]
    public async Task<IActionResult> Discard(string formKey, CancellationToken ct)
    {
        await service.Discard(await actor.Get(ct), formKey, ct);
        return NoContent();
    }

    /// <summary>Each kind of form needs the permission of the screen it belongs to.</summary>
    private async Task Authorize(string formKey)
    {
        if (!(await authorization.AuthorizeAsync(User, service.PolicyFor(formKey))).Succeeded)
            throw new BusinessException("FORBIDDEN", 403);
    }
}
