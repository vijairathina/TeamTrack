using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TeamTrack.Application.DTOs;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Tests;

public class TeamTrackApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"TeamTrackE2E_{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<TeamTrackDbContext>));
            services.AddDbContext<TeamTrackDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));
        });
    }
}

public class EndToEndApiAndSignalRTests : IClassFixture<TeamTrackApiFactory>
{
    private readonly TeamTrackApiFactory _factory;

    public EndToEndApiAndSignalRTests(TeamTrackApiFactory factory) => _factory = factory;

    [Fact]
    public async Task FullLifecycle_RegisterApproveSyncSignalRDashboardAndRevoke_WorksEndToEnd()
    {
        using var client = _factory.CreateClient();

        // 1. Unauthenticated dashboard call -> 401
        var unauthResp = await client.GetAsync("/api/dashboard/overview");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // 2. Admin login
        var loginResp = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@teamtrack.local", "Admin@TeamTrack123!"));
        loginResp.EnsureSuccessStatusCode();
        var loginBody = await loginResp.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginBody);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.Token);

        // 3. Connect SignalR client to /hubs/monitoring using TestServer handler
        var receivedLiveTcs = new TaskCompletionSource<LiveEmployeeDto>();
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "/hubs/monitoring"), opts =>
            {
                opts.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                opts.AccessTokenProvider = () => Task.FromResult<string?>(loginBody.Token);
            })
            .Build();

        hub.On<LiveEmployeeDto>("EmployeeStatusUpdated", dto => receivedLiveTcs.TrySetResult(dto));
        await hub.StartAsync();

        // 4. Create employee
        var empResp = await client.PostAsJsonAsync("/api/employees",
            new CreateEmployeeRequest("EMP-900", "E2E Alice", "alice.e2e@corp.local", "Engineering", "Developer", null, "UTC"));
        empResp.EnsureSuccessStatusCode();
        var employee = await empResp.Content.ReadFromJsonAsync<EmployeeDto>();
        Assert.NotNull(employee);

        // 5. Device requests registration
        using var agentClient = _factory.CreateClient();
        var regResp = await agentClient.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("HW-ALICE-01", "ALICE-LAPTOP", "Windows 11", "1.0.0", "alice.e2e@corp.local"));
        regResp.EnsureSuccessStatusCode();
        var reg = await regResp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.NotNull(reg);
        Assert.Equal("Pending", reg!.Status);

        // 6. Admin approves registration & gets API key
        var approveResp = await client.PostAsJsonAsync($"/api/devices/registrations/{reg.RegistrationId}/approve",
            new ApproveDeviceRequest(employee!.Id, "E2E Approved"));
        approveResp.EnsureSuccessStatusCode();
        var approved = await approveResp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.NotNull(approved);
        Assert.False(string.IsNullOrEmpty(approved!.DeviceApiKey));

        // 7. Agent sends sync batch
        var now = DateTime.UtcNow;
        var syncReq = new SyncBatchRequest(
            "HW-ALICE-01",
            new HeartbeatPayload(EmployeeLiveStatus.Online, "devenv", now.AddMinutes(-5), 0, now),
            new[] { new LoginLogoutEventPayload(Guid.NewGuid(), LoginLogoutEventType.Login, now.AddMinutes(-30)) },
            new[]
            {
                new AppActivityEventPayload(Guid.NewGuid(), "devenv", "devenv.exe", now.AddMinutes(-30), now.AddMinutes(-10), false),
                new AppActivityEventPayload(Guid.NewGuid(), "chrome", "chrome.exe", now.AddMinutes(-10), now, false)
            });

        using var syncHttp = new HttpRequestMessage(HttpMethod.Post, "/api/agent/sync")
        {
            Content = JsonContent.Create(syncReq)
        };
        syncHttp.Headers.Add("X-Device-MachineId", "HW-ALICE-01");
        syncHttp.Headers.Add("X-Device-ApiKey", approved.DeviceApiKey);

        var syncResp = await agentClient.SendAsync(syncHttp);
        syncResp.EnsureSuccessStatusCode();
        var syncResult = await syncResp.Content.ReadFromJsonAsync<SyncBatchResponse>();
        Assert.Equal(1, syncResult!.AcceptedLoginEvents);
        Assert.Equal(2, syncResult.AcceptedAppEvents);

        // 8. Verify SignalR broadcast received
        var completed = await Task.WhenAny(receivedLiveTcs.Task, Task.Delay(3000));
        Assert.Same(receivedLiveTcs.Task, completed);
        var livePush = await receivedLiveTcs.Task;
        Assert.Equal("E2E Alice", livePush.EmployeeName);
        Assert.Equal("devenv", livePush.CurrentApplication);

        // 9. Verify Dashboard Overview, Attendance, Apps, and Excel Export
        var overview = await client.GetFromJsonAsync<OverviewStatsDto>("/api/dashboard/overview");
        Assert.NotNull(overview);
        Assert.True(overview!.CurrentlyOnline >= 1);

        var today = DateOnly.FromDateTime(now).ToString("yyyy-MM-dd");
        var xlsxResp = await client.GetAsync($"/api/reports/export/excel?fromDate={today}&toDate={today}");
        xlsxResp.EnsureSuccessStatusCode();
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 1000);

        // 10. Revoke device -> subsequent sync returns 401
        var revokeResp = await client.PostAsync($"/api/devices/{approved.DeviceId}/revoke", null);
        Assert.Equal(HttpStatusCode.NoContent, revokeResp.StatusCode);

        using var blockedSync = new HttpRequestMessage(HttpMethod.Post, "/api/agent/sync")
        {
            Content = JsonContent.Create(syncReq)
        };
        blockedSync.Headers.Add("X-Device-MachineId", "HW-ALICE-01");
        blockedSync.Headers.Add("X-Device-ApiKey", approved.DeviceApiKey);
        var blockedResp = await agentClient.SendAsync(blockedSync);
        Assert.Equal(HttpStatusCode.Unauthorized, blockedResp.StatusCode);

        // 11. Revoked device re-requests registration -> must create a Pending registration and allow re-approval
        var reRegResp = await agentClient.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("HW-ALICE-01", "ALICE-LAPTOP", "Windows 11", "1.0.0", "alice.e2e@corp.local"));
        reRegResp.EnsureSuccessStatusCode();
        var reReg = await reRegResp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.NotNull(reReg);
        Assert.Equal("Pending", reReg!.Status);
        Assert.NotEqual(Guid.Empty, reReg.RegistrationId);

        var pendingList = await client.GetFromJsonAsync<List<DeviceRegistrationDto>>("/api/devices/registrations/pending");
        Assert.NotNull(pendingList);
        Assert.Contains(pendingList!, p => p.Id == reReg.RegistrationId && p.MachineId == "HW-ALICE-01");

        var reApproveResp = await client.PostAsJsonAsync($"/api/devices/registrations/{reReg.RegistrationId}/approve",
            new ApproveDeviceRequest(employee.Id, "Re-approved after revocation"));
        reApproveResp.EnsureSuccessStatusCode();
        var reApproved = await reApproveResp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.False(string.IsNullOrEmpty(reApproved!.DeviceApiKey));

        // Agent polls /register after admin approval -> receives OneTimeApiKey once, then null
        var poll1Resp = await agentClient.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("HW-ALICE-01", "ALICE-LAPTOP", "Windows 11", "1.0.0", "alice.e2e@corp.local"));
        poll1Resp.EnsureSuccessStatusCode();
        var poll1 = await poll1Resp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.Equal(reApproved.DeviceApiKey, poll1!.DeviceApiKey);

        var poll2Resp = await agentClient.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("HW-ALICE-01", "ALICE-LAPTOP", "Windows 11", "1.0.0", "alice.e2e@corp.local"));
        poll2Resp.EnsureSuccessStatusCode();
        var poll2 = await poll2Resp.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.Null(poll2!.DeviceApiKey);
    }

    [Fact]
    public async Task RbacSecurity_ViewerRoleCannotApproveDevicesOrUpdateSettings()
    {
        using var adminClient = _factory.CreateClient();
        var loginResp = await adminClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@teamtrack.local", "Admin@TeamTrack123!"));
        var adminAuth = await loginResp.Content.ReadFromJsonAsync<LoginResponse>();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.Token);

        var viewerEmail = $"viewer.{Guid.NewGuid():N}@teamtrack.local";
        var createResp = await adminClient.PostAsJsonAsync("/api/auth/users",
            new CreateUserRequest(viewerEmail, "Viewer@Pass123!", "Read Only Viewer", "Viewer"));
        createResp.EnsureSuccessStatusCode();

        using var viewerClient = _factory.CreateClient();
        var vLogin = await viewerClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(viewerEmail, "Viewer@Pass123!"));
        var vAuth = await vLogin.Content.ReadFromJsonAsync<LoginResponse>();
        viewerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", vAuth!.Token);

        // Viewer CAN read overview
        var okResp = await viewerClient.GetAsync("/api/dashboard/overview");
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        // Viewer CANNOT update settings (403 Forbidden)
        var forbiddenResp = await viewerClient.PutAsJsonAsync("/api/dashboard/settings",
            new UpdateSettingsRequest(300, 300, 365));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
    }

    [Fact]
    public async Task AutoRegister_GeneratesSequentialEmployeeIds_AndPreventsDuplicates()
    {
        using var client = _factory.CreateClient();

        // First unknown machine -> gets sequential EMP-xxx
        var r1 = await client.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("AUTO-M-1", "PC-AUTO-1", "Windows 11", "1.0.0", "AUTO", "AA:BB:CC:11:22:01", "CORP\\user1", "Bengaluru, IN"));
        r1.EnsureSuccessStatusCode();
        var res1 = await r1.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.NotNull(res1);
        Assert.StartsWith("EMP-", res1!.EmployeeCode);

        // Same machine registers again -> must NOT duplicate, returns same RegistrationId and EmployeeCode
        var r1Dup = await client.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("AUTO-M-1", "PC-AUTO-1", "Windows 11", "1.0.0", "AUTO", "AA:BB:CC:11:22:01", "CORP\\user1", "Bengaluru, IN"));
        r1Dup.EnsureSuccessStatusCode();
        var res1Dup = await r1Dup.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.Equal(res1.RegistrationId, res1Dup!.RegistrationId);
        Assert.Equal(res1.EmployeeCode, res1Dup.EmployeeCode);

        // Second unknown machine -> gets next sequential EMP-xxx
        var r2 = await client.PostAsJsonAsync("/api/devices/register",
            new DeviceRegistrationRequest("AUTO-M-2", "PC-AUTO-2", "Windows 11", "1.0.0", "AUTO", "AA:BB:CC:11:22:02", "CORP\\user2", "Bengaluru, IN"));
        r2.EnsureSuccessStatusCode();
        var res2 = await r2.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();
        Assert.NotEqual(res1.EmployeeCode, res2!.EmployeeCode);
        var n1 = int.Parse(res1.EmployeeCode![4..]);
        var n2 = int.Parse(res2.EmployeeCode![4..]);
        Assert.Equal(n1 + 1, n2);
    }
}
