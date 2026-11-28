using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.DTOs;

public sealed record MemberSummaryDto(
    long TelegramUserId,
    string? Username,
    string FirstName,
    string? LastName,
    DateTimeOffset JoinedAt,
    DateTimeOffset? ExpirationDate,
    SubscriptionStatus? SubscriptionStatus);

public sealed record SubscriptionStatusDto(
    long TelegramUserId,
    string DisplayName,
    MembershipStatus? MembershipStatus,
    SubscriptionStatus? SubscriptionStatus,
    DateTimeOffset? StartDate,
    DateTimeOffset? ExpirationDate,
    DateTimeOffset? ReminderSentAt,
    bool IsCurrentlyInGroup);

public sealed record PaymentHistoryItemDto(
    DateTimeOffset ConfirmedAt,
    DateTimeOffset? PreviousExpirationDate,
    DateTimeOffset NewExpirationDate,
    long ConfirmedByAdminTelegramId,
    string? Notes);

public sealed record GroupStatsDto(
    int TrackedActiveMembers,
    int ActiveSubscriptions,
    int ExpiringSubscriptions,
    int ExpiredSubscriptions,
    int? TelegramMemberCount);

public sealed record PaymentConfirmationResult(
    bool Success,
    string Message,
    DateTimeOffset? NewExpirationDate = null,
    bool CreatedNewSubscription = false);
