using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Roster;
using NFMS.Application.Features.Workers;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Identity;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class WorkerAdminService : IWorkerAdminService
{
    private readonly NfmsDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public WorkerAdminService(NfmsDbContext db, UserManager<ApplicationUser> users,
        ICurrentUser user, IAuditService audit)
    {
        _db = db;
        _users = users;
        _user = user;
        _audit = audit;
    }

    public async Task<RosterResult> AddWorkerAsync(AddWorkerRequest r, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.CountryId is null)
            return RosterResult.Fail("You are not authorised to add workers.");
        var countryId = _user.CountryId.Value;

        var name = (r.FullName ?? "").Trim();
        var email = (r.Email ?? "").Trim();
        if (name.Length < 2) return RosterResult.Fail("Worker name is required.");
        if (!email.Contains('@')) return RosterResult.Fail("Enter a valid email address.");
        if (await _users.FindByEmailAsync(email) is not null)
            return RosterResult.Fail("An account with this email already exists.");

        var account = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = name
        };
        var created = await _users.CreateAsync(account, r.Password);
        if (!created.Succeeded)
            return new RosterResult(false, created.Errors.Select(e => e.Description).ToList());

        try
        {
            var role = await _users.AddToRoleAsync(account, Roles.MatchDataWorker);
            if (!role.Succeeded) throw new InvalidOperationException("Could not assign worker role.");

            var claims = await _users.AddClaimsAsync(account, new[]
            {
                new Claim(AppClaims.CountryId, countryId.ToString()),
                new Claim(AppClaims.WorkerScope, "Assigned")
            });
            if (!claims.Succeeded) throw new InvalidOperationException("Could not add worker claims.");

            var worker = new MatchDataWorker
            {
                CountryId = countryId, UserId = account.Id, FullName = name, IsActive = true
            };
            _db.MatchDataWorkers.Add(worker);
            await _db.SaveChangesAsync(ct);

            await _audit.LogAsync(AuditActions.WorkerAdded, nameof(MatchDataWorker), worker.Id,
                new { worker.FullName }, countryId, ct: ct);

            return RosterResult.Ok();
        }
        catch
        {
            await _users.DeleteAsync(account);
            throw;
        }
    }

    public async Task<RosterResult> AssignAsync(Guid matchId, Guid workerId, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.CountryId is null)
            return RosterResult.Fail("You are not authorised to assign workers.");

        // The Step 6 country filter limits both lookups to this admin's country.
        var match = await _db.Matches.FirstOrDefaultAsync(m => m.Id == matchId, ct);
        if (match is null) return RosterResult.Fail("Match not found in your country.");
        if (match.Status != MatchStatus.Scheduled && match.Status != MatchStatus.PendingData)
            return RosterResult.Fail($"A {match.Status} match cannot be assigned.");

        var worker = await _db.MatchDataWorkers.FirstOrDefaultAsync(w => w.Id == workerId && w.IsActive, ct);
        if (worker is null) return RosterResult.Fail("Active worker not found.");

        var previous = match.AssignedWorkerId;
        match.AssignedWorkerId = worker.Id;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.WorkerAssigned, nameof(Match), match.Id,
            new { worker = worker.FullName, previousWorkerId = previous },
            match.CountryId, ct: ct);

        return RosterResult.Ok();
    }
}
