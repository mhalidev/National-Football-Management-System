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

// The owner's email was already confirmed by Google before this runs, so the account starts verified.
public class TeamRegistrationService : ITeamRegistrationService
{
    private readonly NfmsDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditService _audit;
    private readonly IEmailPolicy _policy;

    public TeamRegistrationService(NfmsDbContext db, UserManager<ApplicationUser> users,
        IAuditService audit, IEmailPolicy policy)
    { _db = db; _users = users; _audit = audit; _policy = policy; }

    public async Task<RegisterTeamResult> RegisterAsync(RegisterTeamRequest r, CancellationToken ct = default)
    {
        var name = (r.TeamName ?? "").Trim();
        var email = (r.OwnerEmail ?? "").Trim();
        var ownerName = (r.OwnerFullName ?? "").Trim();

        if (name.Length < 2) return Fail("Team name must be at least 2 characters.");
        if (ownerName.Length < 2) return Fail("Owner name is required.");

        var emailProblem = await _policy.ValidateAsync(email, ct);
        if (emailProblem is not null) return Fail(emailProblem);

        if (!await _db.Countries.AnyAsync(c => c.Id == r.CountryId, ct))
            return Fail("Selected country does not exist.");

        var lower = name.ToLower();
        if (await _db.Teams.IgnoreQueryFilters().AnyAsync(t => t.CountryId == r.CountryId && t.Name.ToLower() == lower, ct))
            return Fail("A team with this name already exists in that country.");

        if (await _users.FindByEmailAsync(email) is not null)
            return Fail("An account with this email already exists. Sign in with Google instead.");

        var owner = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = ownerName };
        var created = await _users.CreateAsync(owner, r.Password);
        if (!created.Succeeded)
            return new RegisterTeamResult(false, null, created.Errors.Select(e => e.Description).ToList());

        try
        {
            var role = await _users.AddToRoleAsync(owner, Roles.TeamOwner);
            if (!role.Succeeded) throw new InvalidOperationException("Could not assign TeamOwner role.");

            var team = new Team
            {
                CountryId = r.CountryId, Name = name,
                City = string.IsNullOrWhiteSpace(r.City) ? null : r.City.Trim(),
                HomeVenue = string.IsNullOrWhiteSpace(r.HomeVenue) ? null : r.HomeVenue.Trim(),
                OwnerUserId = owner.Id, Status = TeamStatus.Pending
            };
            _db.Teams.Add(team);
            await _db.SaveChangesAsync(ct);

            await _users.AddClaimsAsync(owner, new[]
            {
                new Claim(AppClaims.CountryId, team.CountryId.ToString()),
                new Claim(AppClaims.TeamId, team.Id.ToString())
            });

            await _audit.LogAsync(AuditActions.TeamRegistered, nameof(Team), team.Id,
                new { team.Name, verifiedBy = "google" }, team.CountryId, team.Id, owner.Id, ct);

            return new RegisterTeamResult(true, team.Id, Array.Empty<string>());
        }
        catch
        {
            await _users.DeleteAsync(owner);
            throw;
        }
    }

    private static RegisterTeamResult Fail(string message) => new(false, null, new[] { message });
}
