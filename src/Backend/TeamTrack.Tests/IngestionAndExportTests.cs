using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;
using TeamTrack.Infrastructure.Services;

namespace TeamTrack.Tests;

public class IngestionAndExportTests
{
    private sealed class NoOpNotifier : IRealtimeNotifier
    {
        public Task BroadcastEmployeeStatusAsync(LiveEmployeeDto liveEmployee, CancellationToken ct = default) => Task.CompletedTask;
        public Task BroadcastOverviewAsync(OverviewStatsDto overview, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static TeamTrackDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<TeamTrackDbContext>()
            .UseInMemoryDatabase($"TeamTrackTest_{Guid.NewGuid()}")
            .Options;
        return new TeamTrackDbContext(options);
    }

    [Fact]
    public async Task IngestBatchAsync_DeduplicatesRepeatedEventIds_AndAggregatesSummaries()
    {
        await using var db = CreateInMemoryDb();
        var emp = new Employee { EmployeeCode = "EMP-1", FullName = "Test User", Email = "test@corp.local" };
        db.Employees.Add(emp);
        var device = new Device { MachineId = "M-1", DeviceName = "PC-1", EmployeeId = emp.Id, Status = DeviceStatus.Approved };
        db.Devices.Add(device);
        db.ApplicationCategories.Add(new ApplicationCategory { ProcessName = "code", DisplayName = "VS Code", Category = AppCategory.Development });
        await db.SaveChangesAsync();

        var service = new ActivityIngestionService(db, new NoOpNotifier());
        var now = DateTime.UtcNow;
        var loginEventId = Guid.NewGuid();
        var appEventId = Guid.NewGuid();

        var batch = new SyncBatchRequest(
            "M-1",
            new HeartbeatPayload(EmployeeLiveStatus.Online, "code", now.AddMinutes(-5), 0, now),
            new[] { new LoginLogoutEventPayload(loginEventId, LoginLogoutEventType.Login, now.AddMinutes(-10)) },
            new[] { new AppActivityEventPayload(appEventId, "code", "Code.exe", now.AddMinutes(-10), now.AddMinutes(-5), false) });

        var first = await service.IngestBatchAsync(device.Id, emp.Id, batch);
        Assert.Equal(1, first.AcceptedLoginEvents);
        Assert.Equal(1, first.AcceptedAppEvents);

        // Re-send same batch to test idempotency
        var second = await service.IngestBatchAsync(device.Id, emp.Id, batch);
        Assert.Equal(0, second.AcceptedLoginEvents);
        Assert.Equal(1, second.DuplicateLoginEvents);
        Assert.Equal(0, second.AcceptedAppEvents);
        Assert.Equal(1, second.DuplicateAppEvents);

        var summary = await db.ActivitySummaries.SingleAsync();
        Assert.Equal(300, summary.TotalFocusedSeconds);
        Assert.Equal(AppCategory.Development, summary.Category);
    }

    [Fact]
    public async Task ReportExportService_GeneratesNonEmptyCsvAndExcel()
    {
        await using var db = CreateInMemoryDb();
        var emp = new Employee { EmployeeCode = "EMP-2", FullName = "Jane Doe", Email = "jane@corp.local" };
        db.Employees.Add(emp);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.DailyEmployeeSummaries.Add(new DailyEmployeeSummary
        {
            EmployeeId = emp.Id,
            WorkDate = today,
            FirstLoginAt = DateTime.UtcNow.AddHours(-6),
            TotalLoggedInSeconds = 21600,
            TotalActiveSeconds = 19800,
            TotalIdleSeconds = 1200,
            TotalLockedSeconds = 600,
            TopApplication = "devenv"
        });
        await db.SaveChangesAsync();

        var queryService = new DashboardQueryService(db, new AuditService(db));
        var exportService = new ReportExportService(queryService);
        var filter = new ReportFilterRequest(today.AddDays(-1), today, null, null, null);

        var csvBytes = await exportService.ExportCsvAsync(filter);
        var csvText = System.Text.Encoding.UTF8.GetString(csvBytes);
        Assert.Contains("EMP-2", csvText);
        Assert.Contains("Jane Doe", csvText);

        var xlsxBytes = await exportService.ExportExcelAsync(filter);
        Assert.True(xlsxBytes.Length > 1000);
        // XLSX files are ZIP archives starting with 'PK'
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);
    }
}
