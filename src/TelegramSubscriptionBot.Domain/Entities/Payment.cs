namespace TelegramSubscriptionBot.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public Guid SubscriptionId { get; set; }
    public long ConfirmedByAdminTelegramId { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
    public DateTimeOffset? PreviousExpirationDate { get; set; }
    public DateTimeOffset NewExpirationDate { get; set; }
    public string? Notes { get; set; }
    public long? SourceTelegramUpdateId { get; set; }

    public User User { get; set; } = null!;
    public ManagedGroup Group { get; set; } = null!;
    public Subscription Subscription { get; set; } = null!;
}
