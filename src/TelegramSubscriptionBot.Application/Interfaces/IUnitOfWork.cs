using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}

public interface IUserRepository
{
    Task<User?> GetByTelegramIdAsync(long telegramUserId, CancellationToken cancellationToken = default);
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<User> UpsertAsync(IncomingTelegramUser info, DateTimeOffset utcNow, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetAllTrackedAsync(CancellationToken cancellationToken = default);
}

public interface IManagedGroupRepository
{
    Task<ManagedGroup?> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<ManagedGroup?> GetByTelegramChatIdAsync(long chatId, CancellationToken cancellationToken = default);
    Task<ManagedGroup> SetGroupAsync(long chatId, string title, DateTimeOffset utcNow, CancellationToken cancellationToken = default);
}

public interface IMembershipRepository
{
    Task<GroupMembership?> GetCurrentActiveAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
    Task<GroupMembership> CreateAsync(GroupMembership membership, CancellationToken cancellationToken = default);
    Task UpdateAsync(GroupMembership membership, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GroupMembership>> GetActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken = default);
}

public interface ISubscriptionRepository
{
    Task<Subscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Subscription?> GetCurrentForMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default);
    Task<Subscription?> GetLatestForUserAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
    Task AddAsync(Subscription subscription, CancellationToken cancellationToken = default);
    Task UpdateAsync(Subscription subscription, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Subscription>> GetDueForReminderAsync(DateTimeOffset nowUtc, DateTimeOffset reminderWindowEndUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Subscription>> GetDueForExpirationAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Subscription>> GetByStatusAsync(Guid groupId, SubscriptionStatus status, CancellationToken cancellationToken = default);
    Task<int> CountByStatusAsync(Guid groupId, SubscriptionStatus status, CancellationToken cancellationToken = default);
    Task<bool> TryMarkReminderSentAsync(Guid subscriptionId, DateTimeOffset sentAt, int expectedStamp, CancellationToken cancellationToken = default);
    Task<bool> TryMarkExpiredAsync(Guid subscriptionId, int expectedStamp, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);
}

public interface IPaymentRepository
{
    Task AddAsync(Payment payment, CancellationToken cancellationToken = default);
    Task<bool> ExistsForUpdateAsync(long updateId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Payment>> GetHistoryForUserAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
}

public interface INotificationLogRepository
{
    Task AddAsync(NotificationLog log, CancellationToken cancellationToken = default);
}

public interface IProcessedUpdateRepository
{
    Task<bool> TryMarkProcessedAsync(long updateId, DateTimeOffset processedAt, CancellationToken cancellationToken = default);
    Task<bool> IsProcessedAsync(long updateId, CancellationToken cancellationToken = default);
}

public interface IBotStateRepository
{
    Task<long> GetOffsetAsync(CancellationToken cancellationToken = default);
    Task SetOffsetAsync(long offset, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);
}

public interface IGroupChatMemberRepository
{
    Task UpsertAsync(GroupChatMember member, DateTimeOffset utcNow, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GroupChatMember>> GetPresentAsync(Guid groupId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GroupChatMember>> GetUntrackedPresentAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);
    Task<int> CountPresentAsync(Guid groupId, CancellationToken cancellationToken = default);
}
