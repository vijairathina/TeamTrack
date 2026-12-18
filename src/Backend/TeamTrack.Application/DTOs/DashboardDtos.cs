using TeamTrack.Domain.Enums;

namespace TeamTrack.Application.DTOs;

public sealed record OverviewStatsDto(
    int TotalEmployees,
    int CurrentlyOnline,
    int CurrentlyOffline,
    int CurrentlyIdle,
    int CurrentlyLocked,
    int WorkingToday,
    double TotalActiveHoursToday,
    double TotalIdleHoursToday);

public sealed record LiveEmployeeDto(
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string Department,
    string? TeamName,
    Guid DeviceId,
    string DeviceName,
    EmployeeLiveStatus Status,
    DateTime? LoginTimeUtc,
    string? CurrentApplication,
    long CurrentAppDurationSeconds,
    DateTime? LastActivityUtc);

public sealed record AttendanceRecordDto(
    Guid SessionId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? TeamName,
    string DeviceName,
    DateOnly WorkDate,
    DateTime FirstLoginUtc,
    DateTime? LastLogoutUtc,
    long TotalSessionSeconds,
    long TotalActiveSeconds,
    long TotalIdleSeconds,
    long TotalLockedSeconds,
    long BreakSeconds,
    AttendanceStatus Status);

public sealed record ApplicationUsageDto(
    string ProcessName,
    string DisplayName,
    AppCategory Category,
    long TotalFocusedSeconds,
    int SessionCount,
    int DistinctEmployees);

public sealed record CategoryBreakdownDto(
    AppCategory Category,
    string CategoryName,
    long TotalSeconds,
    double Percentage);

public sealed record DailyUsageTrendDto(
    DateOnly Date,
    long ActiveSeconds,
    long IdleSeconds,
    long LockedSeconds);

public sealed record ApplicationCategoryConfigDto(
    Guid Id,
    string ProcessName,
    string DisplayName,
    AppCategory Category,
    DateTime UpdatedAt);

public sealed record UpsertAppCategoryRequest(
    string ProcessName,
    string DisplayName,
    AppCategory Category);

public sealed record EmployeeDetailDto(
    EmployeeDto Employee,
    IReadOnlyList<AttendanceRecordDto> AttendanceHistory,
    IReadOnlyList<ApplicationUsageDto> ApplicationBreakdown,
    IReadOnlyList<LoginLogoutTimelineItemDto> Timeline,
    IReadOnlyList<DailyUsageTrendDto> DailyTrends);

public sealed record LoginLogoutTimelineItemDto(
    Guid EventId,
    LoginLogoutEventType EventType,
    DateTime OccurredAtUtc,
    string DeviceName);

public sealed record ReportFilterRequest(
    DateOnly FromDate,
    DateOnly ToDate,
    Guid? EmployeeId,
    Guid? TeamId,
    string? ProcessName);

public sealed record ReportRowDto(
    DateOnly WorkDate,
    string EmployeeCode,
    string EmployeeName,
    string TeamName,
    DateTime? FirstLoginUtc,
    DateTime? LastLogoutUtc,
    long TotalLoggedInSeconds,
    long TotalActiveSeconds,
    long TotalIdleSeconds,
    long TotalLockedSeconds,
    string? TopApplication);

public sealed record AuditLogDto(
    Guid Id,
    string ActorEmail,
    string Action,
    string EntityType,
    string EntityId,
    string? DetailsJson,
    string? IpAddress,
    DateTime OccurredAt);

public sealed record SystemSettingDto(
    string Key,
    string Value,
    string Description,
    DateTime UpdatedAt);

public sealed record UpdateSettingsRequest(
    int IdleThresholdSeconds,
    int HeartbeatTimeoutSeconds,
    int DataRetentionDays);
