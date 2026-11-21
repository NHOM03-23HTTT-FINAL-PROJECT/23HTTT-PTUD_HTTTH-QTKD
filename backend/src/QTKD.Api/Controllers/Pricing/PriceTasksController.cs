using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

/// <summary>Bảng giá đang chờ chính người đăng nhập xử lý, hiển thị ở "Việc cần làm" của dashboard. Chỉ đọc, phạm vi theo vai trò và người được giao.</summary>
[ApiController]
[Authorize]
[Route("api/v1/price-lists/tasks")]
public sealed class PriceTasksController(PriceApprovalService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<PriceTask>> List(CancellationToken ct) => await service.Tasks(await actor.Get(ct), ct);
}
