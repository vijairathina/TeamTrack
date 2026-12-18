using TeamTrack.Domain.Enums;

namespace TeamTrack.Domain.Entities;

public sealed class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string MachineId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string? WindowsUsername { get; set; }
    public string? Location { get; set; }
    public string OsVersion { get; set; } = string.Empty;
    public string AgentVersion { get; set; } = "1.0.0";
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DeviceStatus Status { get; set; } = DeviceStatus.Pending;
    public bool IsStarred { get; set; }
    public string? ApiKeyHash { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public string? CurrentApplication { get; set; }
    public DateTime? CurrentAppStartedAt { get; set; }
    public EmployeeLiveStatus LiveStatus { get; set; } = EmployeeLiveStatus.Offline;
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class DeviceRegistration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string MachineId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string? WindowsUsername { get; set; }
    public string? Location { get; set; }
    public string OsVersion { get; set; } = string.Empty;
    public string AgentVersion { get; set; } = "1.0.0";
    public string RequestedByEmail { get; set; } = string.Empty;
    public Guid? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? Notes { get; set; }
    public string? OneTimeApiKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
