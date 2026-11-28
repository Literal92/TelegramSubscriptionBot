namespace TelegramSubscriptionBot.Domain.Entities;

public class ProcessedTelegramUpdate
{
    public long UpdateId { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
}
