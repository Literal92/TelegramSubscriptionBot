using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class SubscriptionRepository : ISubscriptionRepository
{
    private readonly AppDbContext _db;

    public SubscriptionRepository(AppDbContext db) => _db = db;

    public Task<Subscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Membership)
            .Include(s => s.Group)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<Subscription?> GetCurrentForMembershipAsync(
        Guid membershipId,
        CancellationToken cancellationToken = default) =>
        _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Membership)
            .Where(s => s.MembershipId == membershipId)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Subscription?> GetLatestForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Membership)
            .Where(s => s.UserId == userId && s.GroupId == groupId)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
        _db.Subscriptions.Add(subscription);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
        _db.Subscriptions.Update(subscription);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Subscription>> GetDueForReminderAsync(
        DateTimeOffset nowUtc,
        DateTimeOffset reminderWindowEndUtc,
        CancellationToken cancellationToken = default) =>
        await _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Group)
            .Include(s => s.Membership)
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.ReminderSentAt == null
                && s.ExpirationDate > nowUtc
                && s.ExpirationDate <= reminderWindowEndUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Subscription>> GetDueForExpirationAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        await _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Group)
            .Include(s => s.Membership)
            .Where(s =>
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Expiring)
                && s.ExpirationDate <= nowUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Subscription>> GetByStatusAsync(
        Guid groupId,
        SubscriptionStatus status,
        CancellationToken cancellationToken = default) =>
        await _db.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Membership)
            .Where(s => s.GroupId == groupId && s.Status == status)
            .OrderBy(s => s.ExpirationDate)
            .ToListAsync(cancellationToken);

    public Task<int> CountByStatusAsync(
        Guid groupId,
        SubscriptionStatus status,
        CancellationToken cancellationToken = default) =>
        _db.Subscriptions.CountAsync(s => s.GroupId == groupId && s.Status == status, cancellationToken);

    public async Task<bool> TryMarkReminderSentAsync(
        Guid subscriptionId,
        DateTimeOffset sentAt,
        int expectedStamp,
        CancellationToken cancellationToken = default)
    {
        var subscription = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken);

        if (subscription is null
            || subscription.ConcurrencyStamp != expectedStamp
            || subscription.ReminderSentAt is not null
            || subscription.Status != SubscriptionStatus.Active)
        {
            return false;
        }

        subscription.ReminderSentAt = sentAt;
        subscription.Status = SubscriptionStatus.Expiring;
        subscription.UpdatedAt = sentAt;
        subscription.ConcurrencyStamp = expectedStamp + 1;
        return true;
    }

    public async Task<bool> TryMarkExpiredAsync(
        Guid subscriptionId,
        int expectedStamp,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        var subscription = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken);

        if (subscription is null
            || subscription.ConcurrencyStamp != expectedStamp
            || subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Expiring))
        {
            return false;
        }

        subscription.Status = SubscriptionStatus.Expired;
        subscription.UpdatedAt = updatedAt;
        subscription.ConcurrencyStamp = expectedStamp + 1;
        return true;
    }
}
