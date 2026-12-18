using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Domain.Entities;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

public sealed class OrganizationService : IOrganizationService
{
    private readonly TeamTrackDbContext _db;
    private readonly IAuditService _audit;

    public OrganizationService(TeamTrackDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<TeamDto>> GetTeamsAsync(CancellationToken ct = default)
    {
        return await _db.Teams
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TeamDto(
                t.Id,
                t.Name,
                t.Description,
                t.ManagerEmployeeId,
                t.Employees.Count))
            .ToListAsync(ct);
    }

    public async Task<TeamDto> CreateTeamAsync(
        CreateTeamRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        if (await _db.Teams.AnyAsync(t => t.Name.ToLower() == name.ToLower(), ct))
        {
            throw new InvalidOperationException($"Team '{name}' already exists.");
        }

        var team = new Team
        {
            Name = name,
            Description = request.Description.Trim(),
            ManagerEmployeeId = request.ManagerEmployeeId
        };

        _db.Teams.Add(team);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "CreateTeam", "Team", team.Id.ToString(),
            new { team.Name }, ipAddress, ct);

        return new TeamDto(team.Id, team.Name, team.Description, team.ManagerEmployeeId, 0);
    }

    public async Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(Guid? teamId, bool? isActive, CancellationToken ct = default)
    {
        var query = _db.Employees.Include(e => e.Team).AsNoTracking().AsQueryable();

        if (teamId.HasValue)
        {
            query = query.Where(e => e.TeamId == teamId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(e => e.IsActive == isActive.Value);
        }

        return await query
            .OrderBy(e => e.FullName)
            .Select(e => new EmployeeDto(
                e.Id,
                e.EmployeeCode,
                e.FullName,
                e.Email,
                e.Department,
                e.JobTitle,
                e.TeamId,
                e.Team != null ? e.Team.Name : null,
                e.IsActive,
                e.Timezone,
                e.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<EmployeeDto> CreateEmployeeAsync(
        CreateEmployeeRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var code = request.EmployeeCode.Trim().ToUpperInvariant();

        if (await _db.Employees.AnyAsync(e => e.Email.ToLower() == email || e.EmployeeCode == code, ct))
        {
            throw new InvalidOperationException("An employee with this email or employee code already exists.");
        }

        var employee = new Employee
        {
            EmployeeCode = code,
            FullName = request.FullName.Trim(),
            Email = email,
            Department = request.Department.Trim(),
            JobTitle = request.JobTitle.Trim(),
            TeamId = request.TeamId,
            Timezone = string.IsNullOrWhiteSpace(request.Timezone) ? "UTC" : request.Timezone.Trim(),
            IsActive = true
        };

        _db.Employees.Add(employee);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actorUserId, actorEmail, "CreateEmployee", "Employee", employee.Id.ToString(),
            new { employee.EmployeeCode, employee.Email }, ipAddress, ct);

        var teamName = employee.TeamId.HasValue
            ? await _db.Teams.Where(t => t.Id == employee.TeamId.Value).Select(t => t.Name).FirstOrDefaultAsync(ct)
            : null;

        return new EmployeeDto(
            employee.Id,
            employee.EmployeeCode,
            employee.FullName,
            employee.Email,
            employee.Department,
            employee.JobTitle,
            employee.TeamId,
            teamName,
            employee.IsActive,
            employee.Timezone,
            employee.CreatedAt);
    }

    public async Task<EmployeeDto?> UpdateEmployeeAsync(
        Guid id,
        UpdateEmployeeRequest request,
        Guid actorUserId,
        string actorEmail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (employee is null)
        {
            return null;
        }

        employee.FullName = request.FullName.Trim();
        employee.Department = request.Department.Trim();
        employee.JobTitle = request.JobTitle.Trim();
        employee.TeamId = request.TeamId;
        employee.IsActive = request.IsActive;
        employee.Timezone = string.IsNullOrWhiteSpace(request.Timezone) ? "UTC" : request.Timezone.Trim();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, actorEmail, "UpdateEmployee", "Employee", employee.Id.ToString(),
            new { employee.FullName, employee.IsActive, employee.TeamId }, ipAddress, ct);

        var teamName = employee.TeamId.HasValue
            ? await _db.Teams.Where(t => t.Id == employee.TeamId.Value).Select(t => t.Name).FirstOrDefaultAsync(ct)
            : null;

        return new EmployeeDto(
            employee.Id,
            employee.EmployeeCode,
            employee.FullName,
            employee.Email,
            employee.Department,
            employee.JobTitle,
            employee.TeamId,
            teamName,
            employee.IsActive,
            employee.Timezone,
            employee.CreatedAt);
    }
}
