using TeamTrack.Agent.Core.Models;

namespace TeamTrack.Agent.Core.Services;

/// <summary>
/// Tracks foreground application focus sessions, idle state transitions, and lock/unlock events,
/// emitting non-overlapping QueuedAppEvent records.
/// </summary>
public sealed class ActivityTrackerEngine
{
    private readonly object _lock = new();
    private string? _currentProcess;
    private string? _currentExecutable;
    private DateTime? _sessionStartUtc;
    private bool _isIdle;
    private bool _isLocked;
    private long _lastIdleSeconds;

    private readonly List<QueuedAppEvent> _pendingAppEvents = new();
    private readonly List<QueuedLoginEvent> _pendingLoginEvents = new();

    public void RecordLoginEvent(AgentLoginEventType eventType, DateTime utcNow)
    {
        lock (_lock)
        {
            _pendingLoginEvents.Add(new QueuedLoginEvent(Guid.NewGuid(), eventType, utcNow));

            if (eventType is AgentLoginEventType.Lock or AgentLoginEventType.Sleep or AgentLoginEventType.Logout)
            {
                FlushCurrentFocusSessionLocked(utcNow);
                _isLocked = eventType is AgentLoginEventType.Lock or AgentLoginEventType.Sleep;
            }
            else if (eventType is AgentLoginEventType.Unlock or AgentLoginEventType.Resume or AgentLoginEventType.Login)
            {
                _isLocked = false;
            }
        }
    }

    public void Sample(
        (string ProcessName, string ExecutableName)? foregroundApp,
        long idleSeconds,
        int idleThresholdSeconds,
        DateTime utcNow)
    {
        lock (_lock)
        {
            _lastIdleSeconds = idleSeconds;
            if (_isLocked)
            {
                return;
            }

            var nowIdle = idleSeconds >= idleThresholdSeconds;
            var proc = foregroundApp?.ProcessName;
            var exe = foregroundApp?.ExecutableName;

            var appChanged = !string.Equals(_currentProcess, proc, StringComparison.OrdinalIgnoreCase);
            var idleChanged = _isIdle != nowIdle;

            if (appChanged || idleChanged)
            {
                FlushCurrentFocusSessionLocked(utcNow);

                if (!string.IsNullOrWhiteSpace(proc))
                {
                    _currentProcess = proc;
                    _currentExecutable = exe ?? $"{proc}.exe";
                    _sessionStartUtc = utcNow;
                    _isIdle = nowIdle;
                }
                else
                {
                    _currentProcess = null;
                    _currentExecutable = null;
                    _sessionStartUtc = null;
                    _isIdle = nowIdle;
                }
            }
        }
    }

    public (List<QueuedLoginEvent> LoginEvents, List<QueuedAppEvent> AppEvents) DrainPending(DateTime utcNow, bool splitActiveSession = true)
    {
        lock (_lock)
        {
            if (splitActiveSession && _currentProcess is not null && _sessionStartUtc.HasValue)
            {
                var proc = _currentProcess;
                var exe = _currentExecutable ?? $"{proc}.exe";
                var idle = _isIdle;
                FlushCurrentFocusSessionLocked(utcNow);
                _currentProcess = proc;
                _currentExecutable = exe;
                _sessionStartUtc = utcNow;
                _isIdle = idle;
            }

            var logins = _pendingLoginEvents.ToList();
            var apps = _pendingAppEvents.ToList();
            _pendingLoginEvents.Clear();
            _pendingAppEvents.Clear();
            return (logins, apps);
        }
    }

    public (AgentLiveStatus Status, string? CurrentProcess, DateTime? StartedAtUtc, long IdleSeconds) GetSnapshot()
    {
        lock (_lock)
        {
            var status = _isLocked ? AgentLiveStatus.Locked
                : _isIdle ? AgentLiveStatus.Idle
                : AgentLiveStatus.Online;
            return (status, _currentProcess, _sessionStartUtc, _lastIdleSeconds);
        }
    }

    private void FlushCurrentFocusSessionLocked(DateTime utcNow)
    {
        if (_currentProcess is null || !_sessionStartUtc.HasValue)
        {
            return;
        }

        if (utcNow > _sessionStartUtc.Value && (utcNow - _sessionStartUtc.Value).TotalSeconds >= 1)
        {
            _pendingAppEvents.Add(new QueuedAppEvent(
                Guid.NewGuid(),
                _currentProcess,
                _currentExecutable ?? $"{_currentProcess}.exe",
                _sessionStartUtc.Value,
                utcNow,
                _isIdle));
        }

        _currentProcess = null;
        _currentExecutable = null;
        _sessionStartUtc = null;
    }
}
