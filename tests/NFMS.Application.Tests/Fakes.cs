using Microsoft.EntityFrameworkCore;
using NFMS.Application.Abstractions;
using NFMS.Application.Features.Notifications;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Application.Tests;

public class FakeUser : ICurrentUser
{
    public bool IsAuthenticated { get; set; }
    public string? UserId { get; set; }
    public Guid? CountryId { get; set; }
    public Guid? TeamId { get; set; }
}

public static class TestDb
{
    public static NfmsDbContext Create(string name, ICurrentUser user) =>
        new(new DbContextOptionsBuilder<NfmsDbContext>().UseInMemoryDatabase(name).Options, user);
}

public class FakeAudit : IAuditService
{
    public Task LogAsync(string action, string entityType, Guid entityId, object? details = null,
        Guid? countryId = null, Guid? teamId = null, string? actorUserId = null, CancellationToken ct = default)
        => Task.CompletedTask;
}

public class FakeNotify : INotificationService
{
    public Task<NotifyResult> SendAsync(SendNotificationRequest request, CancellationToken ct = default) =>
        Task.FromResult(NotifyResult.Ok(0));
    public Task PushSystemAsync(IReadOnlyCollection<string> userIds, string title, string body,
        NotificationCategory category, NotificationPriority priority, CancellationToken ct = default) => Task.CompletedTask;
    public Task<List<InboxItem>> ListInboxAsync(int take = 100, CancellationToken ct = default) =>
        Task.FromResult(new List<InboxItem>());
    public Task<int> UnreadCountAsync(CancellationToken ct = default) => Task.FromResult(0);
    public Task MarkReadAsync(Guid recipientId, CancellationToken ct = default) => Task.CompletedTask;
    public Task MarkAllReadAsync(CancellationToken ct = default) => Task.CompletedTask;
}
