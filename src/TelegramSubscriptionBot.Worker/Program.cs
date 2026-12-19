using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Infrastructure;
using TelegramSubscriptionBot.Infrastructure.Persistence;
using TelegramSubscriptionBot.Worker.BackgroundJobs;
using TelegramSubscriptionBot.Worker.Commands;
using TelegramSubscriptionBot.Worker.Configuration;
using TelegramSubscriptionBot.Worker.Handlers;

// Load .env from current or project directory without committing secrets.
var envPath = FindEnvFile();
if (envPath is not null)
{
    Env.Load(envPath);
}

var bound = BotOptionsBinder.BindFromEnvironment();
var useRealTelegram = bound.HasTelegramCredentials;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
    o.SingleLine = true;
});

builder.Services.Configure<BotOptions>(_ =>
{
    // replaced below
});
builder.Services.AddSingleton(Options.Create(bound));
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(useRealTelegram);

builder.Services.AddScoped<CommandRouter>();
builder.Services.AddScoped<UpdateDispatcher>();
builder.Services.AddScoped<ChatMemberUpdateHandler>();

builder.Services.AddScoped<ICommandHandler, StartCommandHandler>();
builder.Services.AddScoped<ICommandHandler, HelpCommandHandler>();
builder.Services.AddScoped<ICommandHandler, SetGroupCommandHandler>();
builder.Services.AddScoped<ICommandHandler, MembersCommandHandler>();
builder.Services.AddScoped<ICommandHandler, CountCommandHandler>();
builder.Services.AddScoped<ICommandHandler, StatsCommandHandler>();
builder.Services.AddScoped<ICommandHandler, ExpiringCommandHandler>();
builder.Services.AddScoped<ICommandHandler, ExpiredCommandHandler>();
builder.Services.AddScoped<ICommandHandler, PaidCommandHandler>();
builder.Services.AddScoped<ICommandHandler, StatusCommandHandler>();
builder.Services.AddScoped<ICommandHandler, HistoryCommandHandler>();
builder.Services.AddScoped<ICommandHandler, AddDaysCommandHandler>();
builder.Services.AddScoped<ICommandHandler, BanCommandHandler>();
builder.Services.AddScoped<ICommandHandler, TrackCommandHandler>();
builder.Services.AddScoped<ICommandHandler, RosterCommandHandler>();
builder.Services.AddScoped<ICommandHandler, UntrackedCommandHandler>();

builder.Services.AddHostedService<SubscriptionProcessorBackgroundService>();
builder.Services.AddHostedService<TelegramUpdatePollingService>();

var host = builder.Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
logger.LogInformation(
    "Mode: {Mode}. Admins configured: {AdminCount}. GroupId: {GroupId}. Timezone: {Timezone}",
    useRealTelegram ? "TelegramConnected" : "ConfigurationValidation",
    bound.GetAdminIds().Count,
    bound.TelegramGroupId?.ToString() ?? "(not set)",
    bound.GroupTimezone);

if (string.IsNullOrWhiteSpace(bound.PostgresConnectionString))
{
    logger.LogError("POSTGRES_CONNECTION_STRING is required.");
    return 1;
}

using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    logger.LogInformation("Applying EF Core migrations...");
    await db.Database.MigrateAsync();
    logger.LogInformation("Database migrations applied.");

    if (bound.TelegramGroupId is long configuredGroupId)
    {
        var groups = scope.ServiceProvider.GetRequiredService<TelegramSubscriptionBot.Application.Interfaces.IManagedGroupRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<TelegramSubscriptionBot.Application.Interfaces.IUnitOfWork>();
        var configured = await groups.GetByTelegramChatIdAsync(configuredGroupId);
        var active = await groups.GetActiveAsync();
        var now = DateTimeOffset.UtcNow;

        if (configured is not null)
        {
            // Group already exists — only ensure it is active. Never insert a duplicate.
            if (active is null || active.Id != configured.Id)
            {
                await groups.SetGroupAsync(configuredGroupId, configured.Title, now);
                await uow.SaveChangesAsync();
                logger.LogInformation(
                    "Activated existing managed group from TELEGRAM_GROUP_ID={GroupId}",
                    configuredGroupId);
            }
        }
        else if (active is null)
        {
            // Empty DB / no active group — first-time seed only.
            await groups.SetGroupAsync(configuredGroupId, $"Group {configuredGroupId}", now);
            await uow.SaveChangesAsync();
            logger.LogInformation("Seeded managed group from TELEGRAM_GROUP_ID={GroupId}", configuredGroupId);
        }
        else
        {
            // Active group already set (e.g. via /setgroup) and differs from .env — leave it alone.
            logger.LogWarning(
                "TELEGRAM_GROUP_ID={ConfiguredId} is not in the database. Keeping active group {ActiveId} ('{Title}'). Use /setgroup to switch.",
                configuredGroupId,
                active.TelegramChatId,
                active.Title);
        }
    }

    try
    {
        var roster = scope.ServiceProvider.GetRequiredService<TelegramSubscriptionBot.Application.Services.IGroupRosterService>();
        await roster.SeedKnownMembersAsync();
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Roster seed failed; continuing startup.");
    }
}

if (useRealTelegram)
{
    try
    {
        var api = host.Services.GetRequiredService<TelegramSubscriptionBot.Application.Interfaces.ITelegramApi>();
        var me = await api.GetMeAsync();
        if (me is null)
        {
            logger.LogError("Telegram getMe returned null — credentials may be invalid.");
        }
        else
        {
            logger.LogInformation("Telegram connectivity OK. Bot @{Username} (id {Id})", me.Username, me.Id);
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Telegram connectivity check failed. Continuing host startup.");
    }
}
else
{
    logger.LogWarning(
        "ConfigurationValidation mode: set TELEGRAM_BOT_TOKEN, TELEGRAM_ADMIN_IDS, and optionally TELEGRAM_GROUP_ID in .env");
}

await host.RunAsync();
return 0;

static string? FindEnvFile()
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, ".env");
        if (File.Exists(candidate))
        {
            return candidate;
        }

        dir = dir.Parent;
    }

    return null;
}
