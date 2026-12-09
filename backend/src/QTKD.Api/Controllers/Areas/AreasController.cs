using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas;
using QTKD.Application.Features.Areas.Dtos;

namespace QTKD.Api.Controllers.Areas;

[ApiController]
[Route("api/v1/areas")]
public class AreasController : ControllerBase
{
    private readonly AreasService _service;
    private readonly ICurrentActor _actor;

    public AreasController(AreasService service, ICurrentActor actor)
    {
        _service = service;
        _actor = actor;
    }

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Tra cứu, tìm kiếm và phân trang danh sách khu vực khai thác (UC-ARE-12).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(PagedResult<AreaDto>), StatusCodes.Status200OK)]
    public async Task<PagedResult<AreaDto>> SearchAreas([FromQuery] AreaFilterQuery query, CancellationToken ct) =>
        await _service.SearchAreasAsync(await _actor.Get(ct), query, ct);

    /// <summary>
    /// Lấy toàn bộ cây sơ đồ phân cấp khu vực (phục vụ màn hình Tree View của TASK-043).
    /// </summary>
    [HttpGet("tree")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(List<AreaNodeDto>), StatusCodes.Status200OK)]
    public async Task<List<AreaNodeDto>> GetTree(CancellationToken ct) =>
        await _service.GetAreaTreeAsync(await _actor.Get(ct), ct);

    /// <summary>
    /// API lookup danh sách khu vực Active gọn nhẹ phục vụ module Hợp đồng và chọn khu vực (TASK-042).
    /// </summary>
    [HttpGet("lookup")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(List<AreaLookupDto>), StatusCodes.Status200OK)]
    public async Task<List<AreaLookupDto>> GetLookup(CancellationToken ct) =>
        await _service.GetActiveLookupAsync(ct);

    /// <summary>
    /// Lấy danh mục dịch vụ cảng và nhân sự khai thác phục vụ các hộp thoại thao tác trên màn hình chi tiết (UC-ARE-13).
    /// </summary>
    [HttpGet("operation-catalogs")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaOperationCatalogsDto), StatusCodes.Status200OK)]
    public async Task<AreaOperationCatalogsDto> GetOperationCatalogs(CancellationToken ct) =>
        await _service.GetOperationCatalogsAsync(ct);

    /// <summary>
    /// Lấy dữ liệu tổng hợp cho trang chủ Bảng điều khiển Khai thác (Dashboard).
    /// </summary>
    [HttpGet("dashboard")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaDashboardDto), StatusCodes.Status200OK)]
    public async Task<AreaDashboardDto> GetDashboard(CancellationToken ct) =>
        await _service.GetDashboardAsync(await _actor.Get(ct), ct);

    /// <summary>
    /// Xem chi tiết thông tin một khu vực theo mã hoặc ID (UC-ARE-13, TASK-042).
    /// </summary>
    [HttpGet("{idOrCode}")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<AreaDto> GetByIdOrCode(string idOrCode, CancellationToken ct) =>
        await _service.GetByIdOrCodeAsync(await _actor.Get(ct), idOrCode, ct);

    /// <summary>
    /// Tạo mới một khu vực khai thác, kiểm tra tối đa 3 cấp và chặn vòng lặp (UC-ARE-01, TASK-041).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "areas.create")]
    [RequireCsrf]
    [ProducesResponseType(typeof(AreaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateAreaDto dto, CancellationToken ct)
    {
        var created = await _service.CreateAreaAsync(await _actor.Get(ct), Ip, dto, ct);
        return CreatedAtAction(nameof(GetByIdOrCode), new { idOrCode = created.AreaCode }, created);
    }

    /// <summary>
    /// Cập nhật thông tin và quy chuẩn kỹ thuật khu vực (UC-ARE-04, TASK-042).
    /// </summary>
    [HttpPut("{idOrCode}")]
    [Authorize(Policy = "areas.update")]
    [RequireCsrf]
    [ProducesResponseType(typeof(AreaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<AreaDto> Update(string idOrCode, [FromBody] UpdateAreaDto dto, CancellationToken ct) =>
        await _service.UpdateAreaAsync(await _actor.Get(ct), Ip, idOrCode, dto, ct);

    /// <summary>
    /// Điều chuyển khu vực cha, kiểm tra chặn vòng lặp và cập nhật cascade đường dẫn phân khu con (UC-ARE-02, TASK-041).
    /// </summary>
    [HttpPut("{idOrCode}/parent")]
    [Authorize(Policy = "areas.update")]
    [RequireCsrf]
    [ProducesResponseType(typeof(AreaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<AreaDto> ChangeParent(string idOrCode, [FromBody] ChangeAreaParentDto dto, CancellationToken ct) =>
        await _service.ChangeParentAsync(await _actor.Get(ct), Ip, idOrCode, dto, ct);

    /// <summary>
    /// Tạm ngưng hoặc kích hoạt lại trạng thái khu vực (UC-ARE-13, TASK-042).
    /// </summary>
    [HttpPatch("{idOrCode}/status")]
    [Authorize(Policy = "areas.manage")]
    [RequireCsrf]
    [ProducesResponseType(typeof(AreaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<AreaDto> ChangeStatus(string idOrCode, [FromBody] ChangeAreaStatusDto dto, CancellationToken ct) =>
        await _service.ChangeStatusAsync(await _actor.Get(ct), Ip, idOrCode, dto, ct);

    /// <summary>
    /// Phân công nhân sự phụ trách khu vực (UC-ARE-13).
    /// </summary>
    [HttpPost("{idOrCode}/assignments")]
    [Authorize(Policy = "areas.manage")]
    [RequireCsrf]
    [ProducesResponseType(typeof(AreaAssignmentSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<AreaAssignmentSummaryDto> AssignStaff(string idOrCode, [FromBody] AssignStaffDto dto, CancellationToken ct) =>
        await _service.AssignStaffAsync(await _actor.Get(ct), Ip, idOrCode, dto, ct);

    /// <summary>
    /// Kết thúc phân công nhân viên khỏi khu vực, bắt buộc nhập lý do (UC-ARE-13 A5b).
    /// </summary>
    [HttpPost("{idOrCode}/assignments/{assignmentIdOrStaffCode}/end")]
    [Authorize(Policy = "areas.manage")]
    [RequireCsrf]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EndStaff(string idOrCode, string assignmentIdOrStaffCode, [FromBody] EndStaffDto dto, CancellationToken ct)
    {
        await _service.EndStaffAsync(await _actor.Get(ct), Ip, idOrCode, assignmentIdOrStaffCode, dto, ct);
        return NoContent();
    }

    /// <summary>
    /// Cập nhật danh mục dịch vụ được phép khai thác tại khu vực (UC-ARE-13).
    /// </summary>
    [HttpPut("{idOrCode}/services")]
    [Authorize(Policy = "areas.manage")]
    [RequireCsrf]
    [ProducesResponseType(typeof(List<AreaServiceSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<List<AreaServiceSummaryDto>> SetServices(string idOrCode, [FromBody] SetServicesDto dto, CancellationToken ct) =>
        await _service.SetServicesAsync(await _actor.Get(ct), Ip, idOrCode, dto, ct);

    /// <summary>
    /// Số bảng giá, hợp đồng, kỳ sản lượng tham chiếu khu vực – quyết định khóa mã (UC-ARE-04, ARE-07).
    /// </summary>
    [HttpGet("{idOrCode}/references")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaReferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<AreaReferencesDto> GetReferences(string idOrCode, CancellationToken ct) =>
        await _service.GetReferencesAsync(await _actor.Get(ct), idOrCode, ct);

    /// <summary>
    /// Các dòng giá áp dụng tại khu vực mà người dùng được xem; lọc theo khách hàng, dịch vụ, trạng thái.
    /// </summary>
    [HttpGet("{idOrCode}/price-lists")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(List<AreaPriceListDto>), StatusCodes.Status200OK)]
    public async Task<List<AreaPriceListDto>> GetPriceLists(string idOrCode, [FromQuery] AreaPriceListQuery query, CancellationToken ct) =>
        await _service.GetPriceListsAsync(await _actor.Get(ct), idOrCode, query, ct);

    /// <summary>
    /// Danh sách hợp đồng và sản lượng tại khu vực (UC-ARE-13 tab Hợp đồng & Sản lượng).
    /// </summary>
    [HttpGet("{idOrCode}/contracts")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaContractsDto), StatusCodes.Status200OK)]
    public async Task<AreaContractsDto> GetContracts(string idOrCode, [FromQuery] AreaContractQuery query, CancellationToken ct) =>
        await _service.GetContractsAsync(await _actor.Get(ct), idOrCode, query, ct);

    /// <summary>
    /// Dòng thời gian biến động của khu vực, mới nhất trước; chỉ Trưởng phòng Khai thác và Ban Giám đốc.
    /// </summary>
    [HttpGet("{idOrCode}/history")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaHistoryPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<AreaHistoryPageDto> GetHistory(string idOrCode, [FromQuery] AreaHistoryQuery query, CancellationToken ct) =>
        await _service.GetHistoryAsync(await _actor.Get(ct), idOrCode, query, ct);

    /// <summary>
    /// Xuất lịch sử biến động theo điều kiện lọc ra .xlsx hoặc .pdf và ghi nhận lượt xuất.
    /// </summary>
    [HttpPost("{idOrCode}/history/exports")]
    [Authorize(Policy = "areas.view")]
    [RequireCsrf]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportHistory(string idOrCode, [FromBody] AreaHistoryExportRequest request, CancellationToken ct)
    {
        var file = await _service.ExportHistoryAsync(await _actor.Get(ct), Ip, idOrCode, request, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>
    /// Sản lượng ghi nhận tại khu vực theo kỳ: tổng theo đơn vị tính và bảng chi tiết, mặc định 3 kỳ gần nhất.
    /// </summary>
    [HttpGet("{idOrCode}/outputs")]
    [Authorize(Policy = "areas.view")]
    [ProducesResponseType(typeof(AreaOutputsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<AreaOutputsDto> GetOutputs(string idOrCode, [FromQuery] AreaOutputQuery query, CancellationToken ct) =>
        await _service.GetOutputsAsync(await _actor.Get(ct), idOrCode, query, ct);

    /// <summary>
    /// Xuất sản lượng khu vực theo điều kiện lọc ra .xlsx hoặc .pdf và ghi nhận lượt xuất.
    /// </summary>
    [HttpPost("{idOrCode}/outputs/exports")]
    [Authorize(Policy = "areas.view")]
    [RequireCsrf]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportOutputs(string idOrCode, [FromBody] AreaOutputExportRequest request, CancellationToken ct)
    {
        var file = await _service.ExportOutputsAsync(await _actor.Get(ct), Ip, idOrCode, request, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
