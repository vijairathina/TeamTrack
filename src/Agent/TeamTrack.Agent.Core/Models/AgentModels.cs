namespace TeamTrack.Agent.Core.Models;

public enum AgentLiveStatus
{
    Offline = 0,
    Online = 1,
    Idle = 2,
    Locked = 3
}

public enum AgentLoginEventType
{
    Login = 0,
    Logout = 1,
    Lock = 2,
    Unlock = 3,
    Sleep = 4,
    Resume = 5
}

public sealed class AgentConfig
{
    public string BackendUrl { get; set; } = "http://localhost:5050";
    public string EmployeeEmail { get; set; } = string.Empty;
    public string MachineId { get; set; } = string.Empty;
    public string? DeviceApiKey { get; set; }
    public bool IsRegistrationLocked { get; set; }
    public Guid? DeviceId { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public int IdleThresholdSeconds { get; set; } = 300;
    public int SyncIntervalSeconds { get; set; } = 45;
}

public sealed record QueuedLoginEvent(
    Guid EventId,
    AgentLoginEventType EventType,
    DateTime OccurredAtUtc);

public sealed record QueuedAppEvent(
    Guid EventId,
    string ProcessName,
    string ExecutableName,
    DateTime StartedAtUtc,
    DateTime EndedAtUtc,
    bool IsIdle);

public sealed class AgentQueueData
{
    public List<QueuedLoginEvent> LoginEvents { get; set; } = new();
    public List<QueuedAppEvent> AppEvents { get; set; } = new();
}

public sealed record AgentStatusSnapshot(
    bool IsAuthorized,
    bool IsRegistrationLocked,
    bool IsConnected,
    AgentLiveStatus LiveStatus,
    string? CurrentProcessName,
    DateTime? CurrentAppStartedAtUtc,
    long IdleSeconds,
    int PendingQueueCount,
    DateTime? LastSyncUtc,
    string StatusMessage,
    string MacAddress,
    string WindowsUsername,
    string Location);
