using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class OrganizationController : ControllerBase
{
    private readonly IOrganizationService _org;

    public OrganizationController(IOrganizationService org) => _org = org;

    [HttpGet("teams")]
    public async Task<ActionResult<IReadOnlyList<TeamDto>>> GetTeams(CancellationToken ct)
        => Ok(await _org.GetTeamsAsync(ct));

    [HttpPost("teams")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<TeamDto>> CreateTeam([FromBody] CreateTeamRequest request, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        return Ok(await _org.CreateTeamAsync(request, actorId, actorEmail, ip, ct));
    }

    [HttpGet("employees")]
    public async Task<ActionResult<IReadOnlyList<EmployeeDto>>> GetEmployees([FromQuery] Guid? teamId, [FromQuery] bool? isActive, CancellationToken ct)
        => Ok(await _org.GetEmployeesAsync(teamId, isActive, ct));

    [HttpPost("employees")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<EmployeeDto>> CreateEmployee([FromBody] CreateEmployeeRequest request, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        return Ok(await _org.CreateEmployeeAsync(request, actorId, actorEmail, ip, ct));
    }

    [HttpPut("employees/{id:guid}")]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<ActionResult<EmployeeDto>> UpdateEmployee(Guid id, [FromBody] UpdateEmployeeRequest request, CancellationToken ct)
    {
        var (actorId, actorEmail, ip) = GetActor();
        var updated = await _org.UpdateEmployeeAsync(id, request, actorId, actorEmail, ip, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    private (Guid ActorId, string ActorEmail, string? Ip) GetActor() => (
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
        User.FindFirstValue(ClaimTypes.Email) ?? "admin",
        HttpContext.Connection.RemoteIpAddress?.ToString());
}
