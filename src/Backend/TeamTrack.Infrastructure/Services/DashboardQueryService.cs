using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

public sealed class DashboardQueryService : IDashboardQueryService
{
    private readonly TeamTrackDbContext _db;
    private readonly IAuditService _audit;

    public DashboardQueryService(TeamTrackDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<OverviewStatsDto> GetOverviewAsync(DateOnly? date, CancellationToken ct = default)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var totalEmployees = await _db.Employees.CountAsync(e => e.IsActive, ct);

        var approvedDevices = await _db.Devices
            .AsNoTracking()
            .Where(d => d.Status == DeviceStatus.Approved && d.Employee.IsActive)
            .Select(d => new { d.EmployeeId, d.LiveStatus })
            .ToListAsync(ct);

        var statusByEmployee = approvedDevices
            .GroupBy(d => d.EmployeeId)
            .Select(g => g.Any(x => x.LiveStatus == EmployeeLiveStatus.Online) ? EmployeeLiveStatus.Online
                       : g.Any(x => x.LiveStatus == EmployeeLiveStatus.Idle) ? EmployeeLiveStatus.Idle
                       : g.Any(x => x.LiveStatus == EmployeeLiveStatus.Locked) ? EmployeeLiveStatus.Locked
                       : EmployeeLiveStatus.Offline)
            .ToList();

        var online = statusByEmployee.Count(s => s == EmployeeLiveStatus.Online);
        var idle = statusByEmployee.Count(s => s == EmployeeLiveStatus.Idle);
        var locked = statusByEmployee.Count(s => s == EmployeeLiveStatus.Locked);
        var offline = Math.Max(0, totalEmployees - online - idle - locked);

        var todaySummaries = await _db.DailyEmployeeSummaries
            .AsNoTracking()
            .Where(s => s.WorkDate == targetDate)
            .ToListAsync(ct);

        var workingToday = todaySummaries.Count;
        var totalActiveHours = Math.Round(todaySummaries.Sum(s => s.TotalActiveSeconds) / 3600.0, 2);
        var totalIdleHours = Math.Round(todaySummaries.Sum(s => s.TotalIdleSeconds) / 3600.0, 2);

        return new OverviewStatsDto(
            totalEmployees,
            online,
            offline,
            idle,
            locked,
            workingToday,
            totalActiveHours,
            totalIdleHours);
    }

    public async Task<IReadOnlyList<LiveEmployeeDto>> GetLiveEmployeesAsync(Guid? teamId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        var query = _db.Devices
            .Include(d => d.Employee)
            .ThenInclude(e => e.Team)
            .AsNoTracking()
            .Where(d => d.Status == DeviceStatus.Approved && d.Employee.IsActive);

        if (teamId.HasValue)
        {
            query = query.Where(d => d.Employee.TeamId == teamId.Value);
        }

        var devices = await query.OrderBy(d => d.Employee.FullName).ToListAsync(ct);
        var todayLogins = await _db.AttendanceSessions
            .AsNoTracking()
            .Where(s => s.WorkDate == today)
            .GroupBy(s => s.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, FirstLogin = g.Min(x => x.FirstLoginAt) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.FirstLogin, ct);

        return devices.Select(d => new LiveEmployeeDto(
            d.EmployeeId,
            d.Employee.EmployeeCode,
            d.Employee.FullName,
            d.Employee.Department,
            d.Employee.Team?.Name,
            d.Id,
            d.DeviceName,
            d.LiveStatus,
            todayLogins.TryGetValue(d.EmployeeId, out var login) ? login : null,
            d.CurrentApplication,
            d.CurrentAppStartedAt.HasValue ? Math.Max(0, (long)(now - d.CurrentAppStartedAt.Value).TotalSeconds) : 0,
            d.LastSeenAt)).ToList();
    }

    public async Task<IReadOnlyList<AttendanceRecordDto>> GetAttendanceAsync(
        DateOnly fromDate,
        DateOnly toDate,
        Guid? employeeId,
        Guid? teamId,
        CancellationToken ct = default)
    {
        var query = _db.AttendanceSessions
            .Include(s => s.Employee).ThenInclude(e => e.Team)
            .Include(s => s.Device)
            .AsNoTracking()
            .Where(s => s.WorkDate >= fromDate && s.WorkDate <= toDate);

        if (employeeId.HasValue)
        {
            query = query.Where(s => s.EmployeeId == employeeId.Value);
        }

        if (teamId.HasValue)
        {
            query = query.Where(s => s.Employee.TeamId == teamId.Value);
        }

        return await query
            .OrderByDescending(s => s.WorkDate)
            .ThenBy(s => s.Employee.FullName)
            .Select(s => new AttendanceRecordDto(
                s.Id,
                s.EmployeeId,
                s.Employee.EmployeeCode,
                s.Employee.FullName,
                s.Employee.Team != null ? s.Employee.Team.Name : null,
                s.Device.DeviceName,
                s.WorkDate,
                s.FirstLoginAt,
                s.LastLogoutAt,
                s.TotalSessionSeconds,
                s.TotalActiveSeconds,
                s.TotalIdleSeconds,
                s.TotalLockedSeconds,
                s.BreakSeconds,
                s.Status))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ApplicationUsageDto>> GetApplicationUsageAsync(
        DateOnly fromDate,
        DateOnly toDate,
        Guid? employeeId,
        Guid? teamId,
        CancellationToken ct = default)
    {
        var query = _db.ActivitySummaries
            .Include(a => a.Employee)
            .AsNoTracking()
            .Where(a => a.WorkDate >= fromDate && a.WorkDate <= toDate);

        if (employeeId.HasValue)
        {
            query = query.Where(a => a.EmployeeId == employeeId.Value);
        }

        if (teamId.HasValue)
        {
            query = query.Where(a => a.Employee.TeamId == teamId.Value);
        }

        var categories = await _db.ApplicationCategories.AsNoTracking()
            .ToDictionaryAsync(c => c.ProcessName.ToLowerInvariant(), c => c, ct);

        var grouped = await query
            .GroupBy(a => a.ProcessName)
            .Select(g => new
            {
                ProcessName = g.Key,
                TotalSeconds = g.Sum(x => x.TotalFocusedSeconds),
                SessionCount = g.Sum(x => x.SessionCount),
                DistinctEmployees = g.Select(x => x.EmployeeId).Distinct().Count(),
                FallbackCategory = g.First().Category
            })
            .OrderByDescending(x => x.TotalSeconds)
            .ToListAsync(ct);

        return grouped.Select(g =>
        {
            var hasConfig = categories.TryGetValue(g.ProcessName.ToLowerInvariant(), out var cfg);
            return new ApplicationUsageDto(
                g.ProcessName,
                hasConfig ? cfg!.DisplayName : g.ProcessName,
                hasConfig ? cfg!.Category : g.FallbackCategory,
                g.TotalSeconds,
                g.SessionCount,
                g.DistinctEmployees);
        }).ToList();
    }

    public async Task<IReadOnlyList<CategoryBreakdownDto>> GetCategoryBreakdownAsync(
        DateOnly fromDate,
        DateOnly toDate,
        Guid? employeeId,
        Guid? teamId,
        CancellationToken ct = default)
    {
        var apps = await GetApplicationUsageAsync(fromDate, toDate, employeeId, teamId, ct);
        var grandTotal = apps.Sum(a => a.TotalFocusedSeconds);

        return apps
            .GroupBy(a => a.Category)
            .Select(g =>
            {
                var total = g.Sum(x => x.TotalFocusedSeconds);
                var pct = grandTotal > 0 ? Math.Round(total * 100.0 / grandTotal, 1) : 0;
                return new CategoryBreakdownDto(g.Key, g.Key.ToString(), total, pct);
            })
            .OrderByDescending(c => c.TotalSeconds)
            .ToList();
    }

    public async Task<IReadOnlyList<DailyUsageTrendDto>> GetDailyTrendsAsync(
        DateOnly fromDate,
        DateOnly toDate,
        Guid? employeeId,
        Guid? teamId,
        CancellationToken ct = default)
    {
        var query = _db.DailyEmployeeSummaries
            .Include(d => d.Employee)
            .AsNoTracking()
            .Where(d => d.WorkDate >= fromDate && d.WorkDate <= toDate);

        if (employeeId.HasValue)
        {
            query = query.Where(d => d.EmployeeId == employeeId.Value);
        }

        if (teamId.HasValue)
        {
            query = query.Where(d => d.Employee.TeamId == teamId.Value);
        }

        return await query
            .GroupBy(d => d.WorkDate)
            .OrderBy(g => g.Key)
            .Select(g => new DailyUsageTrendDto(
                g.Key,
                g.Sum(x => x.TotalActiveSeconds),
                g.Sum(x => x.TotalIdleSeconds),
                g.Sum(x => x.TotalLockedSeconds)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ApplicationCategoryConfigDto>> GetAppCategoriesAsync(CancellationToken ct = default)
    {
        return await _db.ApplicationCategories
            .AsNoTracking()
            .OrderBy(c => c.DisplayName)
            .Select(c => new ApplicationCategoryConfigDto(c.Id, c.ProcessName, c.DisplayName, c.Category, c.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<ApplicationCategoryConfigDto> UpsertAppCategoryAsync(
        UpsertAppCategoryRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var processKey = request.ProcessName.Trim().ToLowerInvariant();
        var existing = await _db.ApplicationCategories.FirstOrDefaultAsync(c => c.ProcessName == processKey, ct);

        if (existing is null)
        {
            existing = new ApplicationCategory
            {
                ProcessName = processKey,
                DisplayName = request.DisplayName.Trim(),
                Category = request.Category,
                UpdatedByUserId = actorUserId,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ApplicationCategories.Add(existing);
        }
        else
        {
            existing.DisplayName = request.DisplayName.Trim();
            existing.Category = request.Category;
            existing.UpdatedByUserId = actorUserId;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, actorEmail, "UpsertAppCategory", "ApplicationCategory", existing.Id.ToString(),
            new { existing.ProcessName, existing.Category }, ipAddress, ct);

        return new ApplicationCategoryConfigDto(existing.Id, existing.ProcessName, existing.DisplayName, existing.Category, existing.UpdatedAt);
    }

    public async Task<EmployeeDetailDto?> GetEmployeeDetailAsync(
        Guid employeeId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken ct = default)
    {
        var emp = await _db.Employees
            .Include(e => e.Team)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (emp is null)
        {
            return null;
        }

        var empDto = new EmployeeDto(
            emp.Id, emp.EmployeeCode, emp.FullName, emp.Email, emp.Department,
            emp.JobTitle, emp.TeamId, emp.Team?.Name, emp.IsActive, emp.Timezone, emp.CreatedAt);

        var attendance = await GetAttendanceAsync(fromDate, toDate, employeeId, null, ct);
        var apps = await GetApplicationUsageAsync(fromDate, toDate, employeeId, null, ct);
        var trends = await GetDailyTrendsAsync(fromDate, toDate, employeeId, null, ct);

        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = toDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var timeline = await _db.LoginLogoutEvents
            .Include(e => e.Device)
            .AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.OccurredAt >= fromUtc && e.OccurredAt <= toUtc)
            .OrderByDescending(e => e.OccurredAt)
            .Take(200)
            .Select(e => new LoginLogoutTimelineItemDto(e.EventId, e.EventType, e.OccurredAt, e.Device.DeviceName))
            .ToListAsync(ct);

        return new EmployeeDetailDto(empDto, attendance, apps, timeline, trends);
    }

    public async Task<IReadOnlyList<ReportRowDto>> GetReportRowsAsync(ReportFilterRequest filter, CancellationToken ct = default)
    {
        var query = _db.DailyEmployeeSummaries
            .Include(d => d.Employee).ThenInclude(e => e.Team)
            .AsNoTracking()
            .Where(d => d.WorkDate >= filter.FromDate && d.WorkDate <= filter.ToDate);

        if (filter.EmployeeId.HasValue)
        {
            query = query.Where(d => d.EmployeeId == filter.EmployeeId.Value);
        }

        if (filter.TeamId.HasValue)
        {
            query = query.Where(d => d.Employee.TeamId == filter.TeamId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.ProcessName))
        {
            var proc = filter.ProcessName.Trim().ToLowerInvariant();
            var matchingEmployees = await _db.ActivitySummaries
                .AsNoTracking()
                .Where(a => a.WorkDate >= filter.FromDate && a.WorkDate <= filter.ToDate && a.ProcessName.ToLower().Contains(proc))
                .Select(a => new { a.EmployeeId, a.WorkDate })
                .ToListAsync(ct);

            var pairSet = matchingEmployees.Select(m => (m.EmployeeId, m.WorkDate)).ToHashSet();
            var rows = await query
                .OrderByDescending(d => d.WorkDate)
                .ThenBy(d => d.Employee.FullName)
                .ToListAsync(ct);

            return rows
                .Where(r => pairSet.Contains((r.EmployeeId, r.WorkDate)))
                .Select(d => new ReportRowDto(
                    d.WorkDate,
                    d.Employee.EmployeeCode,
                    d.Employee.FullName,
                    d.Employee.Team?.Name ?? "Unassigned",
                    d.FirstLoginAt,
                    d.LastLogoutAt,
                    d.TotalLoggedInSeconds,
                    d.TotalActiveSeconds,
                    d.TotalIdleSeconds,
                    d.TotalLockedSeconds,
                    d.TopApplication))
                .ToList();
        }

        return await query
            .OrderByDescending(d => d.WorkDate)
            .ThenBy(d => d.Employee.FullName)
            .Select(d => new ReportRowDto(
                d.WorkDate,
                d.Employee.EmployeeCode,
                d.Employee.FullName,
                d.Employee.Team != null ? d.Employee.Team.Name : "Unassigned",
                d.FirstLoginAt,
                d.LastLogoutAt,
                d.TotalLoggedInSeconds,
                d.TotalActiveSeconds,
                d.TotalIdleSeconds,
                d.TotalLockedSeconds,
                d.TopApplication))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default)
    {
        return await _db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.OccurredAt)
            .Take(Math.Clamp(take, 1, 500))
            .Select(a => new AuditLogDto(a.Id, a.ActorEmail, a.Action, a.EntityType, a.EntityId, a.DetailsJson, a.IpAddress, a.OccurredAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SystemSettingDto>> GetSettingsAsync(CancellationToken ct = default)
    {
        return await _db.SystemSettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .Select(s => new SystemSettingDto(s.Key, s.Value, s.Description, s.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task UpdateSettingsAsync(
        UpdateSettingsRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        await UpsertSettingAsync("IdleThresholdSeconds", Math.Clamp(request.IdleThresholdSeconds, 30, 3600).ToString(), ct);
        await UpsertSettingAsync("HeartbeatTimeoutSeconds", Math.Clamp(request.HeartbeatTimeoutSeconds, 60, 3600).ToString(), ct);
        await UpsertSettingAsync("DataRetentionDays", Math.Clamp(request.DataRetentionDays, 7, 3650).ToString(), ct);

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, actorEmail, "UpdateSettings", "SystemSetting", "global", request, ipAddress, ct);
    }

    private async Task UpsertSettingAsync(string key, string value, CancellationToken ct)
    {
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (setting is null)
        {
            _db.SystemSettings.Add(new SystemSetting { Key = key, Value = value, UpdatedAt = DateTime.UtcNow });
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAt = DateTime.UtcNow;
        }
    }
}
