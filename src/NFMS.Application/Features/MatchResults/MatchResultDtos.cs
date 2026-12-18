using NFMS.Domain.Enums;

namespace NFMS.Application.Features.MatchResults;

public enum LineupRole { None, Starter, Bench }

public record AssignedMatchRow(Guid Id, string Home, string Away, DateTime MatchDateUtc, string Venue, MatchStatus Status);

public record EntryPlayer(Guid Id, Guid TeamId, string Name, int Shirt, bool Active, LineupRole Role);

public record EntryMatch(
    Guid MatchId, Guid HomeTeamId, string Home, Guid AwayTeamId, string Away,
    DateTime MatchDateUtc, string Venue, MatchStatus Status,
    IReadOnlyList<EntryPlayer> Players,
    IReadOnlyList<Guid> LineupTeamIds);

public record MatchEventInput(MatchEventType Type, Guid TeamId, int Minute, Guid PlayerId, Guid? RelatedPlayerId);

public record SubmitMatchResultRequest(
    Guid MatchId, int HomeScore, int AwayScore, IReadOnlyList<MatchEventInput> Events);

public record ResultOutcome(bool Succeeded, string? Error)
{
    public static ResultOutcome Ok() => new(true, null);
    public static ResultOutcome Fail(string error) => new(false, error);
}
