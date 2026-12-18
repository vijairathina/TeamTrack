using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Api.Hubs;

[Authorize]
public sealed class MonitoringHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
        await base.OnConnectedAsync();
    }
}

public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<MonitoringHub> _hub;

    public SignalRRealtimeNotifier(IHubContext<MonitoringHub> hub) => _hub = hub;

    public Task BroadcastEmployeeStatusAsync(LiveEmployeeDto liveEmployee, CancellationToken ct = default)
        => _hub.Clients.Group("Admins").SendAsync("EmployeeStatusUpdated", liveEmployee, ct);

    public Task BroadcastOverviewAsync(OverviewStatsDto overview, CancellationToken ct = default)
        => _hub.Clients.Group("Admins").SendAsync("OverviewUpdated", overview, ct);
}
