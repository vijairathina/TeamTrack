using System.Text.Json;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Entities;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

public sealed class AuditService : IAuditService
{
    private readonly TeamTrackDbContext _db;

    public AuditService(TeamTrackDbContext db) => _db = db;

    public async Task LogAsync(
        Guid? actorUserId,
        string actorEmail,
        string action,
        string entityType,
        string entityId,
        object? details,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var log = new AuditLog
        {
            ActorUserId = actorUserId,
            ActorEmail = actorEmail,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        };

        _db.AuditLogs.Add(log);
        await _db.SaveChangesAsync(ct);
    }
}
