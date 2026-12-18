using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TeamTrack.Application.Interfaces;
using TeamTrack.Infrastructure.Persistence;
using TeamTrack.Infrastructure.Services;

namespace TeamTrack.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTeamTrackInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connStr = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<TeamTrackDbContext>(options =>
        {
            if (string.Equals(connStr, "InMemory", StringComparison.OrdinalIgnoreCase))
            {
                options.UseInMemoryDatabase("TeamTrackLocalDev");
            }
            else
            {
                options.UseNpgsql(connStr, npgsql =>
                    npgsql.MigrationsAssembly(typeof(TeamTrackDbContext).Assembly.FullName));
            }
        });

        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<IActivityIngestionService, ActivityIngestionService>();
        services.AddScoped<IDashboardQueryService, DashboardQueryService>();
        services.AddScoped<IReportExportService, ReportExportService>();

        services.AddHostedService<SessionTimeoutAndRetentionWorker>();

        return services;
    }
}
