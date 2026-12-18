using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Lineups;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class LineupService : ILineupService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public LineupService(NfmsDbContext db, ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    public async Task<LineupResult> SaveAsync(SaveLineupRequest r, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.TeamId is null)
            return LineupResult.Fail("You are not authorised to build lineups.");

        // The Step 6 filters limit these queries to the coach's own team and country.
        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null) return LineupResult.Fail("Team not found.");
        if (team.Status != TeamStatus.Active)
            return LineupResult.Fail($"Your team is {team.Status}. Only Active teams can set lineups.");

        var isHead = await _db.Coaches.AnyAsync(
            c => c.UserId == _user.UserId && c.IsActive && c.Role == CoachRole.Head, ct);
        if (!isHead) return LineupResult.Fail("Only the active Head Coach can set the lineup.");

        var match = await _db.Matches.FirstOrDefaultAsync(m =>
            m.Id == r.MatchId && (m.HomeTeamId == team.Id || m.AwayTeamId == team.Id), ct);
        if (match is null) return LineupResult.Fail("Match not found for your team.");
        if (match.Status != MatchStatus.Scheduled)
            return LineupResult.Fail($"This match is {match.Status}. Lineups can only change before kickoff.");
        if (match.MatchDateUtc <= DateTime.UtcNow)
            return LineupResult.Fail("Kickoff time has passed. The lineup can no longer change.");

        if (!FormationRules.All.Contains(r.Formation))
            return LineupResult.Fail("Choose a valid formation.");

        var starters = r.Starters ?? Array.Empty<SlotAssignment>();
        var bench = r.Bench ?? Array.Empty<Guid>();

        if (starters.Any(s => s.Slot is < 0 or > 10 || s.PlayerId == Guid.Empty))
            return LineupResult.Fail("Invalid pitch position.");
        if (starters.Select(s => s.Slot).Distinct().Count() != starters.Count)
            return LineupResult.Fail("Two players were placed in the same position.");
        if (bench.Count > 9) return LineupResult.Fail("The bench can have at most 9 players.");

        var ids = starters.Select(s => s.PlayerId).Concat(bench).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return LineupResult.Fail("A player cannot be listed twice.");

        var players = await _db.Players.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && p.IsActive)
            .ToListAsync(ct);
        if (players.Count != ids.Count)
            return LineupResult.Fail("Every selected player must be an active player of your team.");

        if (r.Lock)
        {
            if (starters.Count != 11)
                return LineupResult.Fail("A locked lineup needs exactly 11 starters.");
            var starterIds = starters.Select(s => s.PlayerId).ToHashSet();
            if (!players.Any(p => starterIds.Contains(p.Id) && p.Position == PlayerPosition.Goalkeeper))
                return LineupResult.Fail("The starting XI needs at least one goalkeeper.");
        }

        var lineup = await _db.Lineups.Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.MatchId == match.Id, ct);

        if (lineup is not null && lineup.IsLocked)
            return LineupResult.Fail("This lineup is locked and cannot be changed.");

        if (lineup is null)
        {
            lineup = new Lineup { MatchId = match.Id, TeamId = team.Id };
            _db.Lineups.Add(lineup);
        }
        else
        {
            _db.LineupPlayers.RemoveRange(lineup.Players);
        }

        lineup.Formation = r.Formation;

        foreach (var s in starters)
            _db.LineupPlayers.Add(new LineupPlayer
            { LineupId = lineup.Id, PlayerId = s.PlayerId, IsStarter = true, PitchSlot = s.Slot });
        foreach (var b in bench)
            _db.LineupPlayers.Add(new LineupPlayer
            { LineupId = lineup.Id, PlayerId = b, IsStarter = false });

        if (r.Lock)
        {
            lineup.IsLocked = true;
            lineup.LockedAtUtc = DateTime.UtcNow;
            lineup.LockedByUserId = _user.UserId;
        }

        await _db.SaveChangesAsync(ct);

        if (r.Lock)
        {
            await _audit.LogAsync(AuditActions.LineupLocked, nameof(Lineup), lineup.Id,
                new { matchId = match.Id, formation = r.Formation, starters = starters.Count, bench = bench.Count },
                team.CountryId, team.Id, ct: ct);
        }

        return LineupResult.Ok();
    }
}
