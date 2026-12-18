using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Enums;

namespace TeamTrack.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DevicesController : ControllerBase
{
    private readonly IDeviceService _devices;

    public DevicesController(IDeviceService devices) => _devices = devices;

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<DeviceRegistrationResponse>> Register([FromBody] DeviceRegistrationRequest request, CancellationToken ct)
        => Ok(await _devices.RegisterDeviceAsync(request, ct));

    [HttpPost("uninstall")]
    [AllowAnonymous]
    public async Task<IActionResult> Uninstall(
        [FromHeader(Name = "X-Device-MachineId")] string? machineId,
        [FromHeader(Name = "X-Device-ApiKey")] string? apiKey,
        [FromQuery] string? windowsUsername,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(machineId))
        {
            return BadRequest();
        }
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _devices.NotifyUninstallAsync(machineId, apiKey, windowsUsername, ip, ct);
        return NoContent();
    }

    [HttpGet("registrations/pending")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<IReadOnlyList<DeviceRegistrationDto>>> GetPending(CancellationToken ct)
        => Ok(await _devices.GetPendingRegistrationsAsync(ct));

    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Admin,TeamLead")]
    public async Task<ActionResult<IReadOnlyList<DeviceDto>>> GetDevices([FromQuery] DeviceStatus? status, CancellationToken ct)
        => Ok(await _devices.GetDevicesAsync(status, ct));

    [HttpPost("registrations/{id:guid}/approve")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<DeviceRegistrationResponse>> Approve(Guid id, [FromBody] ApproveDeviceRequest request, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        return Ok(await _devices.ApproveRegistrationAsync(id, request, actorId, actorEmail, ip, ct));
    }

    [HttpPost("registrations/{id:guid}/reject")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Reject(Guid id, [FromQuery] string? notes, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var ok = await _devices.RejectRegistrationAsync(id, notes, actorId, actorEmail, ip, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/revoke")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var ok = await _devices.RevokeDeviceAsync(id, actorId, actorEmail, ip, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/stop")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Stop(Guid id, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var ok = await _devices.StopDeviceAsync(id, actorId, actorEmail, ip, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var ok = await _devices.StartDeviceAsync(id, actorId, actorEmail, ip, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/star")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<object>> ToggleStar(Guid id, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var starred = await _devices.ToggleStarDeviceAsync(id, actorId, actorEmail, ip, ct);
        return starred is null ? NotFound() : Ok(new { isStarred = starred.Value });
    }

    private (Guid ActorId, string ActorEmail, string? Ip) GetActor() => (
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
        User.FindFirstValue(ClaimTypes.Email) ?? "admin",
        HttpContext.Connection.RemoteIpAddress?.ToString());
}
