using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NFMS.Application.Features.Lineups;
using NFMS.Application.Features.Reports;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Services;
using Xunit;

namespace NFMS.Application.Tests;

public class RuleTests
{
    [Theory]
    [InlineData("4-4-2")] [InlineData("4-3-3")] [InlineData("3-5-2")] [InlineData("4-2-3-1")] [InlineData("5-3-2")]
    public void Every_formation_has_11_players(string f) => Assert.Equal(11, FormationRules.Rows(f).Sum());

    [Fact]
    public void Fitness_coach_may_only_submit_fitness() =>
        Assert.Equal(new[] { ReportType.Fitness }, SpecialtyRules.AllowedTypes(CoachSpecialty.Fitness));

    [Fact]
    public void Medical_coach_cannot_submit_performance() =>
        Assert.DoesNotContain(ReportType.Performance, SpecialtyRules.AllowedTypes(CoachSpecialty.Medical));

    [Fact]
    public void Goalkeeping_coach_sees_only_goalkeepers() =>
        Assert.Equal(PlayerPosition.Goalkeeper, SpecialtyRules.OnlyPosition(CoachSpecialty.Goalkeeping));
}

public class TenantIsolationTests
{
    private static async Task<(string Db, Guid A, Guid B)> SeedTeamsAsync()
    {
        var db = Guid.NewGuid().ToString();
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        using var seed = TestDb.Create(db, new FakeUser());   // anonymous: write guard not applied
        seed.Teams.AddRange(
            new Team { CountryId = a, Name = "A1", OwnerUserId = "x" },
            new Team { CountryId = b, Name = "B1", OwnerUserId = "x" });
        await seed.SaveChangesAsync();
        return (db, a, b);
    }

    [Fact]
    public async Task Admin_sees_only_own_country()
    {
        var (db, a, _) = await SeedTeamsAsync();
        using var ctx = TestDb.Create(db, new FakeUser { IsAuthenticated = true, UserId = "u", CountryId = a });

        Assert.Equal(new[] { "A1" }, await ctx.Teams.Select(t => t.Name).ToListAsync());
        Assert.Equal(2, await ctx.Teams.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task User_without_claim_sees_nothing()
    {
        var (db, _, _) = await SeedTeamsAsync();
        using var ctx = TestDb.Create(db, new FakeUser());
        Assert.Empty(await ctx.Teams.ToListAsync());
    }

    [Fact]
    public async Task Cross_country_write_is_blocked()
    {
        var (db, a, b) = await SeedTeamsAsync();
        using var ctx = TestDb.Create(db, new FakeUser { IsAuthenticated = true, UserId = "u", CountryId = a });
        ctx.Teams.Add(new Team { CountryId = b, Name = "Sneaky", OwnerUserId = "x" });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Player_sees_only_own_team()
    {
        var db = Guid.NewGuid().ToString();
        var t1 = Guid.NewGuid(); var t2 = Guid.NewGuid();
        using (var seed = TestDb.Create(db, new FakeUser()))
        {
            seed.Players.AddRange(
                new Player { TeamId = t1, UserId = "p1", FullName = "One", ShirtNumber = 1 },
                new Player { TeamId = t2, UserId = "p2", FullName = "Two", ShirtNumber = 2 });
            await seed.SaveChangesAsync();
        }
        using var ctx = TestDb.Create(db, new FakeUser { IsAuthenticated = true, UserId = "p1", TeamId = t1 });
        Assert.Equal(new[] { "One" }, await ctx.Players.Select(p => p.FullName).ToListAsync());
    }
}

public class LifecycleTests
{
    [Fact]
    public async Task Matches_advance_by_time_only()
    {
        var db = Guid.NewGuid().ToString();
        var now = DateTime.UtcNow;
        Match M(double minutesAgo) => new()
        {
            CountryId = Guid.NewGuid(), HomeTeamId = Guid.NewGuid(), AwayTeamId = Guid.NewGuid(),
            MatchDateUtc = now.AddMinutes(-minutesAgo), DurationMinutes = 90, Venue = "V",
            Status = MatchStatus.Scheduled
        };
        var future = M(-30); var live = M(10); var over = M(100);

        using (var seed = TestDb.Create(db, new FakeUser()))
        {
            seed.Matches.AddRange(future, live, over);
            await seed.SaveChangesAsync();
        }

        using var ctx = TestDb.Create(db, new FakeUser());
        var svc = new MatchLifecycleService(ctx, new FakeAudit(), new FakeNotify(),
            NullLogger<MatchLifecycleService>.Instance);

        Assert.Equal(2, await svc.AdvanceAsync());

        Assert.Equal(MatchStatus.Scheduled, (await ctx.Matches.IgnoreQueryFilters().FirstAsync(m => m.Id == future.Id)).Status);
        Assert.Equal(MatchStatus.Ongoing, (await ctx.Matches.IgnoreQueryFilters().FirstAsync(m => m.Id == live.Id)).Status);
        Assert.Equal(MatchStatus.PendingData, (await ctx.Matches.IgnoreQueryFilters().FirstAsync(m => m.Id == over.Id)).Status);
    }
}
