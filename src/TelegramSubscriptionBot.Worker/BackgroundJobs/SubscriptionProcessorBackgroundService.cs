using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.Worker.BackgroundJobs;

public sealed class SubscriptionProcessorBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BotOptions _options;
    private readonly ILogger<SubscriptionProcessorBackgroundService> _logger;

    public SubscriptionProcessorBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<BotOptions> options,
        ILogger<SubscriptionProcessorBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.WorkerIntervalSeconds));
        _logger.LogInformation(
            "Subscription processor started. Interval={IntervalSeconds}s ReminderDays={ReminderDays}",
            interval.TotalSeconds,
            _options.ReminderDays);

        // Small startup delay so migrations/host settle.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var lifecycle = scope.ServiceProvider.GetRequiredService<ISubscriptionLifecycleService>();
                await lifecycle.ProcessRemindersAsync(stoppingToken);
                await lifecycle.ProcessExpirationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Subscription processor iteration failed");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Subscription processor stopped");
    }
}
