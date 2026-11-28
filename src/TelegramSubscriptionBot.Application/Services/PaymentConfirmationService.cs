using Microsoft.Extensions.Logging;
using TelegramSubscriptionBot.Application.DTOs;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.Services;

public interface IPaymentConfirmationService
{
    Task<PaymentConfirmationResult> ConfirmPaymentAsync(
        long targetTelegramUserId,
        long adminTelegramUserId,
        long? sourceUpdateId,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<PaymentConfirmationResult> AddDaysAsync(
        long targetTelegramUserId,
        long adminTelegramUserId,
        int days,
        CancellationToken cancellationToken = default);
}

public sealed class PaymentConfirmationService : IPaymentConfirmationService
{
    private readonly IUserRepository _users;
    private readonly IManagedGroupRepository _groups;
    private readonly IMembershipRepository _memberships;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPaymentRepository _payments;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITelegramApi _telegram;
    private readonly CalendarMonthCalculator _calendar;
    private readonly IGroupTimezoneProvider _timezoneProvider;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentConfirmationService> _logger;

    public PaymentConfirmationService(
        IUserRepository users,
        IManagedGroupRepository groups,
        IMembershipRepository memberships,
        ISubscriptionRepository subscriptions,
        IPaymentRepository payments,
        IUnitOfWork unitOfWork,
        ITelegramApi telegram,
        CalendarMonthCalculator calendar,
        IGroupTimezoneProvider timezoneProvider,
        TimeProvider timeProvider,
        ILogger<PaymentConfirmationService> logger)
    {
        _users = users;
        _groups = groups;
        _memberships = memberships;
        _subscriptions = subscriptions;
        _payments = payments;
        _unitOfWork = unitOfWork;
        _telegram = telegram;
        _calendar = calendar;
        _timezoneProvider = timezoneProvider;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PaymentConfirmationResult> ConfirmPaymentAsync(
        long targetTelegramUserId,
        long adminTelegramUserId,
        long? sourceUpdateId,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        PaymentConfirmationResult? result = null;

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (sourceUpdateId.HasValue
                && await _payments.ExistsForUpdateAsync(sourceUpdateId.Value, ct))
            {
                result = new PaymentConfirmationResult(false, "This payment confirmation was already processed.");
                return;
            }

            var group = await _groups.GetActiveAsync(ct);
            if (group is null)
            {
                result = new PaymentConfirmationResult(false, "No managed group is configured. Use /setgroup first.");
                return;
            }

            var user = await _users.GetByTelegramIdAsync(targetTelegramUserId, ct);
            if (user is null)
            {
                result = new PaymentConfirmationResult(false, $"User {targetTelegramUserId} is not tracked yet.");
                return;
            }

            var now = _timeProvider.GetUtcNow();
            var tz = _timezoneProvider.GetTimeZone();
            var membership = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, ct);
            var current = membership is null
                ? await _subscriptions.GetLatestForUserAsync(user.Id, group.Id, ct)
                : await _subscriptions.GetCurrentForMembershipAsync(membership.Id, ct)
                  ?? await _subscriptions.GetLatestForUserAsync(user.Id, group.Id, ct);

            if (current is null && membership is null)
            {
                result = new PaymentConfirmationResult(
                    false,
                    "No membership or subscription history found for this user.");
                return;
            }

            DateTimeOffset? previousExpiration;
            DateTimeOffset newExpiration;
            Subscription subscription;
            var createdNew = false;

            var stillActive = current is not null
                && current.Status is SubscriptionStatus.Active or SubscriptionStatus.Expiring
                && current.ExpirationDate > now;

            if (stillActive)
            {
                previousExpiration = current!.ExpirationDate;
                newExpiration = _calendar.AddCalendarMonths(current.ExpirationDate, 1, tz);
                current.ExpirationDate = newExpiration;
                current.Status = SubscriptionStatus.Active;
                current.ReminderSentAt = null;
                current.UpdatedAt = now;
                current.ConcurrencyStamp++;
                await _subscriptions.UpdateAsync(current, ct);
                subscription = current;
            }
            else
            {
                // Expired (or missing active): new subscription from confirmation time.
                // IMPORTANT: do NOT re-add the member to the Telegram group.
                previousExpiration = current?.ExpirationDate;
                newExpiration = _calendar.AddCalendarMonths(now, 1, tz);
                var membershipId = membership?.Id ?? current!.MembershipId;

                if (current is not null
                    && current.Status is SubscriptionStatus.Active or SubscriptionStatus.Expiring)
                {
                    current.Status = SubscriptionStatus.Expired;
                    current.UpdatedAt = now;
                    current.ConcurrencyStamp++;
                    await _subscriptions.UpdateAsync(current, ct);
                }

                subscription = new Subscription
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    GroupId = group.Id,
                    MembershipId = membershipId,
                    StartDate = now,
                    ExpirationDate = newExpiration,
                    Status = SubscriptionStatus.Active,
                    ReminderSentAt = null,
                    CreatedAt = now,
                    UpdatedAt = now,
                    ConcurrencyStamp = 0
                };
                await _subscriptions.AddAsync(subscription, ct);
                createdNew = true;
            }

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                SubscriptionId = subscription.Id,
                ConfirmedByAdminTelegramId = adminTelegramUserId,
                ConfirmedAt = now,
                PreviousExpirationDate = previousExpiration,
                NewExpirationDate = newExpiration,
                Notes = notes,
                SourceTelegramUpdateId = sourceUpdateId
            };
            await _payments.AddAsync(payment, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var notReaddedNote = createdNew && membership is null
                ? " User was NOT automatically re-added to the group; an administrator must invite them manually."
                : string.Empty;

            result = new PaymentConfirmationResult(
                true,
                createdNew
                    ? $"New subscription created until {newExpiration:u}.{notReaddedNote}"
                    : $"Subscription extended until {newExpiration:u}.",
                newExpiration,
                createdNew);

            _logger.LogInformation(
                "Payment confirmed for {TelegramUserId} by admin {AdminId}. New expiration {Expiration}",
                targetTelegramUserId,
                adminTelegramUserId,
                newExpiration);
        }, cancellationToken);

        if (result is { Success: true })
        {
            try
            {
                if (await _telegram.CanMessageUserAsync(targetTelegramUserId, cancellationToken))
                {
                    await _telegram.SendMessageAsync(
                        targetTelegramUserId,
                        $"Your payment was confirmed. Subscription is valid until {result.NewExpirationDate:u} (UTC).",
                        cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not notify user {TelegramUserId} privately", targetTelegramUserId);
            }
        }

        return result ?? new PaymentConfirmationResult(false, "Payment confirmation failed unexpectedly.");
    }

    public async Task<PaymentConfirmationResult> AddDaysAsync(
        long targetTelegramUserId,
        long adminTelegramUserId,
        int days,
        CancellationToken cancellationToken = default)
    {
        if (days == 0)
        {
            return new PaymentConfirmationResult(false, "DAYS must be a non-zero integer.");
        }

        PaymentConfirmationResult? result = null;

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var group = await _groups.GetActiveAsync(ct);
            if (group is null)
            {
                result = new PaymentConfirmationResult(false, "No managed group is configured.");
                return;
            }

            var user = await _users.GetByTelegramIdAsync(targetTelegramUserId, ct);
            if (user is null)
            {
                result = new PaymentConfirmationResult(false, $"User {targetTelegramUserId} is not tracked yet.");
                return;
            }

            var membership = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, ct);
            var subscription = membership is null
                ? null
                : await _subscriptions.GetCurrentForMembershipAsync(membership.Id, ct);

            if (subscription is null
                || subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Expiring))
            {
                result = new PaymentConfirmationResult(false, "No active subscription to adjust.");
                return;
            }

            var now = _timeProvider.GetUtcNow();
            var previous = subscription.ExpirationDate;
            subscription.ExpirationDate = previous.AddDays(days);
            subscription.ReminderSentAt = null;
            subscription.Status = SubscriptionStatus.Active;
            subscription.UpdatedAt = now;
            subscription.ConcurrencyStamp++;
            await _subscriptions.UpdateAsync(subscription, ct);

            await _payments.AddAsync(new Payment
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GroupId = group.Id,
                SubscriptionId = subscription.Id,
                ConfirmedByAdminTelegramId = adminTelegramUserId,
                ConfirmedAt = now,
                PreviousExpirationDate = previous,
                NewExpirationDate = subscription.ExpirationDate,
                Notes = $"Manual adjustment: {days} day(s)"
            }, ct);

            await _unitOfWork.SaveChangesAsync(ct);
            result = new PaymentConfirmationResult(
                true,
                $"Expiration adjusted by {days} day(s) to {subscription.ExpirationDate:u}.",
                subscription.ExpirationDate);
        }, cancellationToken);

        return result ?? new PaymentConfirmationResult(false, "Add days failed unexpectedly.");
    }
}
