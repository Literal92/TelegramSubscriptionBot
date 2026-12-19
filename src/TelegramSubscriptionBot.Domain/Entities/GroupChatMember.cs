namespace TelegramSubscriptionBot.Domain.Entities;

/// <summary>
/// Roster of every chat member the bot has observed (subscription tracking is separate).
/// Bot API cannot dump the full member list; rows accumulate via chat_member events, admins sync, and seed.
/// </summary>
public class GroupChatMember
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public long TelegramUserId { get; set; }
    public string? Username { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string? LastName { get; set; }
    public string TelegramStatus { get; set; } = "member";
    public bool IsBot { get; set; }
    public bool IsPresent { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ManagedGroup Group { get; set; } = null!;
}
