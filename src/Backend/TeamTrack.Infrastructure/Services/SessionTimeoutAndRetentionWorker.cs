using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TeamTrack.Application.Services;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

/// <summary>
/// Handles unexpected agent shutdowns (missing logout events) by closing stale active sessions
/// and enforces configurable data retention policies.
/// </summary>
public sealed class SessionTimeoutAndRetentionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SessionTimeoutAndRetentionWorker> _logger;
    private DateOnly _lastRetentionRunDate = DateOnly.MinValue;

    public SessionTimeoutAndRetentionWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<SessionTimeoutAndRetentionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CloseTimedOutSessionsAsync(stoppingToken);
                await RunRetentionCleanupIfDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error in SessionTimeoutAndRetentionWorker.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }

    private async Task CloseTimedOutSessionsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeamTrackDbContext>();

        var timeoutSetting = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == "HeartbeatTimeoutSeconds")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);

        var timeoutSeconds = int.TryParse(timeoutSetting, out var parsed) ? parsed : 300;
        var cutoff = DateTime.UtcNow.AddSeconds(-timeoutSeconds);

        var staleSessions = await db.AttendanceSessions
            .Include(s => s.Device)
            .Where(s => s.Status == AttendanceStatus.Active && s.LastHeartbeatAt < cutoff)
            .ToListAsync(ct);

        if (staleSessions.Count == 0)
        {
            return;
        }

        foreach (var session in staleSessions)
        {
            session.Status = AttendanceStatus.ClosedByTimeout;
            session.LastLogoutAt = session.LastHeartbeatAt;
            session.TotalSessionSeconds = TimeCalculationEngine.CalculateLoginDurationSeconds(
                session.FirstLoginAt, session.LastLogoutAt, session.LastHeartbeatAt);
            session.TotalActiveSeconds = TimeCalculationEngine.CalculateActiveDurationSeconds(
                session.TotalSessionSeconds, session.TotalIdleSeconds, session.TotalLockedSeconds);
            session.UpdatedAt = DateTime.UtcNow;

            session.Device.LiveStatus = EmployeeLiveStatus.Offline;
            session.Device.CurrentApplication = null;
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Closed {Count} stale attendance sessions due to heartbeat timeout.", staleSessions.Count);
    }

    private async Task RunRetentionCleanupIfDueAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (_lastRetentionRunDate == today)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeamTrackDbContext>();

        var retentionSetting = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == "DataRetentionDays")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);

        var retentionDays = int.TryParse(retentionSetting, out var parsed) ? parsed : 365;
        if (retentionDays <= 0)
        {
            _lastRetentionRunDate = today;
            return;
        }

        if (!db.Database.IsRelational())
        {
            _lastRetentionRunDate = today;
            return;
        }

        var cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
        var cutoffDate = DateOnly.FromDateTime(cutoffUtc);

        await db.ApplicationActivityEvents.Where(e => e.EndedAt < cutoffUtc).ExecuteDeleteAsync(ct);
        await db.LoginLogoutEvents.Where(e => e.OccurredAt < cutoffUtc).ExecuteDeleteAsync(ct);
        await db.ActivitySummaries.Where(s => s.WorkDate < cutoffDate).ExecuteDeleteAsync(ct);
        await db.DailyEmployeeSummaries.Where(s => s.WorkDate < cutoffDate).ExecuteDeleteAsync(ct);
        await db.AttendanceSessions.Where(s => s.WorkDate < cutoffDate).ExecuteDeleteAsync(ct);

        _lastRetentionRunDate = today;
        _logger.LogInformation("Data retention cleanup completed for records older than {CutoffDate}.", cutoffDate);
    }
}
