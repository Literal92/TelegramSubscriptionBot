using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TelegramSubscriptionBot.Application;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Domain.Enums;
using TelegramSubscriptionBot.Infrastructure.Persistence;
using TelegramSubscriptionBot.Infrastructure.Repositories;

namespace TelegramSubscriptionBot.IntegrationTests.Persistence;

public class PostgresIntegrationTests : IAsyncLifetime
{
    private readonly string _cs =
        Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION_STRING")
        ?? "Host=127.0.0.1;Port=5434;Database=telegram_subscription_bot_test;Username=postgres;Password=admin";

    private ServiceProvider _sp = null!;
    private FakeClock _clock = null!;
    private Mock<ITelegramApi> _telegram = null!;

    public async Task InitializeAsync()
    {
        _clock = new FakeClock(new DateTimeOffset(2024, 6, 1, 10, 0, 0, TimeSpan.Zero));
        _telegram = new Mock<ITelegramApi>();
        _telegram.Setup(t => t.CanMessageUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _telegram.Setup(t => t.IsUserInChatAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _telegram.Setup(t => t.SendMessageAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _telegram.Setup(t => t.SendMessageAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<TelegramUserMention>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _telegram.Setup(t => t.BanChatMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Options.Create(new BotOptions
        {
            TelegramAdminIds = "9001",
            GroupTimezone = "UTC",
            ReminderDays = 5,
            PostgresConnectionString = _cs
        }));
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(_telegram.Object);
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(_cs));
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
        _sp = services.BuildServiceProvider();

        var db = _sp.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_sp is not null)
        {
            await _sp.DisposeAsync();
        }
    }

    [Fact]
    public async Task Membership_Payment_And_Background_Recovery_Work_Against_Postgres()
    {
        var memberships = _sp.GetRequiredService<IMembershipService>();
        var groups = _sp.GetRequiredService<IManagedGroupRepository>();
        var payments = _sp.GetRequiredService<IPaymentConfirmationService>();
        var lifecycle = _sp.GetRequiredService<ISubscriptionLifecycleService>();
        var uow = _sp.GetRequiredService<IUnitOfWork>();
        var db = _sp.GetRequiredService<AppDbContext>();

        await groups.SetGroupAsync(-200, "Integration", _clock.GetUtcNow());
        await uow.SaveChangesAsync();

        await memberships.HandleJoinAsync(
            new IncomingTelegramUser(777, "bob", "Bob", "Builder"),
            -200,
            _clock.GetUtcNow(),
            updateId: 1001);

        Assert.Equal(1, await db.Subscriptions.CountAsync());

        var paid = await payments.ConfirmPaymentAsync(777, 9001, 2002, "month 2");
        Assert.True(paid.Success);
        Assert.Equal(1, await db.Payments.CountAsync());

        // Simulate overdue reminder after restart by moving clock near expiration.
        var sub = await db.Subscriptions.SingleAsync();
        _clock.Set(sub.ExpirationDate.AddDays(-2));
        await lifecycle.ProcessRemindersAsync();
        Assert.NotNull((await db.Subscriptions.SingleAsync()).ReminderSentAt);

        // Simulate expiration recovery after restart
        _clock.Set(sub.ExpirationDate.AddMinutes(5));
        // reload entity state
        db.ChangeTracker.Clear();
        await lifecycle.ProcessExpirationsAsync();

        var expired = await db.Subscriptions.OrderByDescending(s => s.CreatedAt).FirstAsync();
        Assert.Equal(SubscriptionStatus.Expired, expired.Status);
        _telegram.Verify(t => t.BanChatMemberAsync(-200, 777, It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now;
        public FakeClock(DateTimeOffset now) => _now = now;
        public void Set(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }
}
