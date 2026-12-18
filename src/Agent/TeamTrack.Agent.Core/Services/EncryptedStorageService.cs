using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TeamTrack.Agent.Core.Models;

namespace TeamTrack.Agent.Core.Services;

/// <summary>
/// Persists queued activity events and device credentials encrypted at rest using Windows DPAPI.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EncryptedStorageService
{
    private readonly string _baseDir;
    private readonly string _queuePath;
    private readonly string _configPath;
    private readonly object _lock = new();
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("TeamTrack.Agent.DPAPI.v1");

    public EncryptedStorageService(string? baseDir = null)
    {
        _baseDir = baseDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TeamTrack");
        Directory.CreateDirectory(_baseDir);
        _queuePath = Path.Combine(_baseDir, "queue.dat");
        _configPath = Path.Combine(_baseDir, "device.dat");
    }

    public AgentConfig LoadConfig()
    {
        lock (_lock)
        {
            if (!File.Exists(_configPath))
            {
                return new AgentConfig { MachineId = GetOrGenerateMachineId() };
            }

            try
            {
                var protectedBytes = File.ReadAllBytes(_configPath);
                var plainBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                var cfg = JsonSerializer.Deserialize<AgentConfig>(plainBytes) ?? new AgentConfig();
                if (string.IsNullOrWhiteSpace(cfg.MachineId))
                {
                    cfg.MachineId = GetOrGenerateMachineId();
                }
                return cfg;
            }
            catch
            {
                return new AgentConfig { MachineId = GetOrGenerateMachineId() };
            }
        }
    }

    public void SaveConfig(AgentConfig config)
    {
        lock (_lock)
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(config);
            var protectedBytes = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_configPath, protectedBytes);
        }
    }

    public AgentQueueData LoadQueue()
    {
        lock (_lock)
        {
            if (!File.Exists(_queuePath))
            {
                return new AgentQueueData();
            }

            try
            {
                var protectedBytes = File.ReadAllBytes(_queuePath);
                var plainBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                var queue = JsonSerializer.Deserialize<AgentQueueData>(plainBytes) ?? new AgentQueueData();
                PruneExpiredEvents(queue, DateTime.UtcNow);
                return queue;
            }
            catch
            {
                return new AgentQueueData();
            }
        }
    }

    public void SaveQueue(AgentQueueData queue)
    {
        lock (_lock)
        {
            PruneExpiredEvents(queue, DateTime.UtcNow);
            var json = JsonSerializer.SerializeToUtf8Bytes(queue);
            var protectedBytes = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_queuePath, protectedBytes);
        }
    }

    /// <summary>
    /// Retains up to 30 days (1 month) of queued offline events when the server is unreachable.
    /// </summary>
    public static void PruneExpiredEvents(AgentQueueData queue, DateTime utcNow, int retentionDays = 30)
    {
        var cutoff = utcNow.AddDays(-retentionDays);
        queue.LoginEvents.RemoveAll(e => e.OccurredAtUtc < cutoff);
        queue.AppEvents.RemoveAll(e => e.EndedAtUtc < cutoff);
    }

    private static string GetOrGenerateMachineId()
    {
        var raw = $"{Environment.MachineName}|{Environment.UserDomainName}|{Environment.ProcessorCount}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..24];
    }
}
