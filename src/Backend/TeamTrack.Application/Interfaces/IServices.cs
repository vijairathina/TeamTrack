using TeamTrack.Application.DTOs;
using TeamTrack.Domain.Enums;

namespace TeamTrack.Application.Interfaces;

public interface IAuthService
{
    Task<LoginResponse?> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default);
    Task<UserProfileDto> CreateUserAsync(CreateUserRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken ct = default);
}

public interface IOrganizationService
{
    Task<IReadOnlyList<TeamDto>> GetTeamsAsync(CancellationToken ct = default);
    Task<TeamDto> CreateTeamAsync(CreateTeamRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(Guid? teamId, bool? isActive, CancellationToken ct = default);
    Task<EmployeeDto> CreateEmployeeAsync(CreateEmployeeRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<EmployeeDto?> UpdateEmployeeAsync(Guid id, UpdateEmployeeRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
}

public interface IDeviceService
{
    Task<DeviceRegistrationResponse> RegisterDeviceAsync(DeviceRegistrationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceRegistrationDto>> GetPendingRegistrationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(DeviceStatus? status, CancellationToken ct = default);
    Task<DeviceRegistrationResponse> ApproveRegistrationAsync(Guid registrationId, ApproveDeviceRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool> RejectRegistrationAsync(Guid registrationId, string? notes, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool> RevokeDeviceAsync(Guid deviceId, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool> StopDeviceAsync(Guid deviceId, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool> StartDeviceAsync(Guid deviceId, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool?> ToggleStarDeviceAsync(Guid deviceId, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<bool> NotifyUninstallAsync(string machineId, string? apiKey, string? windowsUsername, string? ipAddress, CancellationToken ct = default);
    Task<(Guid DeviceId, Guid EmployeeId)?> ValidateDeviceApiKeyAsync(string machineId, string apiKey, CancellationToken ct = default);
}

public interface IActivityIngestionService
{
    Task<SyncBatchResponse> IngestBatchAsync(Guid deviceId, Guid employeeId, SyncBatchRequest request, CancellationToken ct = default);
}

public interface IDashboardQueryService
{
    Task<OverviewStatsDto> GetOverviewAsync(DateOnly? date, CancellationToken ct = default);
    Task<IReadOnlyList<LiveEmployeeDto>> GetLiveEmployeesAsync(Guid? teamId, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceRecordDto>> GetAttendanceAsync(DateOnly fromDate, DateOnly toDate, Guid? employeeId, Guid? teamId, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationUsageDto>> GetApplicationUsageAsync(DateOnly fromDate, DateOnly toDate, Guid? employeeId, Guid? teamId, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryBreakdownDto>> GetCategoryBreakdownAsync(DateOnly fromDate, DateOnly toDate, Guid? employeeId, Guid? teamId, CancellationToken ct = default);
    Task<IReadOnlyList<DailyUsageTrendDto>> GetDailyTrendsAsync(DateOnly fromDate, DateOnly toDate, Guid? employeeId, Guid? teamId, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationCategoryConfigDto>> GetAppCategoriesAsync(CancellationToken ct = default);
    Task<ApplicationCategoryConfigDto> UpsertAppCategoryAsync(UpsertAppCategoryRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
    Task<EmployeeDetailDto?> GetEmployeeDetailAsync(Guid employeeId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<IReadOnlyList<ReportRowDto>> GetReportRowsAsync(ReportFilterRequest filter, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default);
    Task<IReadOnlyList<SystemSettingDto>> GetSettingsAsync(CancellationToken ct = default);
    Task UpdateSettingsAsync(UpdateSettingsRequest request, Guid actorUserId, string actorEmail, string? ipAddress, CancellationToken ct = default);
}

public interface IReportExportService
{
    Task<byte[]> ExportCsvAsync(ReportFilterRequest filter, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(ReportFilterRequest filter, CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(Guid? actorUserId, string actorEmail, string action, string entityType, string entityId, object? details, string? ipAddress, CancellationToken ct = default);
}

public interface IRealtimeNotifier
{
    Task BroadcastEmployeeStatusAsync(LiveEmployeeDto liveEmployee, CancellationToken ct = default);
    Task BroadcastOverviewAsync(OverviewStatsDto overview, CancellationToken ct = default);
}
