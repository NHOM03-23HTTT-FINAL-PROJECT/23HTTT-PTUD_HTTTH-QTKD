using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;

namespace QTKD.Api.Controllers.Dashboard;

/// <summary>Trang làm việc theo vai trò. Chỉ đọc; phạm vi theo chính người đăng nhập.</summary>
[ApiController]
[Route("api/v1/dashboard")]
public sealed class DashboardController(SalesDashboardService sales, SalesManagerDashboardService manager, OperationsStaffDashboardService operations, OperationsManagerDashboardService operationsManager, ICurrentActor actor) : ControllerBase
{
    [HttpGet("sales-staff"), Authorize(Policy = "contracts.view")]
    public async Task<SalesDashboard> SalesStaff(CancellationToken ct) => await sales.Get(await actor.Get(ct), ct);

    [HttpGet("sales-manager"), Authorize(Policy = "contracts.view")]
    public async Task<SalesManagerDashboard> SalesManager(CancellationToken ct) => await manager.Get(await actor.Get(ct), ct);

    [HttpGet("operations-staff"), Authorize(Policy = "areas.view")]
    public async Task<OperationsStaffDashboard> OperationsStaff(CancellationToken ct) => await operations.Get(await actor.Get(ct), ct);

    [HttpGet("operations-manager"), Authorize(Policy = "areas.view")]
    public async Task<OperationsManagerDashboard> OperationsManager(CancellationToken ct) => await operationsManager.Get(await actor.Get(ct), ct);
}
