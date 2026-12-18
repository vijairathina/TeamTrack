using System.Net.Http.Json;
using System.Net.NetworkInformation;

namespace TeamTrack.Agent.Core.Services;

public static class DeviceEnvironmentProbe
{
    private static string? _cachedLocation;
    private static DateTime _locationCachedAtUtc = DateTime.MinValue;

    public static string GetWindowsUsername()
        => $"{Environment.UserDomainName}\\{Environment.UserName}";

    public static string GetPrimaryMacAddress()
    {
        try
        {
            var nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                            && n.OperationalStatus == OperationalStatus.Up)
                .OrderByDescending(n => n.Speed)
                .FirstOrDefault()
                ?? NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                         && n.GetPhysicalAddress().GetAddressBytes().Length == 6);

            if (nic is null)
            {
                return "Unavailable";
            }

            var bytes = nic.GetPhysicalAddress().GetAddressBytes();
            return bytes.Length == 0
                ? "Unavailable"
                : string.Join(":", bytes.Select(b => b.ToString("X2")));
        }
        catch
        {
            return "Unavailable";
        }
    }

    private sealed record IpApiResponse(string? City, string? RegionName, string? CountryCode);

    public static async Task<string> GetApproximateLocationAsync(HttpClient http, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_cachedLocation) && (DateTime.UtcNow - _locationCachedAtUtc).TotalMinutes < 30)
        {
            return _cachedLocation;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            var resp = await http.GetFromJsonAsync<IpApiResponse>("http://ip-api.com/json/?fields=city,regionName,countryCode", cts.Token);
            if (resp is not null && !string.IsNullOrWhiteSpace(resp.City))
            {
                _cachedLocation = string.IsNullOrWhiteSpace(resp.CountryCode)
                    ? resp.City
                    : $"{resp.City}, {resp.CountryCode}";
                _locationCachedAtUtc = DateTime.UtcNow;
                return _cachedLocation;
            }
        }
        catch
        {
            // Offline or blocked; fall back gracefully
        }

        return _cachedLocation ?? "Local Network";
    }
}
