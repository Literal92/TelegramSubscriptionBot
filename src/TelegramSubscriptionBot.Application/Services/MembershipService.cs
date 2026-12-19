using Microsoft.Extensions.Logging;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.Services;

public interface IMembershipService
{
    Task HandleJoinAsync(IncomingTelegramUser user, long chatId, DateTimeOffset joinedAt, long updateId, CancellationToken cancellationToken = default);
    Task HandleLeaveAsync(IncomingTelegramUser user, long chatId, DateTimeOffset leftAt, MembershipStatus leaveStatus, long updateId, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> TrackUserManuallyAsync(IncomingTelegramUser user, CancellationToken cancellationToken = default);
}

public sealed class MembershipService : IMembershipService
{
    private readonly IUserRepository _users;
    private readonly IManagedGroupRepository _groups;
    private readonly IMembershipRepository _memberships;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IProcessedUpdateRepository _processedUpdates;
    private readonly IUnitOfWork _unitOfWork;
    private readonly CalendarMonthCalculator _calendar;
    private readonly IGroupTimezoneProvider _timezoneProvider;
    private readonly TimeProvider _timeProvider;
    private readonly IAdminAuthorizationService _admins;
    private readonly ILogger<MembershipService> _logger;

    public MembershipService(
        IUserRepository users,
        IManagedGroupRepository groups,
        IMembershipRepository memberships,
        ISubscriptionRepository subscriptions,
        IProcessedUpdateRepository processedUpdates,
        IUnitOfWork unitOfWork,
        CalendarMonthCalculator calendar,
        IGroupTimezoneProvider timezoneProvider,
        TimeProvider timeProvider,
        IAdminAuthorizationService admins,
        ILogger<MembershipService> logger)
    {
        _users = users;
        _groups = groups;
        _memberships = memberships;
        _subscriptions = subscriptions;
        _processedUpdates = processedUpdates;
        _unitOfWork = unitOfWork;
        _calendar = calendar;
        _timezoneProvider = timezoneProvider;
        _timeProvider = timeProvider;
        _admins = admins;
        _logger = logger;
    }

    public async Task HandleJoinAsync(
        IncomingTelegramUser userInfo,
        long chatId,
        DateTimeOffset joinedAt,
        long updateId,
        CancellationToken cancellationToken = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (!await _processedUpdates.TryMarkProcessedAsync(updateId, _timeProvider.GetUtcNow(), ct))
            {
                _logger.LogInformation("Skipping duplicate join update {UpdateId}", updateId);
                return;
            }

            var group = await _groups.GetByTelegramChatIdAsync(chatId, ct)
                ?? await _groups.GetActiveAsync(ct);

            if (group is null || group.TelegramChatId != chatId)
            {
                _logger.LogWarning("Join ignored for unmanaged chat {ChatId}", chatId);
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            // TELEGRAM_ADMIN_IDS are operators, not paying members — never create a subscription.
            if (_admins.IsAdmin(userInfo.Id))
            {
                _logger.LogInformation(
                    "Skipping subscription tracking for configured admin {TelegramUserId}",
                    userInfo.Id);
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            var user = await _users.UpsertAsync(userInfo, _timeProvider.GetUtcNow(), ct);
            var existing = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, ct);
            if (existing is not null)
            {
                _logger.LogInformation(
                    "User {TelegramUserId} already has active membership {MembershipId}",
                    user.TelegramUserId,
                    existing.Id);
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            var membership = new GroupMembership
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                JoinedAt = joinedAt.ToUniversalTime(),
                Status = MembershipStatus.Active,
                CreatedAt = _timeProvider.GetUtcNow()
            };
            await _memberships.CreateAsync(membership, ct);

            var start = membership.JoinedAt;
            var expiration = _calendar.AddCalendarMonths(start, 1, _timezoneProvider.GetTimeZone());
            var subscription = new Subscription
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                MembershipId = membership.Id,
                StartDate = start,
                ExpirationDate = expiration,
                Status = SubscriptionStatus.Active,
                CreatedAt = _timeProvider.GetUtcNow(),
                UpdatedAt = _timeProvider.GetUtcNow()
            };
            await _subscriptions.AddAsync(subscription, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Created membership and subscription for user {TelegramUserId}, expires {Expiration}",
                user.TelegramUserId,
                expiration);
        }, cancellationToken);
    }

    public async Task<(bool Success, string Message)> TrackUserManuallyAsync(
        IncomingTelegramUser userInfo,
        CancellationToken cancellationToken = default)
    {
        string message = "Tracking failed.";
        var success = false;

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var group = await _groups.GetActiveAsync(ct);
            if (group is null)
            {
                message = "No managed group is configured. Use /setgroup first.";
                return;
            }

            if (_admins.IsAdmin(userInfo.Id))
            {
                message =
                    $"User {userInfo.Id} is in TELEGRAM_ADMIN_IDS and must not be subscription-tracked.";
                return;
            }

            var user = await _users.UpsertAsync(userInfo, _timeProvider.GetUtcNow(), ct);
            var existing = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, ct);
            if (existing is not null)
            {
                message = $"User {user.TelegramUserId} is already tracked with an active membership.";
                success = true;
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            var now = _timeProvider.GetUtcNow();
            var membership = new GroupMembership
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                JoinedAt = now,
                Status = MembershipStatus.Active,
                CreatedAt = now
            };
            await _memberships.CreateAsync(membership, ct);

            var expiration = _calendar.AddCalendarMonths(now, 1, _timezoneProvider.GetTimeZone());
            await _subscriptions.AddAsync(new Subscription
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                MembershipId = membership.Id,
                StartDate = now,
                ExpirationDate = expiration,
                Status = SubscriptionStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            }, ct);

            await _unitOfWork.SaveChangesAsync(ct);
            success = true;
            message =
                $"Tracked user {user.TelegramUserId} ({user.FirstName}). Subscription until {expiration:yyyy-MM-dd}.";
            _logger.LogInformation(
                "Manually tracked user {TelegramUserId}, expires {Expiration}",
                user.TelegramUserId,
                expiration);
        }, cancellationToken);

        return (success, message);
    }

    public async Task HandleLeaveAsync(
        IncomingTelegramUser userInfo,
        long chatId,
        DateTimeOffset leftAt,
        MembershipStatus leaveStatus,
        long updateId,
        CancellationToken cancellationToken = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (!await _processedUpdates.TryMarkProcessedAsync(updateId, _timeProvider.GetUtcNow(), ct))
            {
                _logger.LogInformation("Skipping duplicate leave update {UpdateId}", updateId);
                return;
            }

            var group = await _groups.GetByTelegramChatIdAsync(chatId, ct)
                ?? await _groups.GetActiveAsync(ct);

            if (group is null || group.TelegramChatId != chatId)
            {
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            var user = await _users.UpsertAsync(userInfo, _timeProvider.GetUtcNow(), ct);
            var membership = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, ct);
            if (membership is null)
            {
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            membership.Status = leaveStatus;
            membership.LeftAt = leftAt.ToUniversalTime();
            await _memberships.UpdateAsync(membership, ct);

            var subscription = await _subscriptions.GetCurrentForMembershipAsync(membership.Id, ct);
            if (subscription is not null
                && subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Expiring)
            {
                subscription.Status = SubscriptionStatus.Cancelled;
                subscription.UpdatedAt = _timeProvider.GetUtcNow();
                await _subscriptions.UpdateAsync(subscription, ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);
    }
}
