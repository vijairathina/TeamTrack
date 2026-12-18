using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Api.Controllers;

[ApiController]
[Route("api/agent")]
[AllowAnonymous]
public sealed class IngestionController : ControllerBase
{
    private readonly IDeviceService _devices;
    private readonly IActivityIngestionService _ingestion;

    public IngestionController(IDeviceService devices, IActivityIngestionService ingestion)
    {
        _devices = devices;
        _ingestion = ingestion;
    }

    [HttpPost("sync")]
    public async Task<ActionResult<SyncBatchResponse>> Sync(
        [FromHeader(Name = "X-Device-MachineId")] string? machineId,
        [FromHeader(Name = "X-Device-ApiKey")] string? apiKey,
        [FromBody] SyncBatchRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(machineId) || string.IsNullOrWhiteSpace(apiKey))
        {
            return Unauthorized(new { error = "Missing device credentials." });
        }

        var validated = await _devices.ValidateDeviceApiKeyAsync(machineId, apiKey, ct);
        if (validated is null)
        {
            return Unauthorized(new { error = "Device is not authorized or has been revoked." });
        }

        var response = await _ingestion.IngestBatchAsync(validated.Value.DeviceId, validated.Value.EmployeeId, request, ct);
        return Ok(response);
    }
}
