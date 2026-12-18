using TeamTrack.Domain.Enums;

namespace TeamTrack.Application.DTOs;

public sealed record DeviceRegistrationRequest(
    string MachineId,
    string DeviceName,
    string OsVersion,
    string AgentVersion,
    string EmployeeEmail,
    string? MacAddress = null,
    string? WindowsUsername = null,
    string? Location = null);

public sealed record DeviceRegistrationResponse(
    Guid RegistrationId,
    Guid? DeviceId,
    string Status,
    string? DeviceApiKey,
    Guid? EmployeeId,
    string? EmployeeName,
    int IdleThresholdSeconds,
    int SyncIntervalSeconds,
    string? EmployeeCode = null);

public sealed record ApproveDeviceRequest(Guid? EmployeeId, string? Notes);

public sealed record DeviceDto(
    Guid Id,
    string MachineId,
    string DeviceName,
    string? MacAddress,
    string? WindowsUsername,
    string? Location,
    string OsVersion,
    string AgentVersion,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    DeviceStatus Status,
    bool IsStarred,
    EmployeeLiveStatus LiveStatus,
    string? CurrentApplication,
    DateTime? LastSeenAt,
    DateTime CreatedAt);

public sealed record DeviceRegistrationDto(
    Guid Id,
    string MachineId,
    string DeviceName,
    string? MacAddress,
    string? WindowsUsername,
    string? Location,
    string OsVersion,
    string RequestedByEmail,
    Guid? EmployeeId,
    string? EmployeeName,
    RegistrationStatus Status,
    string? Notes,
    DateTime CreatedAt);

public sealed record LoginLogoutEventPayload(
    Guid EventId,
    LoginLogoutEventType EventType,
    DateTime OccurredAtUtc);

public sealed record AppActivityEventPayload(
    Guid EventId,
    string ProcessName,
    string ExecutableName,
    DateTime StartedAtUtc,
    DateTime EndedAtUtc,
    bool IsIdle);

public sealed record HeartbeatPayload(
    EmployeeLiveStatus LiveStatus,
    string? CurrentProcessName,
    DateTime? CurrentAppStartedAtUtc,
    long IdleSecondsCurrent,
    DateTime SentAtUtc,
    string? Location = null);

public sealed record SyncBatchRequest(
    string MachineId,
    HeartbeatPayload? Heartbeat,
    IReadOnlyList<LoginLogoutEventPayload> LoginLogoutEvents,
    IReadOnlyList<AppActivityEventPayload> ApplicationEvents);

public sealed record SyncBatchResponse(
    int AcceptedLoginEvents,
    int DuplicateLoginEvents,
    int AcceptedAppEvents,
    int DuplicateAppEvents,
    int IdleThresholdSeconds,
    DateTime ServerUtcNow);
