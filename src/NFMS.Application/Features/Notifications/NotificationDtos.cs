using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Notifications;

public record SendNotificationRequest(string Title, NotificationCategory Category,
    NotificationPriority Priority, string Body, IReadOnlyList<Guid>? PlayerIds);

public record InboxItem(Guid RecipientId, string Title, string Body, NotificationCategory Category,
    NotificationPriority Priority, string Sender, DateTime CreatedAtUtc, bool IsRead);

public record NotifyResult(bool Succeeded, string? Error, int Count)
{
    public static NotifyResult Ok(int count) => new(true, null, count);
    public static NotifyResult Fail(string error) => new(false, error, 0);
}
