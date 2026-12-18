using NFMS.Application.Features.Notifications;
using NFMS.Domain.Enums;

namespace NFMS.Application.Abstractions;

public interface INotificationService
{
    Task<NotifyResult> SendAsync(SendNotificationRequest request, CancellationToken ct = default);
    Task PushSystemAsync(IReadOnlyCollection<string> userIds, string title, string body,
        NotificationCategory category, NotificationPriority priority, CancellationToken ct = default);
    Task<List<InboxItem>> ListInboxAsync(int take = 100, CancellationToken ct = default);
    Task<int> UnreadCountAsync(CancellationToken ct = default);
    Task MarkReadAsync(Guid recipientId, CancellationToken ct = default);
    Task MarkAllReadAsync(CancellationToken ct = default);
}

public interface INotificationBroadcaster
{
    IDisposable Subscribe(string userId, Action onNew);
    void Publish(string userId);
}
