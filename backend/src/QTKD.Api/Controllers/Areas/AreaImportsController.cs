using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Import;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Areas;

/// <summary>Nhập danh mục khu vực từ tập tin .xlsx theo biểu mẫu.</summary>
[ApiController]
[Route("api/v1/areas")]
[Authorize(Policy = "areas.create")]
public class AreaImportsController(AreaImportService service, ICurrentActor actor) : ControllerBase
{
    private const long MaxRequest = AreaImportService.MaxFileSize + 1024 * 1024;

    /// <summary>Biểu mẫu .xlsx gồm trang Khu vực, Hướng dẫn và Loại mặt bằng.</summary>
    [HttpGet("import-template")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public IActionResult Template()
    {
        var file = service.Template();
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Kiểm tra tập tin, trả kết quả từng dòng; không tạo dữ liệu.</summary>
    [HttpPost("import/check")]
    [RequireCsrf]
    [RequestSizeLimit(MaxRequest)]
    [ProducesResponseType(typeof(AreaImportCheckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<AreaImportCheckDto> Check(IFormFile? file, CancellationToken ct)
    {
        var (name, content) = await Read(file, ct);
        return await service.CheckAsync(name, content, ct);
    }

    /// <summary>Tập tin đã kiểm tra kèm cột Kết quả và Ghi chú.</summary>
    [HttpPost("import/check-report")]
    [RequireCsrf]
    [RequestSizeLimit(MaxRequest)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckReport(IFormFile? file, CancellationToken ct)
    {
        var (name, content) = await Read(file, ct);
        var report = await service.CheckReportAsync(name, content, ct);
        return File(report.Content, report.ContentType, report.FileName);
    }

    /// <summary>Kiểm tra lại với dữ liệu mới nhất, tạo các dòng hợp lệ và lưu lượt nhập.</summary>
    [HttpPost("import")]
    [RequireCsrf]
    [RequestSizeLimit(MaxRequest)]
    [ProducesResponseType(typeof(AreaImportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<AreaImportResultDto> Import(IFormFile? file, CancellationToken ct)
    {
        var (name, content) = await Read(file, ct);
        return await service.ImportAsync(await actor.Get(ct), HttpContext.Connection.RemoteIpAddress?.ToString(), name, content, ct);
    }

    /// <summary>Báo cáo kết quả đã lưu của một lượt nhập.</summary>
    [HttpGet("imports/{importCode}/report")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Report(string importCode, CancellationToken ct)
    {
        var (name, content) = await service.ReportAsync(importCode, ct);
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    private static async Task<(string Name, byte[] Content)> Read(IFormFile? file, CancellationToken ct)
    {
        if (file is null)
            throw new BusinessException("IMPORT_INVALID_FILE", 400, new { message = "Chưa chọn tập tin.", problems = new[] { "Chưa chọn tập tin." } });
        if (file.Length > AreaImportService.MaxFileSize)
            throw new BusinessException("IMPORT_INVALID_FILE", 400, new { message = "Tập tin vượt quá 5 MB.", problems = new[] { "Tập tin vượt quá 5 MB." } });
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return (Path.GetFileName(file.FileName), buffer.ToArray());
    }
}
