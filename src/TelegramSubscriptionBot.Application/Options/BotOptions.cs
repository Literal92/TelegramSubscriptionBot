namespace TelegramSubscriptionBot.Application.Options;

public class BotOptions
{
    public const string SectionName = "Bot";

    public string TelegramBotToken { get; set; } = string.Empty;
    public string TelegramAdminIds { get; set; } = string.Empty;
    public long? TelegramGroupId { get; set; }
    public string PostgresConnectionString { get; set; } = string.Empty;
    public string GroupTimezone { get; set; } = "UTC";
    public int ReminderDays { get; set; } = 5;
    public int WorkerIntervalSeconds { get; set; } = 60;

    public IReadOnlyList<long> GetAdminIds()
    {
        if (string.IsNullOrWhiteSpace(TelegramAdminIds))
        {
            return Array.Empty<long>();
        }

        return TelegramAdminIds
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static value => long.TryParse(value, out var id) ? id : (long?)null)
            .Where(static id => id.HasValue)
            .Select(static id => id!.Value)
            .Distinct()
            .ToList();
    }

    public bool HasTelegramCredentials =>
        !string.IsNullOrWhiteSpace(TelegramBotToken);

    public bool IsConfigurationValid =>
        HasTelegramCredentials
        && GetAdminIds().Count > 0
        && !string.IsNullOrWhiteSpace(PostgresConnectionString);
}
