namespace NFMS.Application.Features.Dashboard;

public record FixtureRow(Guid MatchId, string HomeTeam, string AwayTeam, DateTime MatchDateUtc, string Venue, string Status);
public record PendingTeamRow(Guid TeamId, string Name, string? City, DateTime RegisteredAtUtc);

public record CountryDashboardDto(
    string CountryName,
    int ActiveTeams,
    int PendingTeams,
    int SuspendedTeams,
    int UpcomingMatches,
    int AwaitingDataMatches,
    int CompletedMatches,
    IReadOnlyList<FixtureRow> NextFixtures,
    IReadOnlyList<PendingTeamRow> OldestPending);
