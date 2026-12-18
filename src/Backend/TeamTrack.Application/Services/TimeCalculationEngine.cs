using TeamTrack.Application.DTOs;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;

namespace TeamTrack.Application.Services;

/// <summary>
/// Pure, deterministic calculation engine for TeamTrack time and activity rules.
/// </summary>
public static class TimeCalculationEngine
{
    public sealed record NormalizedAppInterval(
        Guid EventId,
        string ProcessName,
        string ExecutableName,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        long DurationSeconds,
        bool IsIdle);

    /// <summary>
    /// Ensures application activity intervals are non-overlapping and have valid positive durations.
    /// Overlapping portions are clipped against the latest prior interval end time.
    /// </summary>
    public static IReadOnlyList<NormalizedAppInterval> NormalizeNonOverlappingIntervals(
        IEnumerable<AppActivityEventPayload> rawEvents,
        DateTime? existingLatestEndUtc = null)
    {
        var ordered = rawEvents
            .Where(e => e.EndedAtUtc > e.StartedAtUtc && !string.IsNullOrWhiteSpace(e.ProcessName))
            .OrderBy(e => e.StartedAtUtc)
            .ThenBy(e => e.EndedAtUtc)
            .ToList();

        var result = new List<NormalizedAppInterval>(ordered.Count);
        var watermark = existingLatestEndUtc ?? DateTime.MinValue;

        foreach (var ev in ordered)
        {
            var effectiveStart = ev.StartedAtUtc < watermark ? watermark : ev.StartedAtUtc;
            if (ev.EndedAtUtc <= effectiveStart)
            {
                continue;
            }

            var durationSeconds = (long)Math.Round((ev.EndedAtUtc - effectiveStart).TotalSeconds, MidpointRounding.AwayFromZero);
            if (durationSeconds <= 0)
            {
                continue;
            }

            result.Add(new NormalizedAppInterval(
                ev.EventId,
                ev.ProcessName.Trim(),
                string.IsNullOrWhiteSpace(ev.ExecutableName) ? ev.ProcessName.Trim() : ev.ExecutableName.Trim(),
                DateTime.SpecifyKind(effectiveStart, DateTimeKind.Utc),
                DateTime.SpecifyKind(ev.EndedAtUtc, DateTimeKind.Utc),
                durationSeconds,
                ev.IsIdle));

            watermark = ev.EndedAtUtc;
        }

        return result;
    }

    /// <summary>
    /// Calculates session login duration in seconds: Logout (or reference time) minus FirstLogin.
    /// </summary>
    public static long CalculateLoginDurationSeconds(DateTime firstLoginUtc, DateTime? lastLogoutUtc, DateTime referenceUtc)
    {
        var end = lastLogoutUtc ?? referenceUtc;
        if (end <= firstLoginUtc)
        {
            return 0;
        }

        return (long)Math.Floor((end - firstLoginUtc).TotalSeconds);
    }

    /// <summary>
    /// Calculates active duration = Monitored session duration - (idle + locked), clamped at 0.
    /// </summary>
    public static long CalculateActiveDurationSeconds(long totalSessionSeconds, long totalIdleSeconds, long totalLockedSeconds)
    {
        var excluded = Math.Max(0, totalIdleSeconds) + Math.Max(0, totalLockedSeconds);
        return Math.Max(0, totalSessionSeconds - excluded);
    }

    /// <summary>
    /// Computes idle and locked durations from ordered Login/Logout/Lock/Unlock/Sleep/Resume events
    /// and non-overlapping application activity events.
    /// </summary>
    public static (long LockedSeconds, long BreakSeconds) CalculateLockedAndBreakSeconds(
        IEnumerable<LoginLogoutEvent> events,
        DateTime? sessionEndUtc = null)
    {
        var ordered = events.OrderBy(e => e.OccurredAt).ToList();
        long lockedSeconds = 0;
        DateTime? lockStart = null;

        foreach (var ev in ordered)
        {
            switch (ev.EventType)
            {
                case LoginLogoutEventType.Lock:
                case LoginLogoutEventType.Sleep:
                    lockStart ??= ev.OccurredAt;
                    break;
                case LoginLogoutEventType.Unlock:
                case LoginLogoutEventType.Resume:
                case LoginLogoutEventType.Logout:
                    if (lockStart.HasValue && ev.OccurredAt > lockStart.Value)
                    {
                        lockedSeconds += (long)Math.Floor((ev.OccurredAt - lockStart.Value).TotalSeconds);
                    }
                    lockStart = null;
                    break;
            }
        }

        if (lockStart.HasValue && sessionEndUtc.HasValue && sessionEndUtc.Value > lockStart.Value)
        {
            lockedSeconds += (long)Math.Floor((sessionEndUtc.Value - lockStart.Value).TotalSeconds);
        }

        return (lockedSeconds, lockedSeconds);
    }
}
