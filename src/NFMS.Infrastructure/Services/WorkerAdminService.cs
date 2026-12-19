using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Roster;
using NFMS.Application.Features.Workers;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class WorkerAdminService : IWorkerAdminService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;
    private readonly MemberAccountService _members;

    public WorkerAdminService(NfmsDbContext db, ICurrentUser user, IAuditService audit, MemberAccountService members)
    { _db = db; _user = user; _audit = audit; _members = members; }

    public async Task<RosterResult> AddWorkerAsync(AddWorkerRequest r, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.CountryId is null)
            return RosterResult.Fail("You are not authorised to add workers.");
        var countryId = _user.CountryId.Value;

        var name = (r.FullName ?? "").Trim();
        var email = (r.Email ?? "").Trim();
        if (name.Length < 2) return RosterResult.Fail("Worker name is required.");

        var (account, accountError) = await _members.CreateAsync(email, name, Roles.MatchDataWorker, new[]
        {
            new Claim(AppClaims.CountryId, countryId.ToString()),
            new Claim(AppClaims.WorkerScope, "Assigned")
        }, ct);
        if (account is null) return RosterResult.Fail(accountError!);

        try
        {
            var worker = new MatchDataWorker { CountryId = countryId, UserId = account.Id, FullName = name, IsActive = true };
            _db.MatchDataWorkers.Add(worker);
            await _db.SaveChangesAsync(ct);

            await _audit.LogAsync(AuditActions.WorkerAdded, nameof(MatchDataWorker), worker.Id,
                new { worker.FullName }, countryId, ct: ct);
        }
        catch
        {
            await _members.DeleteAsync(account);
            throw;
        }

        await _members.InviteAsync(account, "the national match data team as a match data worker", ct);
        return RosterResult.Ok();
    }

    public async Task<RosterResult> AssignAsync(Guid matchId, Guid workerId, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.CountryId is null)
            return RosterResult.Fail("You are not authorised to assign workers.");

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
            new { worker = worker.FullName, previousWorkerId = previous }, match.CountryId, ct: ct);

        return RosterResult.Ok();
    }
}
