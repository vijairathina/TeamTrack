using System.Runtime.Versioning;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TeamTrack.Agent.Core.Models;

namespace TeamTrack.Agent.Core.Services;

[SupportedOSPlatform("windows")]
public sealed class AgentSyncWorker : BackgroundService
{
    private readonly ISystemActivityProbe _probe;
    private readonly EncryptedStorageService _storage;
    private readonly AgentApiClient _api;
    private readonly ILogger<AgentSyncWorker> _logger;
    private readonly ActivityTrackerEngine _engine = new();

    private AgentConfig _config;
    private readonly string _macAddress = DeviceEnvironmentProbe.GetPrimaryMacAddress();
    private readonly string _windowsUsername = DeviceEnvironmentProbe.GetWindowsUsername();
    private string _currentLocation = "Resolving...";
    private bool _isConnected;
    private bool _wasRevoked;
    private DateTime? _lastSyncUtc;
    private string _statusMessage = "Initializing...";
    private volatile bool _immediateSyncRequested;

    public event Action<AgentStatusSnapshot>? StatusUpdated;

    public AgentSyncWorker(
        ISystemActivityProbe probe,
        EncryptedStorageService storage,
        AgentApiClient api,
        ILogger<AgentSyncWorker> logger)
    {
        _probe = probe;
        _storage = storage;
        _api = api;
        _logger = logger;
        _config = _storage.LoadConfig();
        if (!string.IsNullOrWhiteSpace(_config.DeviceApiKey) && !_config.IsRegistrationLocked)
        {
            _config.IsRegistrationLocked = true;
            _storage.SaveConfig(_config);
        }
    }

    public AgentConfig GetConfig() => _config;

    public void UpdateConnectionSettings(string backendUrl, string employeeEmail)
    {
        _config.BackendUrl = backendUrl.Trim();
        _config.EmployeeEmail = employeeEmail.Trim();
        _storage.SaveConfig(_config);
        _immediateSyncRequested = true;
    }

    public async Task<string> RequestRegistrationAsync(string backendUrl, string employeeIdOrEmail, CancellationToken ct = default)
    {
        _config.BackendUrl = string.IsNullOrWhiteSpace(backendUrl) ? "http://localhost:5050" : backendUrl.Trim();
        _config.EmployeeEmail = string.IsNullOrWhiteSpace(employeeIdOrEmail) ? "AUTO" : employeeIdOrEmail.Trim();
        _storage.SaveConfig(_config);

        using var geoHttp = new HttpClient();
        _currentLocation = await DeviceEnvironmentProbe.GetApproximateLocationAsync(geoHttp, ct);

        RegisterDeviceApiResponse? resp;
        try
        {
            resp = await _api.RegisterAsync(_config.BackendUrl, new RegisterDeviceApiRequest(
                _config.MachineId,
                Environment.MachineName,
                Environment.OSVersion.VersionString,
                "1.0.0",
                _config.EmployeeEmail,
                _macAddress,
                _windowsUsername,
                _currentLocation), ct);
        }
        catch
        {
            _isConnected = false;
            _statusMessage = "Server offline – logging locally & retrying registration...";
            NotifyStatus();
            return _statusMessage;
        }

        if (resp is null)
        {
            _isConnected = false;
            _statusMessage = "Registration request failed. Retrying...";
            NotifyStatus();
            return _statusMessage;
        }

        _isConnected = true;
        if (!string.IsNullOrWhiteSpace(resp.EmployeeCode))
        {
            _config.EmployeeEmail = resp.EmployeeCode;
        }

        if (string.Equals(resp.Status, "Revoked", StringComparison.OrdinalIgnoreCase))
        {
            _config.DeviceApiKey = null;
            _config.IsRegistrationLocked = false;
            _wasRevoked = true;
            _storage.SaveConfig(_config);
            _statusMessage = "Device revoked by administrator. You can edit Server / Employee ID.";
        }
        else if (!string.IsNullOrEmpty(resp.DeviceApiKey))
        {
            _wasRevoked = false;
            _config.DeviceApiKey = resp.DeviceApiKey;
            _config.DeviceId = resp.DeviceId;
            _config.EmployeeId = resp.EmployeeId;
            _config.EmployeeName = resp.EmployeeName;
            _config.IdleThresholdSeconds = resp.IdleThresholdSeconds;
            _config.SyncIntervalSeconds = resp.SyncIntervalSeconds;
            _config.IsRegistrationLocked = true;
            _storage.SaveConfig(_config);
            _statusMessage = $"Authorized ({_config.EmployeeEmail} – {resp.EmployeeName})";
            _immediateSyncRequested = true;
        }
        else
        {
            _config.IsRegistrationLocked = true;
            _storage.SaveConfig(_config);
            _statusMessage = $"Registered ({_config.EmployeeEmail}) – {resp.Status} (awaiting admin approval)";
        }

        NotifyStatus();
        return _statusMessage;
    }

    public void NotifySystemSessionEvent(AgentLoginEventType eventType)
    {
        if (string.IsNullOrWhiteSpace(_config.DeviceApiKey))
        {
            return;
        }

        _engine.RecordLoginEvent(eventType, DateTime.UtcNow);
        _immediateSyncRequested = true;
    }

    public AgentStatusSnapshot GetStatusSnapshot()
    {
        var (live, proc, startedAt, idleSec) = _engine.GetSnapshot();
        var queue = _storage.LoadQueue();
        var isAuth = !string.IsNullOrWhiteSpace(_config.DeviceApiKey);

        return new AgentStatusSnapshot(
            isAuth,
            _config.IsRegistrationLocked,
            _isConnected,
            isAuth ? live : AgentLiveStatus.Offline,
            proc,
            startedAt,
            idleSec,
            queue.LoginEvents.Count + queue.AppEvents.Count,
            _lastSyncUtc,
            _statusMessage,
            _macAddress,
            _windowsUsername,
            _currentLocation);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _engine.RecordLoginEvent(AgentLoginEventType.Login, DateTime.UtcNow);

        if (!string.IsNullOrWhiteSpace(_config.DeviceApiKey))
        {
            _statusMessage = $"Monitoring active ({_config.EmployeeEmail})";
        }
        else
        {
            _statusMessage = "Auto-registering with server...";
        }

        var lastSyncAttempt = DateTime.MinValue;
        var lastRegisterAttempt = DateTime.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTime.UtcNow;
                var fg = _probe.GetForegroundApplication();
                var idle = _probe.GetIdleSeconds();
                _engine.Sample(fg, idle, _config.IdleThresholdSeconds, now);

                if (string.IsNullOrWhiteSpace(_config.DeviceApiKey))
                {
                    // Buffer activity locally while offline or awaiting admin approval
                    if ((now - lastSyncAttempt).TotalSeconds >= 30)
                    {
                        lastSyncAttempt = now;
                        BufferPendingEventsLocally(now);
                    }

                    // Auto-register / poll for approval every 15 seconds unless awaiting user edit after revocation
                    if (!_wasRevoked && (now - lastRegisterAttempt).TotalSeconds >= 15)
                    if ((now - lastRegisterAttempt).TotalSeconds >= 15)
                    {
                        lastRegisterAttempt = now;
                        await RequestRegistrationAsync(_config.BackendUrl, _config.EmployeeEmail, stoppingToken);
                    }
                }
                else
                {
                    var syncInterval = Math.Clamp(_config.SyncIntervalSeconds, 30, 60);
                    if (_immediateSyncRequested || (now - lastSyncAttempt).TotalSeconds >= syncInterval)
                    {
                        _immediateSyncRequested = false;
                        lastSyncAttempt = now;
                        await FlushAndSyncAsync(now, stoppingToken);
                    }
                }

                NotifyStatus();
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Agent loop error.");
                _isConnected = false;
                _statusMessage = "Offline – buffering events locally";
                NotifyStatus();
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }

        _engine.RecordLoginEvent(AgentLoginEventType.Logout, DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(_config.DeviceApiKey))
        {
            try
            {
                await FlushAndSyncAsync(DateTime.UtcNow, CancellationToken.None);
            }
            catch
            {
                BufferPendingEventsLocally(DateTime.UtcNow);
            }
        }
        else
        {
            BufferPendingEventsLocally(DateTime.UtcNow);
        }
    }

    private void BufferPendingEventsLocally(DateTime now)
    {
        var (newLogins, newApps) = _engine.DrainPending(now, splitActiveSession: true);
        if (newLogins.Count == 0 && newApps.Count == 0)
        {
            return;
        }
        var queue = _storage.LoadQueue();
        queue.LoginEvents.AddRange(newLogins);
        queue.AppEvents.AddRange(newApps);
        _storage.SaveQueue(queue);
    }

    private async Task FlushAndSyncAsync(DateTime now, CancellationToken ct)
    {
        var (newLogins, newApps) = _engine.DrainPending(now, splitActiveSession: true);
        var queue = _storage.LoadQueue();

        if (newLogins.Count > 0 || newApps.Count > 0)
        {
            queue.LoginEvents.AddRange(newLogins);
            queue.AppEvents.AddRange(newApps);
            _storage.SaveQueue(queue);
        }

        using var geoHttp = new HttpClient();
        _currentLocation = await DeviceEnvironmentProbe.GetApproximateLocationAsync(geoHttp, ct);

        var (live, proc, startedAt, idleSec) = _engine.GetSnapshot();
        var payload = new SyncBatchApiRequest(
            _config.MachineId,
            new HeartbeatApiPayload(live, proc, startedAt, idleSec, now, _currentLocation),
            queue.LoginEvents,
            queue.AppEvents);

        var (resp, isUnauthorized) = await _api.SyncAsync(_config.BackendUrl, _config.MachineId, _config.DeviceApiKey!, payload, ct);
        if (isUnauthorized)
        {
            _isConnected = false;
            var check = await _api.RegisterAsync(_config.BackendUrl, new RegisterDeviceApiRequest(
                _config.MachineId,
                Environment.MachineName,
                Environment.OSVersion.VersionString,
                "1.0.0",
                _config.EmployeeEmail,
                _macAddress,
                _windowsUsername,
                _currentLocation), ct);

            if (check is not null && !string.IsNullOrEmpty(check.DeviceApiKey))
            {
                _config.DeviceApiKey = check.DeviceApiKey;
                _config.IsRegistrationLocked = true;
                _storage.SaveConfig(_config);
                _statusMessage = $"Re-authorized for {check.EmployeeName}";
            }
            else if (check is not null && string.Equals(check.Status, "Stopped", StringComparison.OrdinalIgnoreCase))
            {
                _statusMessage = "Monitoring stopped by administrator";
            }
            else
            {
                _config.DeviceApiKey = null;
                _config.IsRegistrationLocked = false;
                _wasRevoked = true;
                _storage.SaveConfig(_config);
                _statusMessage = "Device revoked by administrator – registration unlocked";
            }
            return;
        }

        if (resp is not null)
        {
            _isConnected = true;
            _lastSyncUtc = now;
            _config.IdleThresholdSeconds = resp.IdleThresholdSeconds;
            _storage.SaveConfig(_config);

            queue.LoginEvents.Clear();
            queue.AppEvents.Clear();
            _storage.SaveQueue(queue);

            _statusMessage = "Monitoring active & synced";
        }
        else
        {
            _isConnected = false;
            _statusMessage = $"Offline – {queue.LoginEvents.Count + queue.AppEvents.Count} events queued";
        }
    }

    private void NotifyStatus() => StatusUpdated?.Invoke(GetStatusSnapshot());
}
