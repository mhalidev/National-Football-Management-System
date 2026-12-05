using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Teams;
using NFMS.Domain.Common;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class TeamApprovalService : ITeamApprovalService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public TeamApprovalService(NfmsDbContext db, ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private static (TeamStatus[] From, TeamStatus To, string Audit) Rule(TeamAction action) => action switch
    {
        TeamAction.Approve   => (new[] { TeamStatus.Pending },                       TeamStatus.Active,    AuditActions.TeamApproved),
        TeamAction.Reject    => (new[] { TeamStatus.Pending },                       TeamStatus.Rejected,  AuditActions.TeamRejected),
        TeamAction.Suspend   => (new[] { TeamStatus.Active },                        TeamStatus.Suspended, AuditActions.TeamSuspended),
        TeamAction.Reinstate => (new[] { TeamStatus.Suspended },                     TeamStatus.Active,    AuditActions.TeamReinstated),
        TeamAction.Remove    => (new[] { TeamStatus.Active, TeamStatus.Suspended },  TeamStatus.Removed,   AuditActions.TeamRemoved),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public async Task<TeamActionResult> ApplyAsync(
        Guid teamId, TeamAction action, string? reason, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.CountryId is null)
            return TeamActionResult.Fail("You are not authorised to do this.");

        // The tenant filter limits this to the admin's own country.
        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null)
            return TeamActionResult.Fail("Team not found in your country.");

        var (allowedFrom, to, auditAction) = Rule(action);
        if (!allowedFrom.Contains(team.Status))
            return TeamActionResult.Fail($"Cannot {action.ToString().ToLower()} a team that is {team.Status}.");

        var previous = team.Status;
        team.Status = to;
        team.ReviewedByUserId = _user.UserId;
        team.ReviewedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        // Logged only after the change really happened.
        await _audit.LogAsync(auditAction, nameof(Domain.Entities.Team), team.Id,
            new
            {
                team.Name,
                from = previous.ToString(),
                to = to.ToString(),
                reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
            },
            team.CountryId, team.Id, ct: ct);

        return TeamActionResult.Ok();
    }
}
