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
    private readonly IEmailPolicy _policy;
    private readonly IOtpService _otp;

    public TeamRegistrationService(NfmsDbContext db, UserManager<ApplicationUser> users,
        IAuditService audit, IEmailPolicy policy, IOtpService otp)
    { _db = db; _users = users; _audit = audit; _policy = policy; _otp = otp; }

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

        await PurgeStaleAsync(ct);

        var lower = name.ToLower();
        if (await _db.Teams.IgnoreQueryFilters().AnyAsync(t => t.CountryId == r.CountryId && t.Name.ToLower() == lower, ct))
            return Fail("A team with this name already exists in that country.");

        var existing = await _users.FindByEmailAsync(email);
        if (existing is not null)
            return Fail(existing.EmailConfirmed
                ? "An account with this email already exists."
                : "This email is registered but not verified yet. Use Verify email on the sign-in page to get a new code.");

        var owner = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = false, FullName = ownerName };
        var created = await _users.CreateAsync(owner, r.Password);
        if (!created.Succeeded)
            return new RegisterTeamResult(false, null, created.Errors.Select(e => e.Description).ToList());

        Team team;
        try
        {
            var role = await _users.AddToRoleAsync(owner, Roles.TeamOwner);
            if (!role.Succeeded) throw new InvalidOperationException("Could not assign TeamOwner role.");

            team = new Team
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
                new { team.Name }, team.CountryId, team.Id, owner.Id, ct);
        }
        catch
        {
            await _users.DeleteAsync(owner);
            throw;
        }

        var status = await _otp.SendAsync(owner.Id, email, ownerName, OtpPurpose.VerifyEmail, null, ct);
        var notice = status == OtpSendStatus.Sent
            ? Array.Empty<string>()
            : new[] { "We could not email the code right now. Use Send a new code on the next page." };
        return new RegisterTeamResult(true, team.Id, notice);
    }

    // Registrations never verified within 24 hours are removed, so fake emails cannot hold team names.
    private async Task PurgeStaleAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);
        var stale = await (
            from t in _db.Teams.IgnoreQueryFilters()
            join u in _users.Users on t.OwnerUserId equals u.Id
            where t.Status == TeamStatus.Pending && !u.EmailConfirmed && u.CreatedAtUtc < cutoff
            select new { Team = t, UserId = u.Id }
        ).ToListAsync(ct);
        if (stale.Count == 0) return;

        _db.Teams.RemoveRange(stale.Select(s => s.Team));
        await _db.SaveChangesAsync(ct);
        foreach (var s in stale)
        {
            var user = await _users.FindByIdAsync(s.UserId);
            if (user is not null) await _users.DeleteAsync(user);
        }
    }

    private static RegisterTeamResult Fail(string message) => new(false, null, new[] { message });
}
