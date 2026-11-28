using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Domain.Entities;

public class NotificationLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public Guid SubscriptionId { get; set; }
    public NotificationType Type { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public NotificationStatus Status { get; set; }
    public string? ErrorMessage { get; set; }

    public User User { get; set; } = null!;
    public ManagedGroup Group { get; set; } = null!;
    public Subscription Subscription { get; set; } = null!;
}
