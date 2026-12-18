using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;

namespace TeamTrack.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(TeamTrackDbContext db, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        await SeedRolesAsync(db, ct);
        await SeedSettingsAsync(db, config, ct);
        await SeedAppCategoriesAsync(db, ct);
        await SeedAdminUserAsync(db, config, ct);

        var seedDemo = bool.TryParse(config["SeedDemoData"], out var enabled) && enabled;
        if (seedDemo)
        {
            await SeedDemoDataAsync(db, logger, ct);
        }
    }

    private static async Task SeedRolesAsync(TeamTrackDbContext db, CancellationToken ct)
    {
        var requiredRoles = new[]
        {
            ("SuperAdmin", "Full system administration, settings, and audit access."),
            ("Admin", "Manage employees, devices, categories, and view all reports."),
            ("TeamLead", "View team monitoring, attendance, and analytics."),
            ("Viewer", "Read-only dashboard access.")
        };

        foreach (var (name, desc) in requiredRoles)
        {
            if (!await db.Roles.AnyAsync(r => r.Name == name, ct))
            {
                db.Roles.Add(new Role { Name = name, Description = desc });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedSettingsAsync(TeamTrackDbContext db, IConfiguration config, CancellationToken ct)
    {
        var defaults = new[]
        {
            ("IdleThresholdSeconds", config["Monitoring:IdleThresholdSeconds"] ?? "300", "Inactivity seconds before marking employee as idle."),
            ("HeartbeatTimeoutSeconds", config["Monitoring:HeartbeatTimeoutSeconds"] ?? "300", "Seconds without heartbeat before closing stale session."),
            ("DataRetentionDays", config["Monitoring:DataRetentionDays"] ?? "365", "Number of days to retain raw activity events.")
        };

        foreach (var (key, val, desc) in defaults)
        {
            if (!await db.SystemSettings.AnyAsync(s => s.Key == key, ct))
            {
                db.SystemSettings.Add(new SystemSetting { Key = key, Value = val, Description = desc });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedAppCategoriesAsync(TeamTrackDbContext db, CancellationToken ct)
    {
        var defaults = new (string Proc, string Display, AppCategory Cat)[]
        {
            ("devenv", "Visual Studio", AppCategory.Development),
            ("code", "VS Code", AppCategory.Development),
            ("rider64", "JetBrains Rider", AppCategory.Development),
            ("windowsterminal", "Windows Terminal", AppCategory.Development),
            ("powershell", "PowerShell", AppCategory.Development),
            ("chrome", "Google Chrome", AppCategory.Browser),
            ("msedge", "Microsoft Edge", AppCategory.Browser),
            ("firefox", "Mozilla Firefox", AppCategory.Browser),
            ("ms-teams", "Microsoft Teams", AppCategory.Communication),
            ("teams", "Microsoft Teams", AppCategory.Communication),
            ("slack", "Slack", AppCategory.Communication),
            ("outlook", "Microsoft Outlook", AppCategory.Communication),
            ("excel", "Microsoft Excel", AppCategory.OfficeAndAdmin),
            ("winword", "Microsoft Word", AppCategory.OfficeAndAdmin),
            ("powerpnt", "Microsoft PowerPoint", AppCategory.OfficeAndAdmin),
            ("figma", "Figma", AppCategory.Design)
        };

        foreach (var (proc, display, cat) in defaults)
        {
            if (!await db.ApplicationCategories.AnyAsync(c => c.ProcessName == proc, ct))
            {
                db.ApplicationCategories.Add(new ApplicationCategory
                {
                    ProcessName = proc,
                    DisplayName = display,
                    Category = cat
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedAdminUserAsync(TeamTrackDbContext db, IConfiguration config, CancellationToken ct)
    {
        var adminEmail = (config["SeedAdmin:Email"] ?? "admin@teamtrack.local").Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == adminEmail, ct))
        {
            return;
        }

        var superAdminRole = await db.Roles.FirstAsync(r => r.Name == "SuperAdmin", ct);
        var adminPassword = config["SeedAdmin:Password"] ?? "Admin@TeamTrack123!";

        db.Users.Add(new User
        {
            Email = adminEmail,
            FullName = "System Administrator",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
            RoleId = superAdminRole.Id,
            IsActive = true
        });
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDemoDataAsync(TeamTrackDbContext db, ILogger logger, CancellationToken ct)
    {
        if (await db.Employees.AnyAsync(ct))
        {
            return;
        }

        logger.LogInformation("SEED_DEMO_DATA=true: Seeding realistic development sample data.");

        var engTeam = new Team { Name = "Platform Engineering", Description = "Core backend & desktop systems" };
        var opsTeam = new Team { Name = "Product & Operations", Description = "Analytics, design, and client ops" };
        db.Teams.AddRange(engTeam, opsTeam);
        await db.SaveChangesAsync(ct);

        var employees = new[]
        {
            new Employee { EmployeeCode = "EMP-1001", FullName = "Aarav Sharma", Email = "aarav.sharma@company.local", Department = "Engineering", JobTitle = "Senior .NET Engineer", TeamId = engTeam.Id, Timezone = "Asia/Kolkata" },
            new Employee { EmployeeCode = "EMP-1002", FullName = "Maya Patel", Email = "maya.patel@company.local", Department = "Engineering", JobTitle = "Frontend Architect", TeamId = engTeam.Id, Timezone = "Asia/Kolkata" },
            new Employee { EmployeeCode = "EMP-1003", FullName = "Liam O'Connor", Email = "liam.oconnor@company.local", Department = "Design", JobTitle = "Product Designer", TeamId = opsTeam.Id, Timezone = "Europe/London" },
            new Employee { EmployeeCode = "EMP-1004", FullName = "Sophia Chen", Email = "sophia.chen@company.local", Department = "Operations", JobTitle = "Operations Analyst", TeamId = opsTeam.Id, Timezone = "America/New_York" }
        };
        db.Employees.AddRange(employees);
        await db.SaveChangesAsync(ct);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        for (var i = 0; i < employees.Length; i++)
        {
            var emp = employees[i];
            var status = i switch
            {
                0 => EmployeeLiveStatus.Online,
                1 => EmployeeLiveStatus.Online,
                2 => EmployeeLiveStatus.Idle,
                _ => EmployeeLiveStatus.Offline
            };
            var currentApp = i switch
            {
                0 => "devenv",
                1 => "code",
                2 => "figma",
                _ => null
            };

            var device = new Device
            {
                MachineId = $"DEMO-MACHINE-{1001 + i}",
                DeviceName = $"CORP-WS-{1001 + i}",
                OsVersion = "Windows 11 Enterprise",
                AgentVersion = "1.0.0",
                EmployeeId = emp.Id,
                Status = DeviceStatus.Approved,
                LiveStatus = status,
                CurrentApplication = currentApp,
                CurrentAppStartedAt = currentApp is not null ? now.AddMinutes(-18) : null,
                LastSeenAt = status == EmployeeLiveStatus.Offline ? now.AddHours(-2) : now.AddSeconds(-15),
                ApprovedAt = now.AddDays(-14)
            };
            db.Devices.Add(device);
            await db.SaveChangesAsync(ct);

            for (var dayOffset = 4; dayOffset >= 0; dayOffset--)
            {
                var date = today.AddDays(-dayOffset);
                var loginAt = date.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc).AddMinutes(i * 10);
                var isTodayActive = dayOffset == 0 && status != EmployeeLiveStatus.Offline;
                var logoutAt = isTodayActive ? (DateTime?)null : loginAt.AddHours(8).AddMinutes(15);

                long activeSec = 21600 + i * 900 - dayOffset * 600;
                long idleSec = 1800 + i * 300;
                long lockedSec = 1200;
                long totalSec = activeSec + idleSec + lockedSec;

                db.AttendanceSessions.Add(new AttendanceSession
                {
                    EmployeeId = emp.Id,
                    DeviceId = device.Id,
                    WorkDate = date,
                    FirstLoginAt = loginAt,
                    LastLogoutAt = logoutAt,
                    TotalSessionSeconds = totalSec,
                    TotalActiveSeconds = activeSec,
                    TotalIdleSeconds = idleSec,
                    TotalLockedSeconds = lockedSec,
                    BreakSeconds = lockedSec,
                    Status = isTodayActive ? AttendanceStatus.Active : AttendanceStatus.Completed,
                    LastHeartbeatAt = isTodayActive ? now : logoutAt!.Value
                });

                db.DailyEmployeeSummaries.Add(new DailyEmployeeSummary
                {
                    EmployeeId = emp.Id,
                    WorkDate = date,
                    FirstLoginAt = loginAt,
                    LastLogoutAt = logoutAt,
                    TotalLoggedInSeconds = totalSec,
                    TotalActiveSeconds = activeSec,
                    TotalIdleSeconds = idleSec,
                    TotalLockedSeconds = lockedSec,
                    TopApplication = i < 2 ? "code" : i == 2 ? "figma" : "excel"
                });

                var appSlices = i switch
                {
                    0 => new[] { ("devenv", "devenv.exe", AppCategory.Development, 8100L), ("chrome", "chrome.exe", AppCategory.Browser, 5400L), ("ms-teams", "ms-teams.exe", AppCategory.Communication, 1800L) },
                    1 => new[] { ("code", "Code.exe", AppCategory.Development, 7200L), ("chrome", "chrome.exe", AppCategory.Browser, 4800L), ("slack", "slack.exe", AppCategory.Communication, 2400L) },
                    2 => new[] { ("figma", "Figma.exe", AppCategory.Design, 9000L), ("chrome", "chrome.exe", AppCategory.Browser, 3600L), ("ms-teams", "ms-teams.exe", AppCategory.Communication, 1800L) },
                    _ => new[] { ("excel", "EXCEL.EXE", AppCategory.OfficeAndAdmin, 6300L), ("outlook", "OUTLOOK.EXE", AppCategory.Communication, 3600L), ("chrome", "chrome.exe", AppCategory.Browser, 4200L) }
                };

                foreach (var (proc, exe, cat, sec) in appSlices)
                {
                    db.ActivitySummaries.Add(new ActivitySummary
                    {
                        EmployeeId = emp.Id,
                        WorkDate = date,
                        ProcessName = proc,
                        ExecutableName = exe,
                        Category = cat,
                        TotalFocusedSeconds = sec,
                        SessionCount = 6
                    });
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
