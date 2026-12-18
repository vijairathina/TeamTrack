using Microsoft.EntityFrameworkCore;
using TeamTrack.Domain.Entities;

namespace TeamTrack.Infrastructure.Persistence;

public sealed class TeamTrackDbContext : DbContext
{
    public TeamTrackDbContext(DbContextOptions<TeamTrackDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceRegistration> DeviceRegistrations => Set<DeviceRegistration>();
    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<LoginLogoutEvent> LoginLogoutEvents => Set<LoginLogoutEvent>();
    public DbSet<ApplicationActivityEvent> ApplicationActivityEvents => Set<ApplicationActivityEvent>();
    public DbSet<ApplicationCategory> ApplicationCategories => Set<ApplicationCategory>();
    public DbSet<ActivitySummary> ActivitySummaries => Set<ActivitySummary>();
    public DbSet<DailyEmployeeSummary> DailyEmployeeSummaries => Set<DailyEmployeeSummary>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("roles");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(64).IsRequired();
            e.Property(x => x.Description).HasMaxLength(256);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
            e.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Team>(e =>
        {
            e.ToTable("teams");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(128).IsRequired();
            e.Property(x => x.Description).HasMaxLength(512);
        });

        modelBuilder.Entity<Employee>(e =>
        {
            e.ToTable("employees");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.EmployeeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Department).HasMaxLength(128);
            e.Property(x => x.JobTitle).HasMaxLength(128);
            e.Property(x => x.Timezone).HasMaxLength(64).HasDefaultValue("UTC");
            e.HasOne(x => x.Team).WithMany(t => t.Employees).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Device>(e =>
        {
            e.ToTable("devices");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.MachineId).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.Status });
            e.Property(x => x.MachineId).HasMaxLength(128).IsRequired();
            e.Property(x => x.DeviceName).HasMaxLength(128).IsRequired();
            e.Property(x => x.OsVersion).HasMaxLength(128);
            e.Property(x => x.AgentVersion).HasMaxLength(32);
            e.Property(x => x.CurrentApplication).HasMaxLength(256);
            e.Property(x => x.ApiKeyHash).HasMaxLength(256);
            e.HasOne(x => x.Employee).WithMany(emp => emp.Devices).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceRegistration>(e =>
        {
            e.ToTable("device_registrations");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.MachineId, x.Status });
            e.Property(x => x.MachineId).HasMaxLength(128).IsRequired();
            e.Property(x => x.DeviceName).HasMaxLength(128).IsRequired();
            e.Property(x => x.RequestedByEmail).HasMaxLength(256).IsRequired();
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AttendanceSession>(e =>
        {
            e.ToTable("attendance_sessions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EmployeeId, x.WorkDate });
            e.HasIndex(x => new { x.Status, x.LastHeartbeatAt });
            e.HasOne(x => x.Employee).WithMany(emp => emp.AttendanceSessions).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LoginLogoutEvent>(e =>
        {
            e.ToTable("login_logout_events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.EventId).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.OccurredAt });
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AttendanceSession).WithMany().HasForeignKey(x => x.AttendanceSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationActivityEvent>(e =>
        {
            e.ToTable("application_activity_events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.EventId).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.StartedAt, x.EndedAt });
            e.HasIndex(x => new { x.DeviceId, x.EndedAt });
            e.Property(x => x.ProcessName).HasMaxLength(256).IsRequired();
            e.Property(x => x.ExecutableName).HasMaxLength(256).IsRequired();
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AttendanceSession).WithMany().HasForeignKey(x => x.AttendanceSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationCategory>(e =>
        {
            e.ToTable("application_categories");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ProcessName).IsUnique();
            e.Property(x => x.ProcessName).HasMaxLength(256).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<ActivitySummary>(e =>
        {
            e.ToTable("activity_summaries");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EmployeeId, x.WorkDate, x.ProcessName }).IsUnique();
            e.Property(x => x.ProcessName).HasMaxLength(256).IsRequired();
            e.Property(x => x.ExecutableName).HasMaxLength(256).IsRequired();
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DailyEmployeeSummary>(e =>
        {
            e.ToTable("daily_employee_summaries");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EmployeeId, x.WorkDate }).IsUnique();
            e.Property(x => x.TopApplication).HasMaxLength(256);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OccurredAt);
            e.Property(x => x.ActorEmail).HasMaxLength(256).IsRequired();
            e.Property(x => x.Action).HasMaxLength(128).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(128).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(64);
        });

        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.ToTable("system_settings");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(128).IsRequired();
            e.Property(x => x.Value).HasMaxLength(512).IsRequired();
            e.Property(x => x.Description).HasMaxLength(512);
        });
    }
}
