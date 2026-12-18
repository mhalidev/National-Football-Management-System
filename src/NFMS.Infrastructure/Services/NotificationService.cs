using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Notifications;
using NFMS.Domain.Common;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly NfmsDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;
    private readonly INotificationBroadcaster _live;

    public NotificationService(NfmsDbContext db, ICurrentUser user, IAuditService audit, INotificationBroadcaster live)
    { _db = db; _user = user; _audit = audit; _live = live; }

    public async Task<NotifyResult> SendAsync(SendNotificationRequest r, CancellationToken ct = default)
    {
        if (_user.UserId is null || _user.TeamId is null) return NotifyResult.Fail("You are not authorised to send alerts.");

        var team = await _db.Teams.FirstOrDefaultAsync(t => t.Id == _user.TeamId, ct);
        if (team is null || team.Status != TeamStatus.Active) return NotifyResult.Fail("Only Active teams can send alerts.");
        if (!await _db.Coaches.AnyAsync(c => c.UserId == _user.UserId && c.IsActive, ct))
            return NotifyResult.Fail("Only active coaches can send alerts.");

        var title = (r.Title ?? "").Trim();
        var body = (r.Body ?? "").Trim();
        if (title.Length < 3 || title.Length > 150) return NotifyResult.Fail("Title must be 3 to 150 characters.");
        if (body.Length < 3 || body.Length > 2000) return NotifyResult.Fail("Message must be 3 to 2000 characters.");
        if (!Enum.IsDefined(r.Category) || !Enum.IsDefined(r.Priority)) return NotifyResult.Fail("Invalid category or priority.");

        var players = await _db.Players.AsNoTracking().Where(p => p.IsActive)
            .Select(p => new { p.Id, p.UserId }).ToListAsync(ct);
        var wanted = r.PlayerIds is { Count: > 0 } ? r.PlayerIds.ToHashSet() : null;
        var targets = wanted is null ? players : players.Where(p => wanted.Contains(p.Id)).ToList();

        if (wanted is not null && targets.Count != wanted.Count)
            return NotifyResult.Fail("Some selected players are not on your active roster.");
        if (targets.Count == 0) return NotifyResult.Fail("There are no players to notify.");

        var n = new Notification
        {
            TeamId = team.Id, SenderUserId = _user.UserId, Title = title, Body = body,
            Category = r.Category, Priority = r.Priority
        };
        foreach (var t in targets) n.Recipients.Add(new NotificationRecipient { RecipientUserId = t.UserId });
        _db.Notifications.Add(n);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.NotificationSent, nameof(Notification), n.Id,
            new { title, recipients = targets.Count, category = r.Category.ToString() },
            team.CountryId, team.Id, ct: ct);

        foreach (var t in targets) _live.Publish(t.UserId);
        return NotifyResult.Ok(targets.Count);
    }

    // For background jobs: no signed-in user, no team.
    public async Task PushSystemAsync(IReadOnlyCollection<string> userIds, string title, string body,
        NotificationCategory category, NotificationPriority priority, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return;
        var n = new Notification
        {
            TeamId = Guid.Empty, SenderUserId = "system", Title = title, Body = body,
            Category = category, Priority = priority
        };
        foreach (var u in userIds.Distinct()) n.Recipients.Add(new NotificationRecipient { RecipientUserId = u });
        _db.Notifications.Add(n);
        await _db.SaveChangesAsync(ct);
        foreach (var u in userIds.Distinct()) _live.Publish(u);
    }

    public async Task<List<InboxItem>> ListInboxAsync(int take = 100, CancellationToken ct = default)
    {
        var uid = _user.UserId;
        if (uid is null) return new();

        // Filtered by recipient id, so bypassing the team filter is safe.
        var rows = await (
            from r in _db.NotificationRecipients.AsNoTracking()
            where r.RecipientUserId == uid
            join n in _db.Notifications.IgnoreQueryFilters().AsNoTracking() on r.NotificationId equals n.Id
            orderby r.CreatedAtUtc descending
            select new { r.Id, n.Title, n.Body, n.Category, n.Priority, n.SenderUserId, r.CreatedAtUtc, r.IsRead }
        ).Take(Math.Clamp(take, 1, 200)).ToListAsync(ct);

        var senderIds = rows.Select(x => x.SenderUserId).Where(s => s != "system").Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => senderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        return rows.Select(x => new InboxItem(x.Id, x.Title, x.Body, x.Category, x.Priority,
            x.SenderUserId == "system" ? "System" : names.GetValueOrDefault(x.SenderUserId) ?? "Coach",
            x.CreatedAtUtc, x.IsRead)).ToList();
    }

    public async Task<int> UnreadCountAsync(CancellationToken ct = default)
    {
        var uid = _user.UserId;
        return uid is null ? 0 : await _db.NotificationRecipients.CountAsync(r => r.RecipientUserId == uid && !r.IsRead, ct);
    }

    public async Task MarkReadAsync(Guid recipientId, CancellationToken ct = default)
    {
        var uid = _user.UserId;
        var r = await _db.NotificationRecipients.FirstOrDefaultAsync(x => x.Id == recipientId && x.RecipientUserId == uid, ct);
        if (r is null || r.IsRead) return;
        r.IsRead = true; r.ReadAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(CancellationToken ct = default)
    {
        var uid = _user.UserId;
        var items = await _db.NotificationRecipients.Where(x => x.RecipientUserId == uid && !x.IsRead).ToListAsync(ct);
        foreach (var r in items) { r.IsRead = true; r.ReadAtUtc = DateTime.UtcNow; }
        if (items.Count > 0) await _db.SaveChangesAsync(ct);
    }
}
