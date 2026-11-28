using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Domain.Entities;

public class Subscription
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset ExpirationDate { get; set; }
    public SubscriptionStatus Status { get; set; }
    public DateTimeOffset? ReminderSentAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int ConcurrencyStamp { get; set; }

    public User User { get; set; } = null!;
    public ManagedGroup Group { get; set; } = null!;
    public GroupMembership Membership { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
