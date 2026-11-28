using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Worker.Handlers;

namespace TelegramSubscriptionBot.Worker.BackgroundJobs;

public sealed class TelegramUpdatePollingService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IServiceProvider _root;
    private readonly BotOptions _options;
    private readonly ILogger<TelegramUpdatePollingService> _logger;

    public TelegramUpdatePollingService(
        IServiceScopeFactory scopeFactory,
        IServiceProvider root,
        IOptions<BotOptions> options,
        ILogger<TelegramUpdatePollingService> logger)
    {
        _scopeFactory = scopeFactory;
        _root = root;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var client = _root.GetService<ITelegramBotClient>();
        if (!_options.HasTelegramCredentials || client is null)
        {
            _logger.LogWarning(
                "TelegramUpdatePollingService running in ConfigurationValidation mode. " +
                "TELEGRAM_BOT_TOKEN is missing — no Telegram API requests will be made.");
            try
            {
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
            }

            return;
        }

        _logger.LogInformation("Starting Telegram long polling with allowed_updates=message,chat_member,my_chat_member");

        long offset;
        using (var scope = _scopeFactory.CreateScope())
        {
            var botState = scope.ServiceProvider.GetRequiredService<IBotStateRepository>();
            offset = await botState.GetOffsetAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int? requestOffset = offset <= 0 ? null : (int)offset;
                var updates = await client.GetUpdates(
                    offset: requestOffset,
                    timeout: 30,
                    allowedUpdates:
                    [
                        UpdateType.Message,
                        UpdateType.ChatMember,
                        UpdateType.MyChatMember
                    ],
                    cancellationToken: stoppingToken);

                foreach (var update in updates)
                {
                    using var updateScope = _scopeFactory.CreateScope();
                    var dispatcher = updateScope.ServiceProvider.GetRequiredService<UpdateDispatcher>();
                    try
                    {
                        await dispatcher.DispatchAsync(update, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed processing update {UpdateId}", update.Id);
                    }

                    offset = update.Id + 1;
                    var stateRepo = updateScope.ServiceProvider.GetRequiredService<IBotStateRepository>();
                    var stateUow = updateScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    await stateRepo.SetOffsetAsync(offset, DateTimeOffset.UtcNow, stoppingToken);
                    await stateUow.SaveChangesAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Long polling loop error; backing off");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        _logger.LogInformation("Telegram long polling stopped");
    }
}
