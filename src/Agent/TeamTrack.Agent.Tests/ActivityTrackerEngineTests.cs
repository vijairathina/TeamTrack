using TeamTrack.Agent.Core.Models;
using TeamTrack.Agent.Core.Services;

namespace TeamTrack.Agent.Tests;

public class ActivityTrackerEngineTests
{
    [Fact]
    public void Sample_EmitsNonOverlappingEvents_OnAppSwitchAndIdleTransition()
    {
        var engine = new ActivityTrackerEngine();
        var t0 = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);

        engine.RecordLoginEvent(AgentLoginEventType.Login, t0);
        engine.Sample(("code", "Code.exe"), 5, 300, t0);
        engine.Sample(("chrome", "chrome.exe"), 10, 300, t0.AddMinutes(5));
        // Exceeds 300s idle threshold
        engine.Sample(("chrome", "chrome.exe"), 310, 300, t0.AddMinutes(10));

        var (logins, apps) = engine.DrainPending(t0.AddMinutes(15), splitActiveSession: false);

        Assert.Single(logins);
        Assert.Equal(AgentLoginEventType.Login, logins[0].EventType);

        Assert.Equal(2, apps.Count);
        Assert.Equal("code", apps[0].ProcessName);
        Assert.False(apps[0].IsIdle);
        Assert.Equal(t0, apps[0].StartedAtUtc);
        Assert.Equal(t0.AddMinutes(5), apps[0].EndedAtUtc);

        Assert.Equal("chrome", apps[1].ProcessName);
        Assert.False(apps[1].IsIdle);
        Assert.Equal(t0.AddMinutes(5), apps[1].StartedAtUtc);
        Assert.Equal(t0.AddMinutes(10), apps[1].EndedAtUtc);
    }

    [Fact]
    public void EncryptedStorageService_RoundTripsQueueAndConfig()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TeamTrackAgentTest_{Guid.NewGuid()}");
        try
        {
            var storage = new EncryptedStorageService(tempDir);
            var cfg = storage.LoadConfig();
            cfg.EmployeeEmail = "dev@corp.local";
            cfg.DeviceApiKey = "secret-key-123";
            storage.SaveConfig(cfg);

            var loadedCfg = storage.LoadConfig();
            Assert.Equal("dev@corp.local", loadedCfg.EmployeeEmail);
            Assert.Equal("secret-key-123", loadedCfg.DeviceApiKey);

            var queue = new AgentQueueData();
            queue.LoginEvents.Add(new QueuedLoginEvent(Guid.NewGuid(), AgentLoginEventType.Login, DateTime.UtcNow));
            storage.SaveQueue(queue);

            var loadedQueue = storage.LoadQueue();
            Assert.Single(loadedQueue.LoginEvents);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void PruneExpiredEvents_Keeps30DaysAndRemovesOlderEvents()
    {
        var now = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        var queue = new AgentQueueData();
        queue.LoginEvents.Add(new QueuedLoginEvent(Guid.NewGuid(), AgentLoginEventType.Login, now.AddDays(-31)));
        queue.LoginEvents.Add(new QueuedLoginEvent(Guid.NewGuid(), AgentLoginEventType.Login, now.AddDays(-29)));

        queue.AppEvents.Add(new QueuedAppEvent(Guid.NewGuid(), "code", "Code.exe", now.AddDays(-35), now.AddDays(-34), false));
        queue.AppEvents.Add(new QueuedAppEvent(Guid.NewGuid(), "chrome", "chrome.exe", now.AddDays(-10), now.AddDays(-10).AddMinutes(5), false));

        EncryptedStorageService.PruneExpiredEvents(queue, now, retentionDays: 30);

        Assert.Single(queue.LoginEvents);
        Assert.Equal(now.AddDays(-29), queue.LoginEvents[0].OccurredAtUtc);

        Assert.Single(queue.AppEvents);
        Assert.Equal("chrome", queue.AppEvents[0].ProcessName);
    }
}
