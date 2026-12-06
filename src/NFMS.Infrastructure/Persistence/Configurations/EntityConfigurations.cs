using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NFMS.Domain.Entities;

namespace NFMS.Infrastructure.Persistence.Configurations;

public class CountryConfig : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> b)
    {
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.IsoCode).HasMaxLength(3).IsRequired();
        b.HasIndex(x => x.IsoCode).IsUnique();
    }
}

public class TeamConfig : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> b)
    {
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.HomeVenue).HasMaxLength(150);
        b.Property(x => x.OwnerUserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.Country).WithMany(c => c.Teams)
         .HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.CountryId, x.Status });
        b.HasIndex(x => new { x.CountryId, x.Name }).IsUnique();
    }
}

public class PlayerConfig : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> b)
    {
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Position).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.Team).WithMany(t => t.Players)
         .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.UserId);
        b.HasIndex(x => new { x.TeamId, x.ShirtNumber });
    }
}

public class CoachConfig : IEntityTypeConfiguration<Coach>
{
    public void Configure(EntityTypeBuilder<Coach> b)
    {
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Specialty).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.Team).WithMany(t => t.Coaches)
         .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.UserId);
    }
}

public class MatchDataWorkerConfig : IEntityTypeConfiguration<MatchDataWorker>
{
    public void Configure(EntityTypeBuilder<MatchDataWorker> b)
    {
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        b.HasIndex(x => x.UserId);
    }
}

public class MatchInvitationConfig : IEntityTypeConfiguration<MatchInvitation>
{
    public void Configure(EntityTypeBuilder<MatchInvitation> b)
    {
        b.Property(x => x.Venue).HasMaxLength(150).IsRequired();
        b.Property(x => x.MatchKind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.FromTeam).WithMany()
         .HasForeignKey(x => x.FromTeamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ToTeam).WithMany()
         .HasForeignKey(x => x.ToTeamId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.ToTeamId, x.Status });
        b.HasIndex(x => new { x.FromTeamId, x.Status });
    }
}

public class MatchConfig : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> b)
    {
        b.Property(x => x.Venue).HasMaxLength(150).IsRequired();
        b.Property(x => x.MatchKind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.HomeTeam).WithMany()
         .HasForeignKey(x => x.HomeTeamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AwayTeam).WithMany()
         .HasForeignKey(x => x.AwayTeamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AssignedWorker).WithMany()
         .HasForeignKey(x => x.AssignedWorkerId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.CountryId, x.Status, x.MatchDateUtc });
        b.HasIndex(x => new { x.Status, x.MatchDateUtc });
        b.HasIndex(x => x.AssignedWorkerId);
        b.HasIndex(x => x.InvitationId).IsUnique();
    }
}

public class MatchEventConfig : IEntityTypeConfiguration<MatchEvent>
{
    public void Configure(EntityTypeBuilder<MatchEvent> b)
    {
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.Match).WithMany(m => m.Events)
         .HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => x.MatchId);
    }
}

public class LineupConfig : IEntityTypeConfiguration<Lineup>
{
    public void Configure(EntityTypeBuilder<Lineup> b)
    {
        b.Property(x => x.Formation).HasMaxLength(20);

        b.HasOne(x => x.Match).WithMany(m => m.Lineups)
         .HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.MatchId, x.TeamId }).IsUnique();
    }
}

public class LineupPlayerConfig : IEntityTypeConfiguration<LineupPlayer>
{
    public void Configure(EntityTypeBuilder<LineupPlayer> b)
    {
        b.HasOne(x => x.Lineup).WithMany(l => l.Players)
         .HasForeignKey(x => x.LineupId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.LineupId, x.PlayerId }).IsUnique();
    }
}

public class PlayerReportConfig : IEntityTypeConfiguration<PlayerReport>
{
    public void Configure(EntityTypeBuilder<PlayerReport> b)
    {
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Rating).HasPrecision(3, 1);
        b.Property(x => x.InjuryStatus).HasMaxLength(200);
        b.Property(x => x.Summary).HasMaxLength(2000).IsRequired();

        b.HasOne(x => x.Player).WithMany()
         .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Coach).WithMany()
         .HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.PlayerId, x.CreatedAtUtc });
        b.HasIndex(x => x.CoachId);
    }
}

public class NotificationConfig : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.Property(x => x.SenderUserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
    }
}

public class NotificationRecipientConfig : IEntityTypeConfiguration<NotificationRecipient>
{
    public void Configure(EntityTypeBuilder<NotificationRecipient> b)
    {
        b.Property(x => x.RecipientUserId).HasMaxLength(450).IsRequired();

        b.HasOne(x => x.Notification).WithMany(n => n.Recipients)
         .HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.RecipientUserId, x.IsRead });
    }
}

public class AuditLogConfig : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityId).HasMaxLength(100).IsRequired();

        b.HasIndex(x => x.UserId);
        b.HasIndex(x => new { x.EntityType, x.EntityId });
        b.HasIndex(x => x.CreatedAtUtc);
    }
}

