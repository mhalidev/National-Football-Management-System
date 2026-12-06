using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Coaches;
using NFMS.Application.Features.Roster;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class CoachService : ICoachService
{
    private readonly NfmsDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public CoachService(NfmsDbContext db, UserManager<ApplicationUser> users,
        ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _users = users;
        _user = user;
        _audit = audit;
    }

    private async Task<(Team? Team, string? Error)> GetActiveTeamAsync(CancellationToken ct)
    {
        if (_user.UserId is null || _user.TeamId is null)
            return (null, "You are not authorised to manage coaches.");

        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null) return (null, "Team not found.");
        if (team.Status != TeamStatus.Active)
            return (null, $"Your team is {team.Status}. Only Active teams can change coaching staff.");

        return (team, null);
    }

    public async Task<RosterResult> AddCoachAsync(AddCoachRequest r, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return RosterResult.Fail(error!);

        var name = (r.FullName ?? "").Trim();
        var email = (r.Email ?? "").Trim();

        if (name.Length < 2) return RosterResult.Fail("Coach name is required.");
        if (!email.Contains('@')) return RosterResult.Fail("Enter a valid email address.");
        if (!Enum.IsDefined(r.Role)) return RosterResult.Fail("Choose a valid coach role.");

        var specialty = r.Role == CoachRole.Head ? CoachSpecialty.None : r.Specialty;
        if (r.Role == CoachRole.Specialist && (specialty == CoachSpecialty.None || !Enum.IsDefined(specialty)))
            return RosterResult.Fail("A specialist coach needs a specialty.");

        if (r.Role == CoachRole.Head &&
            await _db.Coaches.AnyAsync(c => c.IsActive && c.Role == CoachRole.Head, ct))
            return RosterResult.Fail("Your team already has a Head Coach. Remove them first.");

        if (await _users.FindByEmailAsync(email) is not null)
            return RosterResult.Fail("An account with this email already exists.");

        var account = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,   // development shortcut
            FullName = name
        };

        var created = await _users.CreateAsync(account, r.Password);
        if (!created.Succeeded)
            return new RosterResult(false, created.Errors.Select(e => e.Description).ToList());

        try
        {
            var roleName = r.Role == CoachRole.Head ? Roles.HeadCoach : Roles.SpecialistCoach;
            var role = await _users.AddToRoleAsync(account, roleName);
            if (!role.Succeeded) throw new InvalidOperationException("Could not assign coach role.");

            var claims = new List<Claim>
            {
                new(AppClaims.CountryId, team.CountryId.ToString()),
                new(AppClaims.TeamId, team.Id.ToString())
            };
            if (r.Role == CoachRole.Specialist)
                claims.Add(new Claim(AppClaims.CoachSpecialty, specialty.ToString()));

            var added = await _users.AddClaimsAsync(account, claims);
            if (!added.Succeeded) throw new InvalidOperationException("Could not add coach claims.");

            var coach = new Coach
            {
                TeamId = team.Id,
                UserId = account.Id,
                FullName = name,
                Role = r.Role,
                Specialty = specialty,
                IsActive = true
            };
            _db.Coaches.Add(coach);
            await _db.SaveChangesAsync(ct);

            await _audit.LogAsync(AuditActions.CoachAdded, nameof(Coach), coach.Id,
                new { coach.FullName, role = coach.Role.ToString(), specialty = coach.Specialty.ToString() },
                team.CountryId, team.Id, ct: ct);

            return RosterResult.Ok();
        }
        catch
        {
            await _users.DeleteAsync(account);   // no orphan account
            throw;
        }
    }

    public async Task<RosterResult> RemoveCoachAsync(Guid coachId, string? reason, CancellationToken ct = default)
    {
        var (team, error) = await GetActiveTeamAsync(ct);
        if (team is null) return RosterResult.Fail(error!);

        var coach = await _db.Coaches.FirstOrDefaultAsync(c => c.Id == coachId && c.IsActive, ct);
        if (coach is null) return RosterResult.Fail("Active coach not found in your team.");

        coach.IsActive = false;
        await _db.SaveChangesAsync(ct);

        var account = await _users.FindByIdAsync(coach.UserId);
        if (account is not null)
        {
            account.IsActive = false;
            await _users.UpdateAsync(account);
            await _users.UpdateSecurityStampAsync(account);
        }

        await _audit.LogAsync(AuditActions.CoachRemoved, nameof(Coach), coach.Id,
            new
            {
                coach.FullName,
                role = coach.Role.ToString(),
                reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
            },
            team.CountryId, team.Id, ct: ct);

        return RosterResult.Ok();
    }
}
