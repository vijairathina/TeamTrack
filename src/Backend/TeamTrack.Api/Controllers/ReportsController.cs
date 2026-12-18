using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IDashboardQueryService _queries;
    private readonly IReportExportService _export;

    public ReportsController(IDashboardQueryService queries, IReportExportService export)
    {
        _queries = queries;
        _export = export;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReportRowDto>>> Query(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        [FromQuery] string? processName,
        CancellationToken ct)
    {
        var filter = BuildFilter(fromDate, toDate, employeeId, teamId, processName);
        return Ok(await _queries.GetReportRowsAsync(filter, ct));
    }

    [HttpGet("export/csv")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        [FromQuery] string? processName,
        CancellationToken ct)
    {
        var filter = BuildFilter(fromDate, toDate, employeeId, teamId, processName);
        var bytes = await _export.ExportCsvAsync(filter, ct);
        return File(bytes, "text/csv", $"teamtrack-report-{filter.FromDate:yyyyMMdd}-{filter.ToDate:yyyyMMdd}.csv");
    }

    [HttpGet("export/excel")]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        [FromQuery] string? processName,
        CancellationToken ct)
    {
        var filter = BuildFilter(fromDate, toDate, employeeId, teamId, processName);
        var bytes = await _export.ExportExcelAsync(filter, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"teamtrack-report-{filter.FromDate:yyyyMMdd}-{filter.ToDate:yyyyMMdd}.xlsx");
    }

    private static ReportFilterRequest BuildFilter(
        DateOnly? fromDate, DateOnly? toDate, Guid? employeeId, Guid? teamId, string? processName)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-7);
        return new ReportFilterRequest(from, to, employeeId, teamId, processName);
    }
}
