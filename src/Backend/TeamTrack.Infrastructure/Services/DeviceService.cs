using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

public sealed class DeviceService : IDeviceService
{
    private readonly TeamTrackDbContext _db;
    private readonly IAuditService _audit;

    public DeviceService(TeamTrackDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<DeviceRegistrationResponse> RegisterDeviceAsync(DeviceRegistrationRequest request, CancellationToken ct = default)
    {
        var machineId = request.MachineId.Trim();
        var rawIdentifier = request.EmployeeEmail?.Trim() ?? string.Empty;
        var identifier = rawIdentifier.ToLowerInvariant();
        var identifierUpper = rawIdentifier.ToUpperInvariant();
        var idleThreshold = await GetIntSettingAsync("IdleThresholdSeconds", 300, ct);

        var existingDevice = await _db.Devices
            .Include(d => d.Employee)
            .FirstOrDefaultAsync(d => d.MachineId == machineId, ct);

        if (existingDevice is not null && existingDevice.Status != DeviceStatus.Revoked)
        {
            // Update mutable device metadata without creating duplicates
            existingDevice.DeviceName = request.DeviceName.Trim();
            existingDevice.MacAddress = request.MacAddress?.Trim() ?? existingDevice.MacAddress;
            existingDevice.WindowsUsername = request.WindowsUsername?.Trim() ?? existingDevice.WindowsUsername;
            existingDevice.Location = request.Location?.Trim() ?? existingDevice.Location;
            existingDevice.OsVersion = request.OsVersion.Trim();
            existingDevice.AgentVersion = request.AgentVersion.Trim();

            string? oneTimeKey = null;
            if (existingDevice.Status == DeviceStatus.Approved)
            {
                var approvedReg = await _db.DeviceRegistrations
                    .Where(r => r.MachineId == machineId && r.Status == RegistrationStatus.Approved && r.OneTimeApiKey != null)
                    .OrderByDescending(r => r.ReviewedAt)
                    .FirstOrDefaultAsync(ct);

                if (approvedReg is not null)
                {
                    oneTimeKey = approvedReg.OneTimeApiKey;
                    approvedReg.OneTimeApiKey = null;
                }
            }

            await _db.SaveChangesAsync(ct);

            return new DeviceRegistrationResponse(
                Guid.Empty,
                existingDevice.Id,
                existingDevice.Status.ToString(),
                oneTimeKey,
                existingDevice.EmployeeId,
                existingDevice.Employee.FullName,
                idleThreshold,
                45,
                existingDevice.Employee.EmployeeCode);
        }

        var existingPending = await _db.DeviceRegistrations
            .Include(r => r.Employee)
            .FirstOrDefaultAsync(r => r.MachineId == machineId && r.Status == RegistrationStatus.Pending, ct);

        if (existingPending is not null)
        {
            existingPending.DeviceName = request.DeviceName.Trim();
            existingPending.MacAddress = request.MacAddress?.Trim() ?? existingPending.MacAddress;
            existingPending.WindowsUsername = request.WindowsUsername?.Trim() ?? existingPending.WindowsUsername;
            existingPending.Location = request.Location?.Trim() ?? existingPending.Location;
            await _db.SaveChangesAsync(ct);

            return new DeviceRegistrationResponse(
                existingPending.Id,
                null,
                existingPending.Status.ToString(),
                null,
                existingPending.EmployeeId,
                existingPending.Employee?.FullName,
                idleThreshold,
                45,
                existingPending.Employee?.EmployeeCode);
        }

        Employee? employee = null;
        if (!string.IsNullOrWhiteSpace(rawIdentifier) && !string.Equals(rawIdentifier, "AUTO", StringComparison.OrdinalIgnoreCase))
        {
            employee = await _db.Employees.FirstOrDefaultAsync(
                e => (e.Email.ToLower() == identifier || e.EmployeeCode == identifierUpper) && e.IsActive, ct);
        }

        // Auto-generate sequential Employee ID (EMP-001, EMP-002, ...) on first registration if no match
        if (employee is null)
        {
            var existingCodes = await _db.Employees.AsNoTracking()
                .Select(e => e.EmployeeCode)
                .ToListAsync(ct);
            var maxNum = 0;
            foreach (var code in existingCodes)
            {
                if (code.StartsWith("EMP-", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(code[4..], out var n) && n > maxNum)
                {
                    maxNum = n;
                }
            }

            var nextCode = $"EMP-{(maxNum + 1):D3}";
            var displayName = !string.IsNullOrWhiteSpace(request.WindowsUsername)
                ? request.WindowsUsername.Split('\\').Last()
                : request.DeviceName.Trim();

            employee = new Employee
            {
                EmployeeCode = nextCode,
                FullName = displayName,
                Email = $"{nextCode.ToLowerInvariant()}@teamtrack.local",
                Department = "General",
                JobTitle = "Employee",
                IsActive = true,
                Timezone = "UTC"
            };
            _db.Employees.Add(employee);
            await _db.SaveChangesAsync(ct);
        }

        var registration = new DeviceRegistration
        {
            MachineId = machineId,
            DeviceName = request.DeviceName.Trim(),
            MacAddress = request.MacAddress?.Trim(),
            WindowsUsername = request.WindowsUsername?.Trim(),
            Location = request.Location?.Trim(),
            OsVersion = request.OsVersion.Trim(),
            AgentVersion = request.AgentVersion.Trim(),
            RequestedByEmail = employee.EmployeeCode,
            EmployeeId = employee.Id,
            Status = RegistrationStatus.Pending
        };

        _db.DeviceRegistrations.Add(registration);
        await _db.SaveChangesAsync(ct);

        return new DeviceRegistrationResponse(
            registration.Id,
            null,
            registration.Status.ToString(),
            null,
            employee.Id,
            employee.FullName,
            idleThreshold,
            45,
            employee.EmployeeCode);
    }

    public async Task<IReadOnlyList<DeviceRegistrationDto>> GetPendingRegistrationsAsync(CancellationToken ct = default)
    {
        return await _db.DeviceRegistrations
            .Include(r => r.Employee)
            .AsNoTracking()
            .Where(r => r.Status == RegistrationStatus.Pending)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new DeviceRegistrationDto(
                r.Id,
                r.MachineId,
                r.DeviceName,
                r.MacAddress,
                r.WindowsUsername,
                r.Location,
                r.OsVersion,
                r.RequestedByEmail,
                r.EmployeeId,
                r.Employee != null ? r.Employee.FullName : null,
                r.Status,
                r.Notes,
                r.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(DeviceStatus? status, CancellationToken ct = default)
    {
        var query = _db.Devices.Include(d => d.Employee).AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        return await query
            .OrderByDescending(d => d.IsStarred)
            .ThenByDescending(d => d.LastSeenAt ?? d.CreatedAt)
            .Select(d => new DeviceDto(
                d.Id,
                d.MachineId,
                d.DeviceName,
                d.MacAddress,
                d.WindowsUsername,
                d.Location,
                d.OsVersion,
                d.AgentVersion,
                d.EmployeeId,
                d.Employee.FullName,
                d.Employee.EmployeeCode,
                d.Status,
                d.IsStarred,
                d.LiveStatus,
                d.CurrentApplication,
                d.LastSeenAt,
                d.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<DeviceRegistrationResponse> ApproveRegistrationAsync(
        Guid registrationId,
        ApproveDeviceRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var reg = await _db.DeviceRegistrations.FirstOrDefaultAsync(r => r.Id == registrationId, ct)
            ?? throw new InvalidOperationException("Registration request not found.");

        if (reg.Status != RegistrationStatus.Pending)
        {
            throw new InvalidOperationException($"Registration is already {reg.Status}.");
        }

        var employeeId = request.EmployeeId ?? reg.EmployeeId
            ?? throw new InvalidOperationException("An employee must be assigned to approve this device.");

        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId && e.IsActive, ct)
            ?? throw new InvalidOperationException("Assigned employee not found or inactive.");

        var rawApiKey = GenerateApiKey();
        var apiKeyHash = HashSecret(rawApiKey);

        var device = await _db.Devices.FirstOrDefaultAsync(d => d.MachineId == reg.MachineId, ct);
        if (device is null)
        {
            device = new Device
            {
                MachineId = reg.MachineId,
                DeviceName = reg.DeviceName,
                MacAddress = reg.MacAddress,
                WindowsUsername = reg.WindowsUsername,
                Location = reg.Location,
                OsVersion = reg.OsVersion,
                AgentVersion = reg.AgentVersion,
                EmployeeId = employee.Id,
                Status = DeviceStatus.Approved,
                ApiKeyHash = apiKeyHash,
                ApprovedByUserId = actorUserId,
                ApprovedAt = DateTime.UtcNow
            };
            _db.Devices.Add(device);
        }
        else
        {
            device.EmployeeId = employee.Id;
            device.MacAddress = reg.MacAddress ?? device.MacAddress;
            device.WindowsUsername = reg.WindowsUsername ?? device.WindowsUsername;
            device.Location = reg.Location ?? device.Location;
            device.Status = DeviceStatus.Approved;
            device.ApiKeyHash = apiKeyHash;
            device.ApprovedByUserId = actorUserId;
            device.ApprovedAt = DateTime.UtcNow;
        }

        var priorRegs = await _db.DeviceRegistrations
            .Where(r => r.MachineId == reg.MachineId && r.Id != reg.Id && r.OneTimeApiKey != null)
            .ToListAsync(ct);
        foreach (var prior in priorRegs)
        {
            prior.OneTimeApiKey = null;
        }

        reg.Status = RegistrationStatus.Approved;
        reg.EmployeeId = employee.Id;
        reg.ReviewedByUserId = actorUserId;
        reg.ReviewedAt = DateTime.UtcNow;
        reg.Notes = request.Notes;
        reg.OneTimeApiKey = rawApiKey;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "ApproveDevice", "Device", device.Id.ToString(),
            new { device.MachineId, device.DeviceName, EmployeeId = employee.Id }, ipAddress, ct);

        var idleThreshold = await GetIntSettingAsync("IdleThresholdSeconds", 300, ct);

        return new DeviceRegistrationResponse(
            reg.Id,
            device.Id,
            DeviceStatus.Approved.ToString(),
            rawApiKey,
            employee.Id,
            employee.FullName,
            idleThreshold,
            45,
            employee.EmployeeCode);
    }

    public async Task<bool> RejectRegistrationAsync(
        Guid registrationId,
        string? notes,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var reg = await _db.DeviceRegistrations.FirstOrDefaultAsync(r => r.Id == registrationId, ct);
        if (reg is null || reg.Status != RegistrationStatus.Pending)
        {
            return false;
        }

        reg.Status = RegistrationStatus.Rejected;
        reg.ReviewedByUserId = actorUserId;
        reg.ReviewedAt = DateTime.UtcNow;
        reg.Notes = notes;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "RejectDevice", "DeviceRegistration", reg.Id.ToString(),
            new { reg.MachineId, notes }, ipAddress, ct);

        return true;
    }

    public async Task<bool> RevokeDeviceAsync(
        Guid deviceId,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
        if (device is null)
        {
            return false;
        }

        device.Status = DeviceStatus.Revoked;
        device.ApiKeyHash = null;
        device.LiveStatus = EmployeeLiveStatus.Offline;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "RevokeDevice", "Device", device.Id.ToString(),
            new { device.MachineId, device.DeviceName }, ipAddress, ct);

        return true;
    }

    public async Task<bool> StopDeviceAsync(
        Guid deviceId,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
        if (device is null || device.Status == DeviceStatus.Revoked)
        {
            return false;
        }

        device.Status = DeviceStatus.Stopped;
        device.LiveStatus = EmployeeLiveStatus.Offline;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "StopDevice", "Device", device.Id.ToString(),
            new { device.MachineId, device.DeviceName }, ipAddress, ct);
        return true;
    }

    public async Task<bool> StartDeviceAsync(
        Guid deviceId,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
        if (device is null || device.Status == DeviceStatus.Revoked)
        {
            return false;
        }

        device.Status = DeviceStatus.Approved;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "StartDevice", "Device", device.Id.ToString(),
            new { device.MachineId, device.DeviceName }, ipAddress, ct);
        return true;
    }

    public async Task<bool?> ToggleStarDeviceAsync(
        Guid deviceId,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
        if (device is null)
        {
            return null;
        }

        device.IsStarred = !device.IsStarred;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "ToggleStarDevice", "Device", device.Id.ToString(),
            new { device.IsStarred }, ipAddress, ct);
        return device.IsStarred;
    }

    public async Task<bool> NotifyUninstallAsync(
        string machineId,
        string? apiKey,
        string? windowsUsername,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var device = await _db.Devices
            .Include(d => d.Employee)
            .FirstOrDefaultAsync(d => d.MachineId == machineId.Trim(), ct);

        if (device is null)
        {
            return false;
        }

        // Verify key if device currently has an active key
        if (!string.IsNullOrEmpty(device.ApiKeyHash) &&
            (string.IsNullOrWhiteSpace(apiKey) || HashSecret(apiKey) != device.ApiKeyHash))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        device.Status = DeviceStatus.Revoked;
        device.LiveStatus = EmployeeLiveStatus.Offline;
        device.CurrentApplication = null;
        device.ApiKeyHash = null;
        device.LastSeenAt = now;

        var activeSessions = await _db.AttendanceSessions
            .Where(s => s.DeviceId == device.Id && s.Status == AttendanceStatus.Active)
            .ToListAsync(ct);

        foreach (var session in activeSessions)
        {
            session.Status = AttendanceStatus.Completed;
            session.LastLogoutAt = now;
            session.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(null, windowsUsername ?? device.Employee.Email, "DeviceUninstalled", "Device", device.Id.ToString(),
            new { device.MachineId, device.DeviceName, WindowsUsername = windowsUsername, UninstalledAtUtc = now },
            ipAddress, ct);

        return true;
    }

    public async Task<(Guid DeviceId, Guid EmployeeId)?> ValidateDeviceApiKeyAsync(string machineId, string apiKey, CancellationToken ct = default)
    {
        var hash = HashSecret(apiKey);
        var device = await _db.Devices
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.MachineId == machineId && d.Status == DeviceStatus.Approved && d.ApiKeyHash == hash, ct);

        return device is null ? null : (device.Id, device.EmployeeId);
    }

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var val = await _db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return int.TryParse(val, out var parsed) ? parsed : fallback;
    }

    private static string GenerateApiKey()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return $"tt_dev_{Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=')}";
    }

    private static string HashSecret(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}
