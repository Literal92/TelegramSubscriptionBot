using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TelegramSubscriptionBot.Application;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Infrastructure;
using TelegramSubscriptionBot.Infrastructure.Persistence;
using TelegramSubscriptionBot.Infrastructure.Repositories;

namespace TelegramSubscriptionBot.UnitTests.Services;

internal static class TestHostFactory
{
    public static ServiceProvider Create(
        FakeTimeProvider time,
        Mock<ITelegramApi> telegram,
        BotOptions? options = null)
    {
        options ??= new BotOptions
        {
            TelegramAdminIds = "1001",
            GroupTimezone = "UTC",
            ReminderDays = 5,
            WorkerIntervalSeconds = 60,
            PostgresConnectionString = "Host=localhost;Database=unused"
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Options.Create(options));
        services.AddSingleton<TimeProvider>(time);
        services.AddSingleton(telegram.Object);
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IManagedGroupRepository, ManagedGroupRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<INotificationLogRepository, NotificationLogRepository>();
        services.AddScoped<IProcessedUpdateRepository, ProcessedUpdateRepository>();
        services.AddScoped<IBotStateRepository, BotStateRepository>();
        services.AddApplication();
        return services.BuildServiceProvider();
    }
}

internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
