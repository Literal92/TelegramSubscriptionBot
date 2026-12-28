using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.Services;

public interface ISubscriptionLifecycleService
{
    Task ProcessRemindersAsync(CancellationToken cancellationToken = default);
    Task ProcessExpirationsAsync(CancellationToken cancellationToken = default);
}

public sealed class SubscriptionLifecycleService : ISubscriptionLifecycleService
{
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IMembershipRepository _memberships;
    private readonly IManagedGroupRepository _groups;
    private readonly INotificationLogRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITelegramApi _telegram;
    private readonly IGroupTimezoneProvider _timezoneProvider;
    private readonly CalendarMonthCalculator _calendar;
    private readonly BotOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SubscriptionLifecycleService> _logger;

    public SubscriptionLifecycleService(
        ISubscriptionRepository subscriptions,
        IMembershipRepository memberships,
        IManagedGroupRepository groups,
        INotificationLogRepository notifications,
        IUnitOfWork unitOfWork,
        ITelegramApi telegram,
        IGroupTimezoneProvider timezoneProvider,
        CalendarMonthCalculator calendar,
        IOptions<BotOptions> options,
        TimeProvider timeProvider,
        ILogger<SubscriptionLifecycleService> logger)
    {
        _subscriptions = subscriptions;
        _memberships = memberships;
        _groups = groups;
        _notifications = notifications;
        _unitOfWork = unitOfWork;
        _telegram = telegram;
        _timezoneProvider = timezoneProvider;
        _calendar = calendar;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessRemindersAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var tz = _timezoneProvider.GetTimeZone();
        var reminderWindowEnd = now.AddDays(_options.ReminderDays);

        var due = await _subscriptions.GetDueForReminderAsync(now, reminderWindowEnd, cancellationToken);
        foreach (var subscription in due)
        {
            try
            {
                await ProcessSingleReminderAsync(subscription, now, tz, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed processing reminder for subscription {SubscriptionId}", subscription.Id);
            }
        }
    }

    private async Task ProcessSingleReminderAsync(
        Subscription subscription,
        DateTimeOffset now,
        TimeZoneInfo tz,
        CancellationToken cancellationToken)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var fresh = await _subscriptions.GetByIdAsync(subscription.Id, ct);
            if (fresh is null
                || fresh.ReminderSentAt is not null
                || fresh.Status != SubscriptionStatus.Active)
            {
                return;
            }

            // Ensure expiration is still within reminder window using local calendar day boundaries.
            var localNowStart = _calendar.GetStartOfLocalDayUtc(now, tz);
            var reminderBoundary = fresh.ExpirationDate.AddDays(-_options.ReminderDays);
            if (fresh.ExpirationDate <= now || reminderBoundary > localNowStart.AddDays(1))
            {
                // Still use simple window: ExpirationDate within now..now+ReminderDays already filtered by query.
            }

            var group = await _groups.GetActiveAsync(ct);
            if (group is null)
            {
                return;
            }

            var user = fresh.User;
            var dateOnly = fresh.ExpirationDate.UtcDateTime.ToString("yyyy-MM-dd");
            var (text, mention) = ReminderMessageFormatter.Build(user, dateOnly);

            try
            {
                if (mention is null)
                {
                    await _telegram.SendMessageAsync(group.TelegramChatId, text, ct);
                }
                else
                {
                    await _telegram.SendMessageAsync(group.TelegramChatId, text, mention, ct);
                }

                var marked = await _subscriptions.TryMarkReminderSentAsync(
                    fresh.Id,
                    now,
                    fresh.ConcurrencyStamp,
                    ct);

                if (!marked)
                {
                    _logger.LogWarning("Concurrent reminder update lost for {SubscriptionId}", fresh.Id);
                    return;
                }

                await _notifications.AddAsync(new NotificationLog
                {
                    Id = Guid.NewGuid(),
                    UserId = fresh.UserId,
                    GroupId = fresh.GroupId,
                    SubscriptionId = fresh.Id,
                    Type = NotificationType.ExpirationReminder,
                    SentAt = now,
                    Status = NotificationStatus.Sent
                }, ct);

                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                await _notifications.AddAsync(new NotificationLog
                {
                    Id = Guid.NewGuid(),
                    UserId = fresh.UserId,
                    GroupId = fresh.GroupId,
                    SubscriptionId = fresh.Id,
                    Type = NotificationType.ExpirationReminder,
                    SentAt = now,
                    Status = NotificationStatus.Failed,
                    ErrorMessage = ex.Message
                }, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                throw;
            }
        }, cancellationToken);
    }

    public async Task ProcessExpirationsAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var due = await _subscriptions.GetDueForExpirationAsync(now, cancellationToken);
        var administratorsByChat = new Dictionary<long, HashSet<long>>();

        foreach (var subscription in due)
        {
            try
            {
                await ProcessSingleExpirationAsync(subscription, now, administratorsByChat, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed processing expiration for subscription {SubscriptionId}", subscription.Id);
            }
        }
    }

    private async Task ProcessSingleExpirationAsync(
        Subscription subscription,
        DateTimeOffset now,
        Dictionary<long, HashSet<long>> administratorsByChat,
        CancellationToken cancellationToken)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var fresh = await _subscriptions.GetByIdAsync(subscription.Id, ct);
            if (fresh is null)
            {
                return;
            }

            if (fresh.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Expiring))
            {
                return;
            }

            if (fresh.ExpirationDate > now)
            {
                // Payment extended the subscription after the candidate was loaded.
                return;
            }

            var membership = await _memberships.GetCurrentActiveAsync(fresh.UserId, fresh.GroupId, ct);
            if (membership is null || membership.Id != fresh.MembershipId)
            {
                // Not the current membership session — mark expired without ban.
                await _subscriptions.TryMarkExpiredAsync(fresh.Id, fresh.ConcurrencyStamp, now, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            var group = await _groups.GetActiveAsync(ct);
            if (group is null)
            {
                return;
            }

            if (!administratorsByChat.TryGetValue(group.TelegramChatId, out var administrators))
            {
                var current = await _telegram.GetChatAdministratorsAsync(group.TelegramChatId, ct);
                administrators = (current ?? Array.Empty<TelegramChatMemberInfo>())
                    .Where(a => string.Equals(a.Status, "administrator", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(a.Status, "creator", StringComparison.OrdinalIgnoreCase))
                    .Select(a => a.Id)
                    .ToHashSet();
                administratorsByChat[group.TelegramChatId] = administrators;
            }

            if (administrators.Contains(fresh.User.TelegramUserId))
            {
                // Keep the membership unchanged so expiration is rechecked if the user loses admin rights.
                _logger.LogDebug(
                    "Skipping automatic removal of group administrator {TelegramUserId}",
                    fresh.User.TelegramUserId);
                return;
            }

            var inGroup = await _telegram.IsUserInChatAsync(group.TelegramChatId, fresh.User.TelegramUserId, ct);
            if (!inGroup)
            {
                membership.Status = MembershipStatus.Left;
                membership.LeftAt ??= now;
                await _memberships.UpdateAsync(membership, ct);
                await _subscriptions.TryMarkExpiredAsync(fresh.Id, fresh.ConcurrencyStamp, now, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                return;
            }

            try
            {
                await _telegram.BanChatMemberAsync(group.TelegramChatId, fresh.User.TelegramUserId, ct);
            }
            catch (Exception ex)
            {
                await _notifications.AddAsync(new NotificationLog
                {
                    Id = Guid.NewGuid(),
                    UserId = fresh.UserId,
                    GroupId = fresh.GroupId,
                    SubscriptionId = fresh.Id,
                    Type = NotificationType.MemberRemoved,
                    SentAt = now,
                    Status = NotificationStatus.Failed,
                    ErrorMessage = ex.Message
                }, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                _logger.LogError(ex, "Ban failed for user {TelegramUserId}; will retry", fresh.User.TelegramUserId);
                return;
            }

            var claimed = await _subscriptions.TryMarkExpiredAsync(fresh.Id, fresh.ConcurrencyStamp, now, ct);
            if (!claimed)
            {
                _logger.LogWarning("Lost expiration race for subscription {SubscriptionId}", fresh.Id);
                return;
            }

            membership.Status = MembershipStatus.Kicked;
            membership.LeftAt = now;
            await _memberships.UpdateAsync(membership, ct);

            await _notifications.AddAsync(new NotificationLog
            {
                Id = Guid.NewGuid(),
                UserId = fresh.UserId,
                GroupId = fresh.GroupId,
                SubscriptionId = fresh.Id,
                Type = NotificationType.MemberRemoved,
                SentAt = now,
                Status = NotificationStatus.Sent
            }, ct);

            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Removed expired member {TelegramUserId} for subscription {SubscriptionId}",
                fresh.User.TelegramUserId,
                fresh.Id);
        }, cancellationToken);
    }
}
