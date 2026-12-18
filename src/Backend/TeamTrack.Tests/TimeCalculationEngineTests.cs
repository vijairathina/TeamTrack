using TeamTrack.Application.DTOs;
using TeamTrack.Application.Services;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;

namespace TeamTrack.Tests;

public class TimeCalculationEngineTests
{
    [Fact]
    public void NormalizeNonOverlappingIntervals_ClipsOverlappingSessions()
    {
        var baseTime = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            new AppActivityEventPayload(Guid.NewGuid(), "code", "Code.exe", baseTime, baseTime.AddMinutes(10), false),
            // Overlaps by 4 minutes with previous interval
            new AppActivityEventPayload(Guid.NewGuid(), "chrome", "chrome.exe", baseTime.AddMinutes(6), baseTime.AddMinutes(16), false),
            // Completely inside previous interval -> should be discarded
            new AppActivityEventPayload(Guid.NewGuid(), "slack", "slack.exe", baseTime.AddMinutes(8), baseTime.AddMinutes(12), false)
        };

        var result = TimeCalculationEngine.NormalizeNonOverlappingIntervals(events);

        Assert.Equal(2, result.Count);
        Assert.Equal("code", result[0].ProcessName);
        Assert.Equal(600, result[0].DurationSeconds);

        Assert.Equal("chrome", result[1].ProcessName);
        Assert.Equal(baseTime.AddMinutes(10), result[1].StartedAtUtc);
        Assert.Equal(360, result[1].DurationSeconds);
    }

    [Fact]
    public void CalculateActiveDurationSeconds_SubtractsIdleAndLocked()
    {
        var total = 8 * 3600L;   // 8 hours
        var idle = 1800L;        // 30 mins
        var locked = 900L;       // 15 mins

        var active = TimeCalculationEngine.CalculateActiveDurationSeconds(total, idle, locked);

        Assert.Equal(26100L, active); // 7h 15m
    }

    [Fact]
    public void CalculateActiveDurationSeconds_ClampsAtZero()
    {
        var active = TimeCalculationEngine.CalculateActiveDurationSeconds(100, 80, 50);
        Assert.Equal(0, active);
    }

    [Fact]
    public void CalculateLockedAndBreakSeconds_ComputesLockAndSleepIntervals()
    {
        var t0 = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            new LoginLogoutEvent { EventType = LoginLogoutEventType.Login, OccurredAt = t0 },
            new LoginLogoutEvent { EventType = LoginLogoutEventType.Lock, OccurredAt = t0.AddHours(2) },
            new LoginLogoutEvent { EventType = LoginLogoutEventType.Unlock, OccurredAt = t0.AddHours(2).AddMinutes(15) },
            new LoginLogoutEvent { EventType = LoginLogoutEventType.Sleep, OccurredAt = t0.AddHours(5) },
            new LoginLogoutEvent { EventType = LoginLogoutEventType.Resume, OccurredAt = t0.AddHours(5).AddMinutes(30) }
        };

        var (locked, breakSec) = TimeCalculationEngine.CalculateLockedAndBreakSeconds(events, t0.AddHours(8));

        Assert.Equal(2700L, locked); // 45 minutes total
        Assert.Equal(2700L, breakSec);
    }
}
