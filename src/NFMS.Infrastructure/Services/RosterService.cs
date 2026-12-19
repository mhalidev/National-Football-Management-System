using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Roster;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class RosterService : IRosterService
{
    private readonly NfmsDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;
    private readonly MemberAccountService _members;

    public RosterService(NfmsDbContext db, UserManager<ApplicationUser> users,
        ICurrentUser user, IAuditService audit, MemberAccountService members)
    { _db = db; _users = users; _user = user; _audit = audit; _members = members; }

    private async Task<(Team? Team, string? Error)> GetActiveTeamAsync(CancellationToken ct)
    {
        if (_user.UserId is null || _user.TeamId is null)
            return (null, "You are not authorised to manage a roster.");

        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null) return (null, "Team not found.");
        if (team.Status != TeamStatus.Active)
            return (null, $"Your team is {team.Status}. Only Active teams can change the roster.");
        return (team, null);
    }

    public async Task<RosterResult> AddPlayerAsync(AddPlayerRequest r, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return RosterResult.Fail(error!);

        var name = (r.FullName ?? "").Trim();
        var email = (r.Email ?? "").Trim();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (name.Length < 2) return RosterResult.Fail("Player name is required.");
        if (r.ShirtNumber is < 1 or > 99) return RosterResult.Fail("Shirt number must be between 1 and 99.");
        if (r.DateOfBirth > today.AddYears(-14) || r.DateOfBirth < today.AddYears(-60))
            return RosterResult.Fail("Player age must be between 14 and 60.");
        if (await _db.Players.AnyAsync(p => p.IsActive && p.ShirtNumber == r.ShirtNumber, ct))
            return RosterResult.Fail($"Shirt number {r.ShirtNumber} is already taken by an active player.");

        var (account, accountError) = await _members.CreateAsync(email, name, Roles.Player, new[]
        {
            new Claim(AppClaims.CountryId, team.CountryId.ToString()),
            new Claim(AppClaims.TeamId, team.Id.ToString())
        }, ct);
        if (account is null) return RosterResult.Fail(accountError!);

        try
        {
            var player = new Player
            {
                TeamId = team.Id, UserId = account.Id, FullName = name, ShirtNumber = r.ShirtNumber,
                Position = r.Position, DateOfBirth = r.DateOfBirth, IsActive = true
            };
            _db.Players.Add(player);
            await _db.SaveChangesAsync(ct);

            await _audit.LogAsync(AuditActions.PlayerAdded, nameof(Player), player.Id,
                new { player.FullName, player.ShirtNumber, position = player.Position.ToString() },
                team.CountryId, team.Id, ct: ct);
        }
        catch
        {
            await _members.DeleteAsync(account);
            throw;
        }

        await _members.InviteAsync(account, $"{team.Name} as a player", ct);
        return RosterResult.Ok();
    }

    public async Task<RosterResult> ReleasePlayerAsync(Guid playerId, string? reason, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return RosterResult.Fail(error!);

        var player = await _db.Players.FirstOrDefaultAsync(p => p.Id == playerId && p.IsActive, ct);
        if (player is null) return RosterResult.Fail("Active player not found in your team.");

        player.IsActive = false;
        await _db.SaveChangesAsync(ct);

        var account = await _users.FindByIdAsync(player.UserId);
        if (account is not null)
        {
            account.IsActive = false;
            await _users.UpdateAsync(account);
            await _users.UpdateSecurityStampAsync(account);
        }

        await _audit.LogAsync(AuditActions.PlayerReleased, nameof(Player), player.Id,
            new { player.FullName, player.ShirtNumber, reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim() },
            team.CountryId, team.Id, ct: ct);

        return RosterResult.Ok();
    }
}
