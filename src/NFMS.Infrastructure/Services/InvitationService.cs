using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Invitations;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class InvitationService : IInvitationService
{
    private static readonly TimeSpan ClashWindow = TimeSpan.FromHours(3);

    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public InvitationService(NfmsDbContext db, ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private async Task<(Team? Team, string? Error)> GetActiveTeamAsync(CancellationToken ct)
    {
        if (_user.UserId is null || _user.TeamId is null)
            return (null, "You are not authorised to manage match invitations.");

        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null) return (null, "Team not found.");
        if (team.Status != TeamStatus.Active)
            return (null, $"Your team is {team.Status}. Only Active teams can send or answer invitations.");

        return (team, null);
    }

    public async Task<InvitationResult> SendAsync(SendInvitationRequest r, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return InvitationResult.Fail(error!);

        var venue = (r.Venue ?? "").Trim();
        if (venue.Length < 2) return InvitationResult.Fail("Venue is required.");
        if (venue.Length > 150) return InvitationResult.Fail("Venue is too long (150 characters maximum).");
        if (!Enum.IsDefined(r.MatchKind)) return InvitationResult.Fail("Choose a valid match type.");
        if (r.ProposedAtUtc < DateTime.UtcNow.AddHours(1))
            return InvitationResult.Fail("The match must be proposed at least 1 hour from now.");
        if (r.ToTeamId == team.Id) return InvitationResult.Fail("You cannot invite your own team.");

        var to = await _db.Teams.FirstOrDefaultAsync(t => t.Id == r.ToTeamId, ct);
        if (to is null) return InvitationResult.Fail("That team was not found in your country.");
        if (to.Status != TeamStatus.Active) return InvitationResult.Fail("That team is not Active.");

        var proposed = DateTime.SpecifyKind(r.ProposedAtUtc, DateTimeKind.Utc);

        var duplicate = await _db.MatchInvitations.AnyAsync(i =>
            i.Status == InvitationStatus.Pending &&
            i.ProposedAtUtc == proposed &&
            ((i.FromTeamId == team.Id && i.ToTeamId == to.Id) ||
             (i.FromTeamId == to.Id && i.ToTeamId == team.Id)), ct);
        if (duplicate)
            return InvitationResult.Fail("A pending proposal between these teams already exists for that time.");

        var invitation = new MatchInvitation
        {
            CountryId = team.CountryId,
            FromTeamId = team.Id,
            ToTeamId = to.Id,
            ProposedAtUtc = proposed,
            Venue = venue,
            MatchKind = r.MatchKind,
            Status = InvitationStatus.Pending
        };
        _db.MatchInvitations.Add(invitation);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.InvitationSent, nameof(MatchInvitation), invitation.Id,
            new { from = team.Name, to = to.Name, proposed, venue, kind = r.MatchKind.ToString() },
            team.CountryId, team.Id, ct: ct);

        return InvitationResult.Ok();
    }

    // Returns an error message if the team already has a match too close to this time.
    private async Task<string?> FindClashAsync(Guid teamId, string teamName, DateTime at, CancellationToken ct)
    {
        var from = at - ClashWindow;
        var to = at + ClashWindow;

        var clash = await _db.Matches.AsNoTracking().AnyAsync(m =>
            (m.HomeTeamId == teamId || m.AwayTeamId == teamId) &&
            (m.Status == MatchStatus.Scheduled || m.Status == MatchStatus.Ongoing) &&
            m.MatchDateUtc > from && m.MatchDateUtc < to, ct);

        return clash ? $"{teamName} already has a match within 3 hours of that time." : null;
    }

    public async Task<InvitationResult> RespondAsync(Guid invitationId, bool accept, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return InvitationResult.Fail(error!);

        var inv = await _db.MatchInvitations
            .FirstOrDefaultAsync(i => i.Id == invitationId && i.ToTeamId == team.Id, ct);
        if (inv is null) return InvitationResult.Fail("Invitation not found in your inbox.");
        if (inv.Status != InvitationStatus.Pending)
            return InvitationResult.Fail($"This invitation is already {inv.Status}.");

        Match? match = null;

        if (accept)
        {
            if (inv.ProposedAtUtc <= DateTime.UtcNow)
                return InvitationResult.Fail("The proposed time has already passed. You can only decline it.");

            var sender = await _db.Teams.FirstOrDefaultAsync(t => t.Id == inv.FromTeamId, ct);
            if (sender is null || sender.Status != TeamStatus.Active)
                return InvitationResult.Fail("The inviting team is no longer Active.");

            // Safety net: never create a second match for the same invitation.
            if (await _db.Matches.AnyAsync(m => m.InvitationId == inv.Id, ct))
                return InvitationResult.Fail("A fixture already exists for this invitation.");

            var clash = await FindClashAsync(team.Id, team.Name, inv.ProposedAtUtc, ct)
                     ?? await FindClashAsync(sender.Id, sender.Name, inv.ProposedAtUtc, ct);
            if (clash is not null) return InvitationResult.Fail(clash);

            match = new Match
            {
                CountryId = inv.CountryId,
                InvitationId = inv.Id,
                HomeTeamId = inv.FromTeamId,   // the inviting team hosts
                AwayTeamId = inv.ToTeamId,
                MatchDateUtc = inv.ProposedAtUtc,
                DurationMinutes = 90,
                Venue = inv.Venue,
                MatchKind = inv.MatchKind,
                Status = MatchStatus.Scheduled
            };
            _db.Matches.Add(match);
        }

        inv.Status = accept ? InvitationStatus.Accepted : InvitationStatus.Declined;
        inv.RespondedAtUtc = DateTime.UtcNow;

        // One save: the status change and the new match are committed together or not at all.
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(
            accept ? AuditActions.InvitationAccepted : AuditActions.InvitationDeclined,
            nameof(MatchInvitation), inv.Id,
            new { inv.FromTeamId, inv.ToTeamId, inv.ProposedAtUtc, inv.Venue, matchId = match?.Id },
            team.CountryId, team.Id, ct: ct);

        if (match is not null)
        {
            await _audit.LogAsync(AuditActions.FixtureCreated, nameof(Match), match.Id,
                new { match.HomeTeamId, match.AwayTeamId, match.MatchDateUtc, match.Venue, kind = match.MatchKind.ToString() },
                match.CountryId, team.Id, ct: ct);
        }

        return InvitationResult.Ok();
    }
}
