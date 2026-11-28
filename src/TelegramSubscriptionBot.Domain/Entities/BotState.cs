namespace TelegramSubscriptionBot.Domain.Entities;

public class BotState
{
    public int Id { get; set; } = 1;
    public long LastUpdateOffset { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
