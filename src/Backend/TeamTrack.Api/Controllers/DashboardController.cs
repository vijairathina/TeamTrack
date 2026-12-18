using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardQueryService _queries;

    public DashboardController(IDashboardQueryService queries) => _queries = queries;

    [HttpGet("overview")]
    public async Task<ActionResult<OverviewStatsDto>> Overview([FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(await _queries.GetOverviewAsync(date, ct));

    [HttpGet("live")]
    public async Task<ActionResult<IReadOnlyList<LiveEmployeeDto>>> Live([FromQuery] Guid? teamId, CancellationToken ct)
        => Ok(await _queries.GetLiveEmployeesAsync(teamId, ct));

    [HttpGet("attendance")]
    public async Task<ActionResult<IReadOnlyList<AttendanceRecordDto>>> Attendance(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        CancellationToken ct)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-7);
        return Ok(await _queries.GetAttendanceAsync(from, to, employeeId, teamId, ct));
    }

    [HttpGet("applications")]
    public async Task<ActionResult<IReadOnlyList<ApplicationUsageDto>>> Applications(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        CancellationToken ct)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-7);
        return Ok(await _queries.GetApplicationUsageAsync(from, to, employeeId, teamId, ct));
    }

    [HttpGet("categories/breakdown")]
    public async Task<ActionResult<IReadOnlyList<CategoryBreakdownDto>>> CategoryBreakdown(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        CancellationToken ct)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-7);
        return Ok(await _queries.GetCategoryBreakdownAsync(from, to, employeeId, teamId, ct));
    }

    [HttpGet("trends")]
    public async Task<ActionResult<IReadOnlyList<DailyUsageTrendDto>>> Trends(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? teamId,
        CancellationToken ct)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-7);
        return Ok(await _queries.GetDailyTrendsAsync(from, to, employeeId, teamId, ct));
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<ApplicationCategoryConfigDto>>> GetCategories(CancellationToken ct)
        => Ok(await _queries.GetAppCategoriesAsync(ct));

    [HttpPut("categories")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<ApplicationCategoryConfigDto>> UpsertCategory([FromBody] UpsertAppCategoryRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var actorEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _queries.UpsertAppCategoryAsync(request, actorId, actorEmail, ip, ct));
    }

    [HttpGet("employees/{employeeId:guid}")]
    public async Task<ActionResult<EmployeeDetailDto>> EmployeeDetail(
        Guid employeeId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken ct)
    {
        var to = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = fromDate ?? to.AddDays(-14);
        var detail = await _queries.GetEmployeeDetailAsync(employeeId, from, to, ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpGet("audit-logs")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> AuditLogs([FromQuery] int take = 100, CancellationToken ct = default)
        => Ok(await _queries.GetAuditLogsAsync(take, ct));

    [HttpGet("settings")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<IReadOnlyList<SystemSettingDto>>> Settings(CancellationToken ct)
        => Ok(await _queries.GetSettingsAsync(ct));

    [HttpPut("settings")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateSettingsRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var actorEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _queries.UpdateSettingsAsync(request, actorId, actorEmail, ip, ct);
        return NoContent();
    }
}
