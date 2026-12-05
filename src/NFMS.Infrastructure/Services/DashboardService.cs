using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Dashboard;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class DashboardService : IDashboardService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;

    public DashboardService(NfmsDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public async Task<CountryDashboardDto?> GetCountryDashboardAsync(CancellationToken ct = default)
    {
        var countryId = _user.CountryId;
        if (countryId is null) return null;

        var country = await _db.Countries.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == countryId, ct);
        if (country is null) return null;

        // Filters already limit these to the admin's country.
        var teamCounts = await _db.Teams.AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int T(TeamStatus s) => teamCounts.FirstOrDefault(x => x.Status == s)?.Count ?? 0;

        var now = DateTime.UtcNow;

        var upcoming = await _db.Matches.AsNoTracking()
            .CountAsync(m => m.Status == MatchStatus.Scheduled && m.MatchDateUtc >= now, ct);
        var awaiting = await _db.Matches.AsNoTracking()
            .CountAsync(m => m.Status == MatchStatus.PendingData, ct);
        var completed = await _db.Matches.AsNoTracking()
            .CountAsync(m => m.Status == MatchStatus.Completed, ct);

        var next = await _db.Matches.AsNoTracking()
            .Where(m => m.Status == MatchStatus.Scheduled && m.MatchDateUtc >= now)
            .OrderBy(m => m.MatchDateUtc)
            .Take(5)
            .Select(m => new FixtureRow(
                m.Id, m.HomeTeam.Name, m.AwayTeam.Name,
                m.MatchDateUtc, m.Venue, m.Status.ToString()))
            .ToListAsync(ct);

        var pending = await _db.Teams.AsNoTracking()
            .Where(t => t.Status == TeamStatus.Pending)
            .OrderBy(t => t.CreatedAtUtc)
            .Take(5)
            .Select(t => new PendingTeamRow(t.Id, t.Name, t.City, t.CreatedAtUtc))
            .ToListAsync(ct);

        return new CountryDashboardDto(
            country.Name,
            T(TeamStatus.Active), T(TeamStatus.Pending), T(TeamStatus.Suspended),
            upcoming, awaiting, completed, next, pending);
    }
}
