using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Teams;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class TeamRegistrationService : ITeamRegistrationService
{
    private readonly NfmsDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditService _audit;

    public TeamRegistrationService(NfmsDbContext db, UserManager<ApplicationUser> users, IAuditService audit)
    {
        _db = db;
        _users = users;
        _audit = audit;
    }

    public async Task<RegisterTeamResult> RegisterAsync(RegisterTeamRequest r, CancellationToken ct = default)
    {
        var name = (r.TeamName ?? "").Trim();
        var email = (r.OwnerEmail ?? "").Trim();
        var ownerName = (r.OwnerFullName ?? "").Trim();

        if (name.Length < 2) return Fail("Team name must be at least 2 characters.");
        if (ownerName.Length < 2) return Fail("Owner name is required.");
        if (!email.Contains('@')) return Fail("Enter a valid email address.");

        if (!await _db.Countries.AnyAsync(c => c.Id == r.CountryId, ct))
            return Fail("Selected country does not exist.");

        var lower = name.ToLower();
        var nameTaken = await _db.Teams.IgnoreQueryFilters()
            .AnyAsync(t => t.CountryId == r.CountryId && t.Name.ToLower() == lower, ct);
        if (nameTaken) return Fail("A team with this name already exists in that country.");

        if (await _users.FindByEmailAsync(email) is not null)
            return Fail("An account with this email already exists.");

        var owner = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,   // development shortcut: no email verification yet
            FullName = ownerName
        };

        var created = await _users.CreateAsync(owner, r.Password);
        if (!created.Succeeded)
            return new RegisterTeamResult(false, null, created.Errors.Select(e => e.Description).ToList());

        try
        {
            var role = await _users.AddToRoleAsync(owner, Roles.TeamOwner);
            if (!role.Succeeded)
                throw new InvalidOperationException("Could not assign TeamOwner role.");

            var team = new Team
            {
                CountryId = r.CountryId,
                Name = name,
                City = string.IsNullOrWhiteSpace(r.City) ? null : r.City.Trim(),
                HomeVenue = string.IsNullOrWhiteSpace(r.HomeVenue) ? null : r.HomeVenue.Trim(),
                OwnerUserId = owner.Id,
                Status = TeamStatus.Pending
            };
            _db.Teams.Add(team);
            await _db.SaveChangesAsync(ct);

            await _users.AddClaimsAsync(owner, new[]
            {
                new Claim(AppClaims.CountryId, team.CountryId.ToString()),
                new Claim(AppClaims.TeamId, team.Id.ToString())
            });

            await _audit.LogAsync(AuditActions.TeamRegistered, nameof(Team), team.Id,
                new { team.Name }, team.CountryId, team.Id, owner.Id, ct);

            return new RegisterTeamResult(true, team.Id, Array.Empty<string>());
        }
        catch
        {
            await _users.DeleteAsync(owner);   // do not leave an orphan account behind
            throw;
        }
    }

    private static RegisterTeamResult Fail(string message) =>
        new(false, null, new[] { message });
}
