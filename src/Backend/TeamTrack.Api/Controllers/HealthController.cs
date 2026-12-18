using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Api.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    private readonly TeamTrackDbContext _db;

    public HealthController(TeamTrackDbContext db) => _db = db;

    [HttpGet("/health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var canConnect = await _db.Database.CanConnectAsync(ct);
        return canConnect
            ? Ok(new { status = "Healthy", utcNow = DateTime.UtcNow })
            : StatusCode(503, new { status = "Unhealthy", utcNow = DateTime.UtcNow });
    }
}
