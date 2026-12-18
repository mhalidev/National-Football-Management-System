using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NFMS.Application.Abstractions;
using NFMS.Domain.Common;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class MatchLifecycleService : IMatchLifecycleService
{
    private readonly NfmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly INotificationService _notify;
    private readonly ILogger<MatchLifecycleService> _log;

    public MatchLifecycleService(NfmsDbContext db, IAuditService audit,
        INotificationService notify, ILogger<MatchLifecycleService> log)
    { _db = db; _audit = audit; _notify = notify; _log = log; }

    public async Task<int> AdvanceAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var due = await _db.Matches.IgnoreQueryFilters()
            .Where(m => (m.Status == MatchStatus.Scheduled || m.Status == MatchStatus.Ongoing) && m.MatchDateUtc <= now)
            .ToListAsync(ct);

        var changes = new List<(Guid Id, Guid CountryId, MatchStatus From, MatchStatus To)>();
        foreach (var m in due)
        {
            var from = m.Status;
            var to = now >= m.MatchDateUtc.AddMinutes(m.DurationMinutes) ? MatchStatus.PendingData : MatchStatus.Ongoing;
            if (to == from) continue;
            m.Status = to;
            changes.Add((m.Id, m.CountryId, from, to));
        }

        if (changes.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            foreach (var c in changes)
                await _audit.LogAsync(AuditActions.MatchStateChanged, nameof(Domain.Entities.Match), c.Id,
                    new { from = c.From.ToString(), to = c.To.ToString() },
                    c.CountryId, actorUserId: "system", ct: ct);
        }

        return changes.Count + await AlertWorkersAsync(ct);
    }

    private async Task<int> AlertWorkersAsync(CancellationToken ct)
    {
        var waiting = await _db.Matches.IgnoreQueryFilters()
            .Where(m => m.Status == MatchStatus.PendingData && m.AssignedWorkerId != null && m.WorkerNotifiedAtUtc == null)
            .Select(m => new { m.Id, Home = m.HomeTeam.Name, Away = m.AwayTeam.Name, WorkerUserId = m.AssignedWorker!.UserId })
            .ToListAsync(ct);

        var sent = 0;
        foreach (var w in waiting)
        {
            try
            {
                await _notify.PushSystemAsync(new[] { w.WorkerUserId }, "Enter match result",
                    $"{w.Home} vs {w.Away} has finished. Please enter the official result.",
                    NotificationCategory.General, NotificationPriority.High, ct);

                var match = await _db.Matches.IgnoreQueryFilters().FirstAsync(x => x.Id == w.Id, ct);
                match.WorkerNotifiedAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _db.ChangeTracker.Clear();   // retried automatically on the next run
                _log.LogWarning(ex, "Worker alert for match {MatchId} failed; will retry.", w.Id);
            }
        }
        return sent;
    }
}
