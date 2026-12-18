namespace TeamTrack.Domain.Enums;

public enum DeviceStatus
{
    Pending = 0,
    Approved = 1,
    Revoked = 2,
    Stopped = 3
}

public enum RegistrationStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public enum AttendanceStatus
{
    Active = 0,
    Completed = 1,
    ClosedByTimeout = 2
}

public enum LoginLogoutEventType
{
    Login = 0,
    Logout = 1,
    Lock = 2,
    Unlock = 3,
    Sleep = 4,
    Resume = 5
}

public enum EmployeeLiveStatus
{
    Offline = 0,
    Online = 1,
    Idle = 2,
    Locked = 3
}

public enum AppCategory
{
    Other = 0,
    Development = 1,
    Communication = 2,
    OfficeAndAdmin = 3,
    Design = 4,
    Browser = 5
}
