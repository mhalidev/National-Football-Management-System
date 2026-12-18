using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Public;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

// Public, anonymous reads. Tenant filters are bypassed on purpose, and only
// Completed matches and future Scheduled fixtures are ever exposed. Ongoing is never shown.
public class PublicService : IPublicService
{
    private const int PageSize = 12;
    private readonly NfmsDbContext _db;
    private readonly PublicCache _cache;

    public PublicService(NfmsDbContext db, PublicCache cache) { _db = db; _cache = cache; }

    private IQueryable<Domain.Entities.Match> Filtered(PublicFilter f, IQueryable<Domain.Entities.Match> q)
    {
        if (f.CountryId is not null) q = q.Where(m => m.CountryId == f.CountryId);
        if (f.TeamId is not null) q = q.Where(m => m.HomeTeamId == f.TeamId || m.AwayTeamId == f.TeamId);
        if (f.FromUtc is not null) q = q.Where(m => m.MatchDateUtc >= f.FromUtc);
        if (f.ToUtc is not null) q = q.Where(m => m.MatchDateUtc < f.ToUtc);
        return q;
    }

    private async Task<PublicPage<PublicMatchRow>> PageAsync(
        IQueryable<Domain.Entities.Match> q, PublicFilter f, bool newestFirst, CancellationToken ct)
    {
        var total = await q.CountAsync(ct);
        var pages = Math.Max(1, (total + PageSize - 1) / PageSize);
        var page = Math.Clamp(f.PageNo, 1, pages);

        var ordered = newestFirst ? q.OrderByDescending(m => m.MatchDateUtc) : q.OrderBy(m => m.MatchDateUtc);
        var rows = await ordered.Skip((page - 1) * PageSize).Take(PageSize)
            .Select(m => new
            {
                m.Id, Home = m.HomeTeam.Name, Away = m.AwayTeam.Name, m.HomeScore, m.AwayScore,
                m.MatchDateUtc, m.Venue, m.MatchKind,
                HomeLineup = _db.Lineups.IgnoreQueryFilters().Any(l => l.MatchId == m.Id && l.TeamId == m.HomeTeamId && l.IsLocked),
                AwayLineup = _db.Lineups.IgnoreQueryFilters().Any(l => l.MatchId == m.Id && l.TeamId == m.AwayTeamId && l.IsLocked)
            })
            .ToListAsync(ct);

        return new PublicPage<PublicMatchRow>(total, page, pages,
            rows.Select(r => new PublicMatchRow(r.Id, r.Home, r.Away, r.HomeScore, r.AwayScore,
                r.MatchDateUtc, r.Venue, r.MatchKind.ToString(), r.HomeLineup, r.AwayLineup)).ToList());
    }

    public Task<PublicPage<PublicMatchRow>> GetResultsAsync(PublicFilter f, CancellationToken ct = default) =>
        _cache.GetOrCreateAsync($"results:{f.CountryId}:{f.TeamId}:{f.FromUtc:O}:{f.ToUtc:O}:{f.PageNo}",
            () => PageAsync(Filtered(f, _db.Matches.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.Status == MatchStatus.Completed)), f, true, ct),
            TimeSpan.FromMinutes(5));

    public Task<PublicPage<PublicMatchRow>> GetFixturesAsync(PublicFilter f, CancellationToken ct = default) =>
        _cache.GetOrCreateAsync($"fixtures:{f.CountryId}:{f.TeamId}:{f.FromUtc:O}:{f.ToUtc:O}:{f.PageNo}",
            () =>
            {
                var now = DateTime.UtcNow;
                return PageAsync(Filtered(f, _db.Matches.IgnoreQueryFilters().AsNoTracking()
                    .Where(m => m.Status == MatchStatus.Scheduled && m.MatchDateUtc > now)), f, false, ct);
            },
            TimeSpan.FromMinutes(1));

    public Task<PublicFilterOptions> GetOptionsAsync(CancellationToken ct = default) =>
        _cache.GetOrCreateAsync("options", async () =>
        {
            var countries = await _db.Countries.AsNoTracking().OrderBy(c => c.Name)
                .Select(c => new PublicOption(c.Id, c.Name)).ToListAsync(ct);
            var teams = await _db.Teams.IgnoreQueryFilters().AsNoTracking()
                .Where(t => t.Status == TeamStatus.Active).OrderBy(t => t.Name)
                .Select(t => new PublicOption(t.Id, t.Name)).ToListAsync(ct);
            return new PublicFilterOptions(countries, teams);
        }, TimeSpan.FromMinutes(10));

    public Task<PublicMatchDetail?> GetMatchAsync(Guid id, CancellationToken ct = default) =>
        _cache.GetOrCreateAsync<PublicMatchDetail?>($"match:{id}", async () =>
        {
            var m = await _db.Matches.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == id)
                .Select(x => new
                {
                    x.Id, x.HomeTeamId, Home = x.HomeTeam.Name, x.AwayTeamId, Away = x.AwayTeam.Name,
                    x.HomeScore, x.AwayScore, x.MatchDateUtc, x.Venue, x.MatchKind, x.Status
                }).FirstOrDefaultAsync(ct);
            if (m is null) return null;

            var completed = m.Status == MatchStatus.Completed;
            var upcoming = m.Status == MatchStatus.Scheduled && m.MatchDateUtc > DateTime.UtcNow;
            if (!completed && !upcoming) return null;   // Ongoing, PendingData, Cancelled: never public

            var lineups = await _db.Lineups.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.MatchId == id && l.IsLocked)
                .Select(l => new { l.TeamId, l.Formation,
                    Players = l.Players.Select(p => new { p.PlayerId, p.IsStarter, p.PitchSlot }).ToList() })
                .ToListAsync(ct);

            var events = completed
                ? await _db.MatchEvents.AsNoTracking().Where(e => e.MatchId == id).OrderBy(e => e.Minute).ToListAsync(ct)
                : new List<Domain.Entities.MatchEvent>();

            var ids = lineups.SelectMany(l => l.Players.Select(p => p.PlayerId))
                .Concat(events.Select(e => e.PlayerId))
                .Concat(events.Where(e => e.RelatedPlayerId != null).Select(e => e.RelatedPlayerId!.Value))
                .Distinct().ToList();

            var players = await _db.Players.IgnoreQueryFilters().AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.FullName, p.ShirtNumber, p.Position }).ToDictionaryAsync(p => p.Id, ct);

            string TeamName(Guid t) => t == m.HomeTeamId ? m.Home : m.Away;
            string PlayerName(Guid p) => players.TryGetValue(p, out var x) ? x.FullName : "Unknown";

            return new PublicMatchDetail(m.Id, m.Home, m.Away, m.HomeScore, m.AwayScore, m.MatchDateUtc, m.Venue,
                m.MatchKind.ToString(), m.Status.ToString(),
                events.Select(e => new PublicEvent(e.Type.ToString(), e.Minute, TeamName(e.TeamId),
                    PlayerName(e.PlayerId), e.RelatedPlayerId is null ? null : PlayerName(e.RelatedPlayerId.Value))).ToList(),
                lineups.Select(l => new PublicLineup(TeamName(l.TeamId), l.Formation,
                    l.Players.Where(p => players.ContainsKey(p.PlayerId))
                        .Select(p => new PublicLineupPlayer(players[p.PlayerId].ShirtNumber, players[p.PlayerId].FullName,
                            players[p.PlayerId].Position.ToString(), p.IsStarter, p.PitchSlot))
                        .OrderByDescending(p => p.IsStarter).ThenBy(p => p.Slot ?? 99).ToList())).ToList());
        }, TimeSpan.FromMinutes(5));
}
