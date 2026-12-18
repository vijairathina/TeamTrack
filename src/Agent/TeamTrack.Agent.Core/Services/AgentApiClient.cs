using System.Net.Http.Json;
using TeamTrack.Agent.Core.Models;

namespace TeamTrack.Agent.Core.Services;

public sealed record RegisterDeviceApiRequest(
    string MachineId,
    string DeviceName,
    string OsVersion,
    string AgentVersion,
    string EmployeeEmail,
    string? MacAddress = null,
    string? WindowsUsername = null,
    string? Location = null);

public sealed record RegisterDeviceApiResponse(
    Guid RegistrationId,
    Guid? DeviceId,
    string Status,
    string? DeviceApiKey,
    Guid? EmployeeId,
    string? EmployeeName,
    int IdleThresholdSeconds,
    int SyncIntervalSeconds,
    string? EmployeeCode = null);

public sealed record HeartbeatApiPayload(
    AgentLiveStatus LiveStatus,
    string? CurrentProcessName,
    DateTime? CurrentAppStartedAtUtc,
    long IdleSecondsCurrent,
    DateTime SentAtUtc,
    string? Location = null);

public sealed record SyncBatchApiRequest(
    string MachineId,
    HeartbeatApiPayload? Heartbeat,
    IReadOnlyList<QueuedLoginEvent> LoginLogoutEvents,
    IReadOnlyList<QueuedAppEvent> ApplicationEvents);

public sealed record SyncBatchApiResponse(
    int AcceptedLoginEvents,
    int DuplicateLoginEvents,
    int AcceptedAppEvents,
    int DuplicateAppEvents,
    int IdleThresholdSeconds,
    DateTime ServerUtcNow);

public sealed class AgentApiClient
{
    private readonly HttpClient _http;

    public AgentApiClient(HttpClient http) => _http = http;

    public async Task<RegisterDeviceApiResponse?> RegisterAsync(
        string backendUrl,
        RegisterDeviceApiRequest request,
        CancellationToken ct = default)
    {
        var url = $"{backendUrl.TrimEnd('/')}/api/devices/register";
        using var resp = await _http.PostAsJsonAsync(url, request, ct);
        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }
        return await resp.Content.ReadFromJsonAsync<RegisterDeviceApiResponse>(cancellationToken: ct);
    }

    public async Task<(SyncBatchApiResponse? Data, bool IsUnauthorized)> SyncAsync(
        string backendUrl,
        string machineId,
        string apiKey,
        SyncBatchApiRequest request,
        CancellationToken ct = default)
    {
        var url = $"{backendUrl.TrimEnd('/')}/api/agent/sync";
        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request)
        };
        msg.Headers.Add("X-Device-MachineId", machineId);
        msg.Headers.Add("X-Device-ApiKey", apiKey);

        using var resp = await _http.SendAsync(msg, ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            return (null, true);
        }
        if (!resp.IsSuccessStatusCode)
        {
            return (null, false);
        }
        var data = await resp.Content.ReadFromJsonAsync<SyncBatchApiResponse>(cancellationToken: ct);
        return (data, false);
    }

    public async Task NotifyUninstallAsync(
        string backendUrl,
        string machineId,
        string? apiKey,
        string windowsUsername,
        CancellationToken ct = default)
    {
        try
        {
            var url = $"{backendUrl.TrimEnd('/')}/api/devices/uninstall?windowsUsername={Uri.EscapeDataString(windowsUsername)}";
            using var msg = new HttpRequestMessage(HttpMethod.Post, url);
            msg.Headers.Add("X-Device-MachineId", machineId);
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                msg.Headers.Add("X-Device-ApiKey", apiKey);
            }
            using var resp = await _http.SendAsync(msg, ct);
        }
        catch
        {
            // Best-effort notification if server is unreachable during uninstall
        }
    }
}
