using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.MatchResults;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class MatchResultService : IMatchResultService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public MatchResultService(NfmsDbContext db, ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private async Task<MatchDataWorker?> GetWorkerAsync(CancellationToken ct)
    {
        if (_user.UserId is null || _user.CountryId is null) return null;
        return await _db.MatchDataWorkers.AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == _user.UserId && w.IsActive, ct);
    }

    // PlayerId -> starter or bench, from the LOCKED lineups of this match.
    private async Task<(Dictionary<Guid, LineupRole> Roles, HashSet<Guid> TeamsWithLineup)>
        LoadLineupsAsync(Guid matchId, CancellationToken ct)
    {
        // The worker has no TeamId claim, so the team filter is bypassed for this one match.
        var lineups = await _db.Lineups.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.MatchId == matchId && l.IsLocked)
            .Select(l => new
            {
                l.TeamId,
                Members = l.Players.Select(x => new { x.PlayerId, x.IsStarter }).ToList()
            })
            .ToListAsync(ct);

        var roles = new Dictionary<Guid, LineupRole>();
        foreach (var l in lineups)
            foreach (var x in l.Members)
                roles[x.PlayerId] = x.IsStarter ? LineupRole.Starter : LineupRole.Bench;

        return (roles, lineups.Select(l => l.TeamId).ToHashSet());
    }

    public async Task<IReadOnlyList<AssignedMatchRow>> ListAssignedAsync(CancellationToken ct = default)
    {
        var worker = await GetWorkerAsync(ct);
        if (worker is null) return Array.Empty<AssignedMatchRow>();

        return await _db.Matches.AsNoTracking()
            .Where(m => m.AssignedWorkerId == worker.Id)
            .OrderByDescending(m => m.MatchDateUtc)
            .Select(m => new AssignedMatchRow(
                m.Id, m.HomeTeam.Name, m.AwayTeam.Name, m.MatchDateUtc, m.Venue, m.Status))
            .ToListAsync(ct);
    }

    public async Task<EntryMatch?> GetEntryAsync(Guid matchId, CancellationToken ct = default)
    {
        var worker = await GetWorkerAsync(ct);
        if (worker is null) return null;

        var m = await _db.Matches.AsNoTracking()
            .Where(x => x.Id == matchId && x.AssignedWorkerId == worker.Id)
            .Select(x => new
            {
                x.Id, x.HomeTeamId, Home = x.HomeTeam.Name, x.AwayTeamId, Away = x.AwayTeam.Name,
                x.MatchDateUtc, x.Venue, x.Status
            })
            .FirstOrDefaultAsync(ct);
        if (m is null) return null;

        var rows = await _db.Players.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.TeamId == m.HomeTeamId || p.TeamId == m.AwayTeamId)
            .OrderByDescending(p => p.IsActive).ThenBy(p => p.ShirtNumber)
            .Select(p => new { p.Id, p.TeamId, p.FullName, p.ShirtNumber, p.IsActive })
            .ToListAsync(ct);

        var (roles, teamsWithLineup) = await LoadLineupsAsync(m.Id, ct);

        var players = rows.Select(p => new EntryPlayer(
            p.Id, p.TeamId, p.FullName, p.ShirtNumber, p.IsActive,
            roles.TryGetValue(p.Id, out var role) ? role : LineupRole.None)).ToList();

        return new EntryMatch(m.Id, m.HomeTeamId, m.Home, m.AwayTeamId, m.Away,
            m.MatchDateUtc, m.Venue, m.Status, players, teamsWithLineup.ToList());
    }

    public async Task<ResultOutcome> SubmitAsync(SubmitMatchResultRequest r, CancellationToken ct = default)
    {
        var worker = await GetWorkerAsync(ct);
        if (worker is null) return ResultOutcome.Fail("You are not an active Match Data Worker.");

        var match = await _db.Matches.FirstOrDefaultAsync(
            m => m.Id == r.MatchId && m.AssignedWorkerId == worker.Id, ct);
        if (match is null) return ResultOutcome.Fail("This match is not assigned to you.");
        if (match.Status != MatchStatus.PendingData)
            return ResultOutcome.Fail($"This match is {match.Status}. Results can only be entered while it is PendingData.");

        if (r.HomeScore is < 0 or > 30 || r.AwayScore is < 0 or > 30)
            return ResultOutcome.Fail("Scores must be between 0 and 30.");

        var events = r.Events ?? Array.Empty<MatchEventInput>();
        if (events.Count > 60) return ResultOutcome.Fail("Too many events (60 maximum).");

        var teamPlayers = await _db.Players.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.TeamId == match.HomeTeamId || p.TeamId == match.AwayTeamId)
            .Select(p => new { p.Id, p.TeamId })
            .ToListAsync(ct);
        var teamOf = teamPlayers.ToDictionary(p => p.Id, p => p.TeamId);

        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            var n = $"Event {i + 1}: ";

            if (!Enum.IsDefined(e.Type)) return ResultOutcome.Fail(n + "unknown event type.");
            if (e.TeamId != match.HomeTeamId && e.TeamId != match.AwayTeamId)
                return ResultOutcome.Fail(n + "the team is not part of this match.");
            if (e.Minute is < 1 or > 130) return ResultOutcome.Fail(n + "minute must be between 1 and 130.");
            if (!teamOf.TryGetValue(e.PlayerId, out var team) || team != e.TeamId)
                return ResultOutcome.Fail(n + "choose a player from the selected team.");

            var related = e.RelatedPlayerId;
            switch (e.Type)
            {
                case MatchEventType.Goal:
                    if (related is not null &&
                        (!teamOf.TryGetValue(related.Value, out var at) || at != e.TeamId || related == e.PlayerId))
                        return ResultOutcome.Fail(n + "the assist must be a different player from the same team.");
                    break;

                case MatchEventType.YellowCard:
                case MatchEventType.RedCard:
                    if (related is not null) return ResultOutcome.Fail(n + "a card has no second player.");
                    break;

                case MatchEventType.Substitution:
                    if (related is null) return ResultOutcome.Fail(n + "choose the player coming on.");
                    if (!teamOf.TryGetValue(related.Value, out var st) || st != e.TeamId || related == e.PlayerId)
                        return ResultOutcome.Fail(n + "the player coming on must be a different player from the same team.");
                    break;
            }
        }

        // Substitutions must follow the locked lineup: off = on the pitch, on = unused bench player.
        var (roles, teamsWithLineup) = await LoadLineupsAsync(match.Id, ct);
        foreach (var teamId in new[] { match.HomeTeamId, match.AwayTeamId })
        {
            if (!teamsWithLineup.Contains(teamId)) continue;

            var onPitch = roles.Where(x => x.Value == LineupRole.Starter && teamOf.TryGetValue(x.Key, out var t) && t == teamId)
                               .Select(x => x.Key).ToHashSet();
            var usedBench = new HashSet<Guid>();

            foreach (var s in events
                .Where(x => x.Type == MatchEventType.Substitution && x.TeamId == teamId)
                .OrderBy(x => x.Minute))
            {
                if (!onPitch.Contains(s.PlayerId))
                    return ResultOutcome.Fail($"Substitution at minute {s.Minute}: the player going off was not on the pitch.");

                var on = s.RelatedPlayerId!.Value;
                if (!roles.TryGetValue(on, out var role) || role != LineupRole.Bench || usedBench.Contains(on))
                    return ResultOutcome.Fail($"Substitution at minute {s.Minute}: the player coming on must be an unused bench player.");

                onPitch.Remove(s.PlayerId);
                onPitch.Add(on);
                usedBench.Add(on);
            }
        }

        var homeGoals = events.Count(x => x.Type == MatchEventType.Goal && x.TeamId == match.HomeTeamId);
        var awayGoals = events.Count(x => x.Type == MatchEventType.Goal && x.TeamId == match.AwayTeamId);
        if (homeGoals != r.HomeScore)
            return ResultOutcome.Fail($"{homeGoals} home goal(s) listed but the home score is {r.HomeScore}.");
        if (awayGoals != r.AwayScore)
            return ResultOutcome.Fail($"{awayGoals} away goal(s) listed but the away score is {r.AwayScore}.");

        foreach (var g in events
            .Where(x => x.Type is MatchEventType.YellowCard or MatchEventType.RedCard)
            .GroupBy(x => x.PlayerId))
        {
            if (g.Count(x => x.Type == MatchEventType.YellowCard) > 2)
                return ResultOutcome.Fail("A player cannot receive more than 2 yellow cards.");
            if (g.Count(x => x.Type == MatchEventType.RedCard) > 1)
                return ResultOutcome.Fail("A player cannot receive more than 1 red card.");
        }

        foreach (var e in events)
        {
            _db.MatchEvents.Add(new MatchEvent
            {
                MatchId = match.Id,
                Type = e.Type,
                Minute = e.Minute,
                TeamId = e.TeamId,
                PlayerId = e.PlayerId,
                RelatedPlayerId = e.Type == MatchEventType.YellowCard || e.Type == MatchEventType.RedCard
                    ? null : e.RelatedPlayerId
            });
        }

        match.HomeScore = r.HomeScore;
        match.AwayScore = r.AwayScore;
        match.Status = MatchStatus.Completed;
        match.CompletedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.MatchDataSubmitted, nameof(Match), match.Id,
            new
            {
                score = $"{r.HomeScore}-{r.AwayScore}",
                goals = homeGoals + awayGoals,
                cards = events.Count(x => x.Type is MatchEventType.YellowCard or MatchEventType.RedCard),
                substitutions = events.Count(x => x.Type == MatchEventType.Substitution)
            },
            match.CountryId, ct: ct);

        return ResultOutcome.Ok();
    }
}
