namespace NFMS.Application.Features.Public;

public record PublicMatchRow(Guid Id, string Home, string Away, int? HomeScore, int? AwayScore,
    DateTime MatchDateUtc, string Venue, string Kind, bool HomeLineupPublished, bool AwayLineupPublished);
public record PublicPage<T>(int Total, int PageNo, int Pages, List<T> Rows);
public record PublicFilter(Guid? CountryId, Guid? TeamId, DateTime? FromUtc, DateTime? ToUtc, int PageNo);
public record PublicOption(Guid Id, string Name);
public record PublicFilterOptions(List<PublicOption> Countries, List<PublicOption> Teams);
public record PublicLineupPlayer(int Shirt, string Name, string Position, bool IsStarter, int? Slot);
public record PublicLineup(string Team, string? Formation, List<PublicLineupPlayer> Players);
public record PublicEvent(string Type, int Minute, string Team, string Player, string? Related);
public record PublicMatchDetail(Guid Id, string Home, string Away, int? HomeScore, int? AwayScore,
    DateTime MatchDateUtc, string Venue, string Kind, string Status, List<PublicEvent> Events, List<PublicLineup> Lineups);
