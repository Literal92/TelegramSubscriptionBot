using TelegramSubscriptionBot.Application.Options;

namespace TelegramSubscriptionBot.Worker.Configuration;

public static class BotOptionsBinder
{
    public static BotOptions BindFromEnvironment()
    {
        long? groupId = null;
        if (long.TryParse(Environment.GetEnvironmentVariable("TELEGRAM_GROUP_ID"), out var parsedGroup))
        {
            groupId = parsedGroup;
        }

        return new BotOptions
        {
            TelegramBotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN") ?? string.Empty,
            TelegramAdminIds = Environment.GetEnvironmentVariable("TELEGRAM_ADMIN_IDS") ?? string.Empty,
            TelegramGroupId = groupId,
            PostgresConnectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
                ?? "Host=localhost;Port=5432;Database=telegram_subscription_bot;Username=postgres;Password=postgres",
            GroupTimezone = Environment.GetEnvironmentVariable("GROUP_TIMEZONE") ?? "UTC",
            ReminderDays = int.TryParse(Environment.GetEnvironmentVariable("REMINDER_DAYS"), out var rd) ? rd : 5,
            WorkerIntervalSeconds = int.TryParse(Environment.GetEnvironmentVariable("WORKER_INTERVAL_SECONDS"), out var wi) ? wi : 60
        };
    }
}
