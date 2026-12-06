using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Oversight;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class OversightService : IOversightService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;

    public OversightService(NfmsDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public async Task<OversightPage?> GetAsync(OversightFilter f, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.TeamId is null) return null;

        // Only an active Head Coach of this team may audit reports.
        var isHead = await _db.Coaches.AsNoTracking()
            .AnyAsync(c => c.UserId == _user.UserId && c.IsActive && c.Role == CoachRole.Head, ct);
        if (!isHead) return null;

        // The Step 6 team filter already limits every query below to this team.
        var q = _db.PlayerReports.AsNoTracking().AsQueryable();

        if (f.PlayerId is not null) q = q.Where(r => r.PlayerId == f.PlayerId);
        if (f.CoachId is not null) q = q.Where(r => r.CoachId == f.CoachId);
        if (f.Type is not null) q = q.Where(r => r.Type == f.Type);
        if (f.FromUtc is not null) q = q.Where(r => r.CreatedAtUtc >= f.FromUtc);
        if (f.ToUtc is not null) q = q.Where(r => r.CreatedAtUtc < f.ToUtc);

        var total = await q.CountAsync(ct);
        var pageSize = Math.Clamp(f.PageSize, 5, 50);
        var pages = Math.Max(1, (total + pageSize - 1) / pageSize);
        var page = Math.Clamp(f.Page, 1, pages);

        var rows = await q.OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new OversightReportRow(
                r.CreatedAtUtc, r.Player.FullName, r.Coach.FullName, r.Coach.Specialty.ToString(),
                r.Type, r.Rating, r.FitnessScore, r.InjuryStatus, r.Summary))
            .ToListAsync(ct);

        // Activity per specialist coach, over all time (not affected by the filters).
        var coachList = await _db.Coaches.AsNoTracking()
            .Where(c => c.IsActive && c.Role == CoachRole.Specialist)
            .Select(c => new { c.Id, c.FullName, c.Specialty })
            .ToListAsync(ct);

        var stats = await _db.PlayerReports.AsNoTracking()
            .GroupBy(r => r.CoachId)
            .Select(g => new { CoachId = g.Key, Count = g.Count(), Last = g.Max(r => r.CreatedAtUtc) })
            .ToListAsync(ct);

        var activity = coachList
            .OrderBy(c => c.FullName)
            .Select(c =>
            {
                var s = stats.FirstOrDefault(x => x.CoachId == c.Id);
                return new CoachActivityRow(c.FullName, c.Specialty.ToString(),
                    s?.Count ?? 0, s?.Last);
            })
            .ToList();

        // Most recent injury report for each player, limited to the last 60 days.
        var since = DateTime.UtcNow.AddDays(-60);
        var injuries = await _db.PlayerReports.AsNoTracking()
            .Where(r => r.Type == ReportType.Injury && r.CreatedAtUtc >= since)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new PlayerFlagRow(r.Player.FullName, r.InjuryStatus, r.CreatedAtUtc))
            .Take(20)
            .ToListAsync(ct);

        var latestInjuries = injuries
            .GroupBy(i => i.Player)
            .Select(g => g.First())
            .Take(5)
            .ToList();

        var players = await _db.Players.AsNoTracking().Where(p => p.IsActive)
            .OrderBy(p => p.FullName).Select(p => new OptionItem(p.Id, p.FullName)).ToListAsync(ct);
        var coaches = await _db.Coaches.AsNoTracking()
            .Where(c => c.IsActive && c.Role == CoachRole.Specialist)
            .OrderBy(c => c.FullName).Select(c => new OptionItem(c.Id, c.FullName)).ToListAsync(ct);

        return new OversightPage(total, rows, activity, latestInjuries, players, coaches);
    }
}

