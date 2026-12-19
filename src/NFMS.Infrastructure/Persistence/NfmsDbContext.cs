using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Infrastructure.Identity;

namespace NFMS.Infrastructure.Persistence;

public class NfmsDbContext : IdentityDbContext<ApplicationUser>
{
    private readonly ICurrentUser _currentUser;

    public NfmsDbContext(DbContextOptions<NfmsDbContext> options, ICurrentUser currentUser)
        : base(options)
    {
        _currentUser = currentUser;
    }

    // Read by the query filters. Guid.Empty matches no rows, so a missing claim sees nothing.
    private Guid FilterCountryId => _currentUser.CountryId ?? Guid.Empty;
    private Guid FilterTeamId => _currentUser.TeamId ?? Guid.Empty;

    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Coach> Coaches => Set<Coach>();
    public DbSet<MatchDataWorker> MatchDataWorkers => Set<MatchDataWorker>();
    public DbSet<MatchInvitation> MatchInvitations => Set<MatchInvitation>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<MatchEvent> MatchEvents => Set<MatchEvent>();
    public DbSet<Lineup> Lineups => Set<Lineup>();
    public DbSet<LineupPlayer> LineupPlayers => Set<LineupPlayer>();
    public DbSet<PlayerReport> PlayerReports => Set<PlayerReport>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationRecipient> NotificationRecipients => Set<NotificationRecipient>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NfmsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            var clr = entityType.ClrType;
            if (typeof(ICountryScoped).IsAssignableFrom(clr))
                InvokeGeneric(nameof(SetCountryFilter), clr, modelBuilder);
            else if (typeof(ITeamScoped).IsAssignableFrom(clr))
                InvokeGeneric(nameof(SetTeamFilter), clr, modelBuilder);
        }
    }

    private void InvokeGeneric(string method, Type entityClrType, ModelBuilder modelBuilder) =>
        typeof(NfmsDbContext)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(entityClrType)
            .Invoke(this, new object[] { modelBuilder });

    private void SetCountryFilter<T>(ModelBuilder modelBuilder) where T : class, ICountryScoped =>
        modelBuilder.Entity<T>().HasQueryFilter(e => e.CountryId == FilterCountryId);

    private void SetTeamFilter<T>(ModelBuilder modelBuilder) where T : class, ITeamScoped =>
        modelBuilder.Entity<T>().HasQueryFilter(e => e.TeamId == FilterTeamId);

    // Write guard: a signed-in user cannot add, change or delete rows outside their own scope.
    // Background jobs and the seeder run without a signed-in user, so they are not blocked.
    private void EnforceTenantWrites()
    {
        if (!_currentUser.IsAuthenticated) return;

        if (_currentUser.UserId is not null && ChangeTracker.Entries().Any(e =>
                e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && e.Entity is not AuditLog))
            WriteThrottle.Hit(_currentUser.UserId);

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (entry.Entity is ICountryScoped c && c.CountryId != FilterCountryId)
                throw new UnauthorizedAccessException(
                    $"Blocked: cross-country write on {entry.Metadata.ClrType.Name}.");

            if (entry.Entity is ITeamScoped t && t.TeamId != FilterTeamId)
                throw new UnauthorizedAccessException(
                    $"Blocked: cross-team write on {entry.Metadata.ClrType.Name}.");
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceTenantWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}


