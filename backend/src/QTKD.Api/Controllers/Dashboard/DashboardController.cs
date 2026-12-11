using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;

namespace QTKD.Api.Controllers.Dashboard;

/// <summary>Trang làm việc theo vai trò. Chỉ đọc; phạm vi theo chính người đăng nhập.</summary>
[ApiController]
[Route("api/v1/dashboard")]
public sealed class DashboardController(SalesDashboardService sales, SalesManagerDashboardService manager, OperationsStaffDashboardService operations, OperationsManagerDashboardService operationsManager, AccountingDashboardService accounting, LegalDashboardService legal, BoardDashboardService board, AdminActivityService activity, IAdminDashboardRepository admin, ICurrentActor actor) : ControllerBase
{
    [HttpGet("sales-staff"), Authorize(Policy = "contracts.view")]
    public async Task<SalesDashboard> SalesStaff(CancellationToken ct) => await sales.Get(await actor.Get(ct), ct);

    [HttpGet("sales-manager"), Authorize(Policy = "contracts.view")]
    public async Task<SalesManagerDashboard> SalesManager(CancellationToken ct) => await manager.Get(await actor.Get(ct), ct);

    [HttpGet("accounting"), Authorize(Policy = "outputs.view")]
    public async Task<AccountingDashboard> Accounting(CancellationToken ct) => await accounting.Get(await actor.Get(ct), ct);

    [HttpGet("legal"), Authorize(Policy = "approvals.review-legal")]
    public async Task<LegalDashboard> Legal(CancellationToken ct) => await legal.Get(await actor.Get(ct), ct);

    [HttpGet("legal/conclusions"), Authorize(Policy = "approvals.review-legal")]
    public async Task<IReadOnlyList<LegalConclusionHistoryItem>> LegalConclusions(CancellationToken ct) => await legal.History(await actor.Get(ct), ct);

    [HttpGet("board"), Authorize(Policy = "approvals.approve")]
    public async Task<BoardDashboard> Board(CancellationToken ct) => await board.Get(await actor.Get(ct), ct);

    [HttpGet("board/results"), Authorize(Policy = "approvals.approve")]
    public async Task<IReadOnlyList<BoardResultHistoryItem>> BoardResults(CancellationToken ct) => await board.History(await actor.Get(ct), ct);

    [HttpGet("admin/failed-notifications"), Authorize(Policy = "users.manage")]
    public async Task<IReadOnlyList<FailedNotificationRow>> FailedNotifications(CancellationToken ct) => await admin.FailedNotificationsAsync(ct);

    [HttpGet("admin/activity"), Authorize(Policy = "audit.view")]
    public async Task<AdminActivity> AdminActivity([FromQuery] string? from, [FromQuery] string? to, [FromQuery] Guid? departmentId, CancellationToken ct) =>
        await activity.Get(await actor.Get(ct), HttpContext.Connection.RemoteIpAddress?.ToString(), from, to, departmentId, ct);

    [HttpGet("operations-staff"), Authorize(Policy = "areas.view")]
    public async Task<OperationsStaffDashboard> OperationsStaff(CancellationToken ct) => await operations.Get(await actor.Get(ct), ct);

    [HttpGet("operations-manager"), Authorize(Policy = "areas.view")]
    public async Task<OperationsManagerDashboard> OperationsManager(CancellationToken ct) => await operationsManager.Get(await actor.Get(ct), ct);
}
