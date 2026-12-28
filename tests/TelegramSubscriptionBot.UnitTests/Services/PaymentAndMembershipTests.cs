using Microsoft.Extensions.DependencyInjection;
using Moq;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Domain.Enums;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.UnitTests.Services;

public class PaymentAndMembershipTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2024, 1, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly Mock<ITelegramApi> _telegram = new();

    public PaymentAndMembershipTests()
    {
        _telegram.Setup(t => t.CanMessageUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _telegram.Setup(t => t.IsUserInChatAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _telegram.Setup(t => t.SendMessageAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _telegram.Setup(t => t.SendMessageAsync(
                It.IsAny<long>(),
                It.IsAny<string>(),
                It.IsAny<TelegramUserMention>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _telegram.Setup(t => t.BanChatMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task Duplicate_Join_Update_Does_Not_Create_Second_Subscription()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        var memberships = sp.GetRequiredService<IMembershipService>();
        var groups = sp.GetRequiredService<IManagedGroupRepository>();
        var uow = sp.GetRequiredService<IUnitOfWork>();
        var db = sp.GetRequiredService<AppDbContext>();

        await groups.SetGroupAsync(-100, "Test", _time.GetUtcNow());
        await uow.SaveChangesAsync();

        var user = new IncomingTelegramUser(42, "alice", "Alice", null);
        await memberships.HandleJoinAsync(user, -100, _time.GetUtcNow(), updateId: 1);
        await memberships.HandleJoinAsync(user, -100, _time.GetUtcNow(), updateId: 1);

        Assert.Equal(1, db.Subscriptions.Count());
        Assert.Equal(1, db.GroupMemberships.Count());
    }

    [Fact]
    public async Task Payment_Before_Expiration_Extends_From_Existing_Expiration()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 10);

        var payments = sp.GetRequiredService<IPaymentConfirmationService>();
        var result = await payments.ConfirmPaymentAsync(42, 1001, sourceUpdateId: 99, notes: null);

        Assert.True(result.Success);
        Assert.False(result.CreatedNewSubscription);
        Assert.Equal(new DateTimeOffset(2024, 3, 15, 12, 0, 0, TimeSpan.Zero), result.NewExpirationDate);
    }

    [Fact]
    public async Task Payment_After_Expiration_Creates_New_Subscription_Without_Readd()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 11);

        // Expire membership/subscription situation
        var db = sp.GetRequiredService<AppDbContext>();
        var sub = db.Subscriptions.Single();
        sub.Status = SubscriptionStatus.Expired;
        sub.ExpirationDate = _time.GetUtcNow().AddDays(-1);
        var membership = db.GroupMemberships.Single();
        membership.Status = MembershipStatus.Kicked;
        membership.LeftAt = _time.GetUtcNow().AddDays(-1);
        await db.SaveChangesAsync();

        _time.SetUtcNow(new DateTimeOffset(2024, 3, 1, 9, 0, 0, TimeSpan.Zero));
        var payments = sp.GetRequiredService<IPaymentConfirmationService>();
        var result = await payments.ConfirmPaymentAsync(42, 1001, sourceUpdateId: 100, notes: null);

        Assert.True(result.Success);
        Assert.True(result.CreatedNewSubscription);
        Assert.Contains("NOT automatically re-added", result.Message, StringComparison.OrdinalIgnoreCase);
        _telegram.Verify(
            t => t.BanChatMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Equal(2, db.Subscriptions.Count());
    }

    [Fact]
    public async Task Duplicate_Payment_Update_Is_Rejected()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 12);

        var payments = sp.GetRequiredService<IPaymentConfirmationService>();
        var first = await payments.ConfirmPaymentAsync(42, 1001, 55, null);
        var second = await payments.ConfirmPaymentAsync(42, 1001, 55, null);

        Assert.True(first.Success);
        Assert.False(second.Success);
        Assert.Contains("already processed", second.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reminder_Is_Sent_Only_Once()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 13);

        var db = sp.GetRequiredService<AppDbContext>();
        var sub = db.Subscriptions.Single();
        // Put expiration inside 5-day window
        _time.SetUtcNow(sub.ExpirationDate.AddDays(-3));
        await db.SaveChangesAsync();

        var lifecycle = sp.GetRequiredService<ISubscriptionLifecycleService>();
        await lifecycle.ProcessRemindersAsync();
        await lifecycle.ProcessRemindersAsync();

        _telegram.Verify(
            t => t.SendMessageAsync(-100, It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.NotNull(db.Subscriptions.Single().ReminderSentAt);
        Assert.Equal(SubscriptionStatus.Expiring, db.Subscriptions.Single().Status);
    }

    [Fact]
    public async Task Reminder_Without_Username_Mentions_User_By_Id()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        var memberships = sp.GetRequiredService<IMembershipService>();
        var groups = sp.GetRequiredService<IManagedGroupRepository>();
        var uow = sp.GetRequiredService<IUnitOfWork>();

        await groups.SetGroupAsync(-100, "Test", _time.GetUtcNow());
        await uow.SaveChangesAsync();
        await memberships.HandleJoinAsync(
            new IncomingTelegramUser(88, null, "mhdi", null),
            -100,
            _time.GetUtcNow(),
            updateId: 21);

        var db = sp.GetRequiredService<AppDbContext>();
        var sub = db.Subscriptions.Single();
        _time.SetUtcNow(sub.ExpirationDate.AddDays(-3));
        await db.SaveChangesAsync();

        var lifecycle = sp.GetRequiredService<ISubscriptionLifecycleService>();
        await lifecycle.ProcessRemindersAsync();

        _telegram.Verify(
            t => t.SendMessageAsync(
                -100,
                It.Is<string>(text => text.Contains("@mhdi", StringComparison.Ordinal)),
                It.Is<TelegramUserMention>(m =>
                    m.UserId == 88
                    && m.FirstName == "mhdi"
                    && m.Length == "@mhdi".Length),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _telegram.Verify(
            t => t.SendMessageAsync(-100, It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Expiration_Bans_Member_And_Marks_Expired()
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 14);

        var db = sp.GetRequiredService<AppDbContext>();
        var sub = db.Subscriptions.Single();
        _time.SetUtcNow(sub.ExpirationDate.AddMinutes(1));

        var lifecycle = sp.GetRequiredService<ISubscriptionLifecycleService>();
        await lifecycle.ProcessExpirationsAsync();

        _telegram.Verify(t => t.BanChatMemberAsync(-100, 42, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(SubscriptionStatus.Expired, db.Subscriptions.Single().Status);
        Assert.Equal(MembershipStatus.Kicked, db.GroupMemberships.Single().Status);
    }

    [Theory]
    [InlineData("administrator")]
    [InlineData("creator")]
    public async Task Expiration_Skips_Group_Administrators_Until_They_Lose_Admin_Rights(string status)
    {
        await using var sp = TestHostFactory.Create(_time, _telegram);
        await SeedJoin(sp, 42, updateId: 15);

        var db = sp.GetRequiredService<AppDbContext>();
        var sub = db.Subscriptions.Single();
        _time.SetUtcNow(sub.ExpirationDate.AddMinutes(1));

        _telegram.Setup(t => t.GetChatAdministratorsAsync(-100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new TelegramChatMemberInfo(42, "user", "User", null, status, false) });

        var lifecycle = sp.GetRequiredService<ISubscriptionLifecycleService>();
        await lifecycle.ProcessExpirationsAsync();
        await lifecycle.ProcessExpirationsAsync();

        _telegram.Verify(t => t.BanChatMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(SubscriptionStatus.Active, db.Subscriptions.Single().Status);
        Assert.Null(db.GroupMemberships.Single().LeftAt);
        Assert.Empty(db.NotificationLogs);

        _telegram.Setup(t => t.GetChatAdministratorsAsync(-100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<TelegramChatMemberInfo>());

        await lifecycle.ProcessExpirationsAsync();

        _telegram.Verify(t => t.BanChatMemberAsync(-100, 42, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(SubscriptionStatus.Expired, db.Subscriptions.Single().Status);
    }

    private static async Task SeedJoin(ServiceProvider sp, long telegramUserId, long updateId)
    {
        var memberships = sp.GetRequiredService<IMembershipService>();
        var groups = sp.GetRequiredService<IManagedGroupRepository>();
        var uow = sp.GetRequiredService<IUnitOfWork>();
        var time = sp.GetRequiredService<TimeProvider>();

        await groups.SetGroupAsync(-100, "Test", time.GetUtcNow());
        await uow.SaveChangesAsync();
        await memberships.HandleJoinAsync(
            new IncomingTelegramUser(telegramUserId, "user", "User", null),
            -100,
            time.GetUtcNow(),
            updateId);
    }
}
