using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Reports;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class ReportService : IReportService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public ReportService(NfmsDbContext db, ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    public async Task<ReportResult> SubmitAsync(SubmitReportRequest r, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.TeamId is null)
            return ReportResult.Fail("You are not authorised to submit reports.");

        // The Step 6 team filter limits all of these queries to the coach's own team.
        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null) return ReportResult.Fail("Team not found.");
        if (team.Status != TeamStatus.Active)
            return ReportResult.Fail($"Your team is {team.Status}. Reports can only be submitted for Active teams.");

        var coach = await _db.Coaches.FirstOrDefaultAsync(c => c.UserId == _user.UserId && c.IsActive, ct);
        if (coach is null || coach.Role != CoachRole.Specialist)
            return ReportResult.Fail("Only active specialist coaches can submit these reports.");

        if (!SpecialtyRules.AllowedTypes(coach.Specialty).Contains(r.Type))
            return ReportResult.Fail($"A {coach.Specialty} coach cannot submit {r.Type} reports.");

        var player = await _db.Players.FirstOrDefaultAsync(p => p.Id == r.PlayerId && p.IsActive, ct);
        if (player is null) return ReportResult.Fail("Active player not found in your team.");

        var only = SpecialtyRules.OnlyPosition(coach.Specialty);
        if (only is not null && player.Position != only.Value)
            return ReportResult.Fail($"A {coach.Specialty} coach can only report on {only.Value} players.");

        var summary = (r.Summary ?? "").Trim();
        if (summary.Length < 5) return ReportResult.Fail("Summary must be at least 5 characters.");
        if (summary.Length > 2000) return ReportResult.Fail("Summary is too long (2000 characters maximum).");

        decimal? rating = null;
        int? fitness = null;
        string? injury = null;

        switch (r.Type)
        {
            case ReportType.Performance:
                if (r.Rating is null || r.Rating < 0 || r.Rating > 10)
                    return ReportResult.Fail("Rating must be between 0 and 10.");
                rating = Math.Round(r.Rating.Value, 1);
                break;

            case ReportType.Fitness:
                if (r.FitnessScore is null || r.FitnessScore < 0 || r.FitnessScore > 100)
                    return ReportResult.Fail("Fitness score must be between 0 and 100.");
                fitness = r.FitnessScore;
                break;

            case ReportType.Injury:
            case ReportType.Medical:
                injury = string.IsNullOrWhiteSpace(r.InjuryStatus) ? null : r.InjuryStatus.Trim();
                if (r.Type == ReportType.Injury && injury is null)
                    return ReportResult.Fail("Injury status is required for an injury report.");
                if (injury is not null && injury.Length > 200)
                    return ReportResult.Fail("Injury status is too long (200 characters maximum).");
                break;

            default:
                return ReportResult.Fail("Unknown report type.");
        }

        var report = new PlayerReport
        {
            TeamId = team.Id,
            PlayerId = player.Id,
            CoachId = coach.Id,
            Type = r.Type,
            Rating = rating,
            FitnessScore = fitness,
            InjuryStatus = injury,
            Summary = summary
        };
        _db.PlayerReports.Add(report);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.ReportSubmitted, nameof(PlayerReport), report.Id,
            new { player = player.FullName, type = r.Type.ToString(), rating, fitness, injury },
            team.CountryId, team.Id, ct: ct);

        return ReportResult.Ok();
    }
}
