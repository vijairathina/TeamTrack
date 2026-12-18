namespace TeamTrack.Application.DTOs;

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(
    string Token,
    DateTime ExpiresAt,
    UserProfileDto User);

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string Role);

public sealed record CreateUserRequest(
    string Email,
    string Password,
    string FullName,
    string RoleName);

public sealed record CreateTeamRequest(
    string Name,
    string Description,
    Guid? ManagerEmployeeId);

public sealed record TeamDto(
    Guid Id,
    string Name,
    string Description,
    Guid? ManagerEmployeeId,
    int MemberCount);

public sealed record CreateEmployeeRequest(
    string EmployeeCode,
    string FullName,
    string Email,
    string Department,
    string JobTitle,
    Guid? TeamId,
    string Timezone = "UTC");

public sealed record UpdateEmployeeRequest(
    string FullName,
    string Department,
    string JobTitle,
    Guid? TeamId,
    bool IsActive,
    string Timezone);

public sealed record EmployeeDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string Department,
    string JobTitle,
    Guid? TeamId,
    string? TeamName,
    bool IsActive,
    string Timezone,
    DateTime CreatedAt);
