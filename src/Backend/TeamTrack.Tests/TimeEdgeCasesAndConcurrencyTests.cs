using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Application.Services;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;
using TeamTrack.Infrastructure.Services;

namespace TeamTrack.Tests;

public class TimeEdgeCasesAndConcurrencyTests
{
    private sealed class NoOpNotifier : IRealtimeNotifier
    {
        public Task BroadcastEmployeeStatusAsync(LiveEmployeeDto liveEmployee, CancellationToken ct = default) => Task.CompletedTask;
        public Task BroadcastOverviewAsync(OverviewStatsDto overview, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public void NormalizeNonOverlappingIntervals_HandlesMidnightTransitionAndRejectsNegativeDurations()
    {
        var beforeMidnight = new DateTime(2026, 12, 18, 23, 55, 0, DateTimeKind.Utc);
        var afterMidnight = new DateTime(2026, 12, 19, 0, 15, 0, DateTimeKind.Utc);

        var events = new[]
        {
            new AppActivityEventPayload(Guid.NewGuid(), "code", "Code.exe", beforeMidnight, afterMidnight, false),
            // Negative duration -> must be discarded
            new AppActivityEventPayload(Guid.NewGuid(), "chrome", "chrome.exe", afterMidnight, beforeMidnight, false)
        };

        var normalized = TimeCalculationEngine.NormalizeNonOverlappingIntervals(events);

        Assert.Single(normalized);
        Assert.Equal(1200, normalized[0].DurationSeconds); // 20 minutes across midnight
    }

    [Fact]
    public void CalculateLoginDurationSeconds_HandlesMissingLogoutUsingReferenceTime()
    {
        var login = new DateTime(2026, 12, 18, 8, 30, 0, DateTimeKind.Utc);
        var lastHeartbeat = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

        var duration = TimeCalculationEngine.CalculateLoginDurationSeconds(login, null, lastHeartbeat);
        Assert.Equal(12600, duration); // 3.5 hours
    }

    [Fact]
    public async Task ConcurrentIngestion_MultipleAgentsSimultaneously_PersistsAllUniqueEvents()
    {
        var dbName = $"TeamTrackPerf_{Guid.NewGuid()}";
        var options = new DbContextOptionsBuilder<TeamTrackDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var agentCount = 10;
        var devices = new List<(Guid DeviceId, Guid EmployeeId, string MachineId)>();

        await using (var seedDb = new TeamTrackDbContext(options))
        {
            for (var i = 0; i < agentCount; i++)
            {
                var emp = new Employee { EmployeeCode = $"P-{i}", FullName = $"Perf User {i}", Email = $"p{i}@corp.local" };
                seedDb.Employees.Add(emp);
                var dev = new Device { MachineId = $"PM-{i}", DeviceName = $"PC-{i}", EmployeeId = emp.Id, Status = DeviceStatus.Approved };
                seedDb.Devices.Add(dev);
                devices.Add((dev.Id, emp.Id, dev.MachineId));
            }
            await seedDb.SaveChangesAsync();
        }

        var sw = Stopwatch.StartNew();
        var now = DateTime.UtcNow;

        var tasks = devices.Select(async d =>
        {
            await using var db = new TeamTrackDbContext(options);
            var svc = new ActivityIngestionService(db, new NoOpNotifier());
            var appEvents = Enumerable.Range(0, 20).Select(k =>
                new AppActivityEventPayload(
                    Guid.NewGuid(),
                    k % 2 == 0 ? "code" : "chrome",
                    k % 2 == 0 ? "Code.exe" : "chrome.exe",
                    now.AddMinutes(-40 + k * 2),
                    now.AddMinutes(-38 + k * 2),
                    false)).ToList();

            var batch = new SyncBatchRequest(
                d.MachineId,
                new HeartbeatPayload(EmployeeLiveStatus.Online, "code", now.AddMinutes(-2), 0, now),
                new[] { new LoginLogoutEventPayload(Guid.NewGuid(), LoginLogoutEventType.Login, now.AddMinutes(-40)) },
                appEvents);

            return await svc.IngestBatchAsync(d.DeviceId, d.EmployeeId, batch);
        });

        var results = await Task.WhenAll(tasks);
        sw.Stop();

        Assert.All(results, r => Assert.Equal(20, r.AcceptedAppEvents));
        Assert.True(sw.ElapsedMilliseconds < 15000, $"Concurrent ingestion took {sw.ElapsedMilliseconds}ms");

        await using var verifyDb = new TeamTrackDbContext(options);
        Assert.Equal(200, await verifyDb.ApplicationActivityEvents.CountAsync());
        Assert.Equal(10, await verifyDb.AttendanceSessions.CountAsync());
    }
}
