namespace TelegramSubscriptionBot.Domain.Entities;

public class ManagedGroup
{
    public Guid Id { get; set; }
    public long TelegramChatId { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<GroupMembership> Memberships { get; set; } = new List<GroupMembership>();
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}
