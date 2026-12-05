using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class Notification : BaseEntity, ITeamScoped
{
    public Guid TeamId { get; set; }
    public string SenderUserId { get; set; } = default!;   // coach, or "system"
    public string Title { get; set; } = default!;
    public NotificationCategory Category { get; set; }
    public NotificationPriority Priority { get; set; }
    public string Body { get; set; } = default!;
    public ICollection<NotificationRecipient> Recipients { get; set; } = new List<NotificationRecipient>();
}

public class NotificationRecipient : BaseEntity
{
    public Guid NotificationId { get; set; }
    public Notification Notification { get; set; } = default!;
    public string RecipientUserId { get; set; } = default!; // player, or Match Data Worker
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}