using TelegramSubscriptionBot.Application.DTOs;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Application.Services;

public interface ISubscriptionQueryService
{
    Task<IReadOnlyList<MemberSummaryDto>> GetMembersAsync(CancellationToken cancellationToken = default);
    Task<GroupStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MemberSummaryDto>> GetExpiringAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MemberSummaryDto>> GetExpiredAsync(CancellationToken cancellationToken = default);
    Task<SubscriptionStatusDto?> GetStatusAsync(long telegramUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PaymentHistoryItemDto>> GetHistoryAsync(long telegramUserId, CancellationToken cancellationToken = default);
    Task<int?> GetTelegramCountAsync(CancellationToken cancellationToken = default);
}

public sealed class SubscriptionQueryService : ISubscriptionQueryService
{
    private readonly IUserRepository _users;
    private readonly IManagedGroupRepository _groups;
    private readonly IMembershipRepository _memberships;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPaymentRepository _payments;
    private readonly ITelegramApi _telegram;

    public SubscriptionQueryService(
        IUserRepository users,
        IManagedGroupRepository groups,
        IMembershipRepository memberships,
        ISubscriptionRepository subscriptions,
        IPaymentRepository payments,
        ITelegramApi telegram)
    {
        _users = users;
        _groups = groups;
        _memberships = memberships;
        _subscriptions = subscriptions;
        _payments = payments;
        _telegram = telegram;
    }

    public async Task<IReadOnlyList<MemberSummaryDto>> GetMembersAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return Array.Empty<MemberSummaryDto>();
        }

        var memberships = await _memberships.GetActiveByGroupAsync(group.Id, cancellationToken);
        var results = new List<MemberSummaryDto>();
        foreach (var m in memberships)
        {
            var sub = await _subscriptions.GetCurrentForMembershipAsync(m.Id, cancellationToken);
            results.Add(new MemberSummaryDto(
                m.User.TelegramUserId,
                m.User.Username,
                m.User.FirstName,
                m.User.LastName,
                m.JoinedAt,
                sub?.ExpirationDate,
                sub?.Status));
        }

        return results.OrderBy(r => r.FirstName).ToList();
    }

    public async Task<GroupStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return new GroupStatsDto(0, 0, 0, 0, null);
        }

        var activeMembers = (await _memberships.GetActiveByGroupAsync(group.Id, cancellationToken)).Count;
        var active = await _subscriptions.CountByStatusAsync(group.Id, SubscriptionStatus.Active, cancellationToken);
        var expiring = await _subscriptions.CountByStatusAsync(group.Id, SubscriptionStatus.Expiring, cancellationToken);
        var expired = await _subscriptions.CountByStatusAsync(group.Id, SubscriptionStatus.Expired, cancellationToken);
        int? tgCount = null;
        try
        {
            tgCount = await _telegram.GetChatMemberCountAsync(group.TelegramChatId, cancellationToken);
        }
        catch
        {
            // ignored in query path
        }

        return new GroupStatsDto(activeMembers, active, expiring, expired, tgCount);
    }

    public async Task<IReadOnlyList<MemberSummaryDto>> GetExpiringAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return Array.Empty<MemberSummaryDto>();
        }

        var subs = await _subscriptions.GetByStatusAsync(group.Id, SubscriptionStatus.Expiring, cancellationToken);
        return Map(subs);
    }

    public async Task<IReadOnlyList<MemberSummaryDto>> GetExpiredAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return Array.Empty<MemberSummaryDto>();
        }

        var subs = await _subscriptions.GetByStatusAsync(group.Id, SubscriptionStatus.Expired, cancellationToken);
        return Map(subs);
    }

    public async Task<SubscriptionStatusDto?> GetStatusAsync(long telegramUserId, CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        var user = await _users.GetByTelegramIdAsync(telegramUserId, cancellationToken);
        if (group is null || user is null)
        {
            return null;
        }

        var membership = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, cancellationToken);
        var sub = membership is null
            ? await _subscriptions.GetLatestForUserAsync(user.Id, group.Id, cancellationToken)
            : await _subscriptions.GetCurrentForMembershipAsync(membership.Id, cancellationToken)
              ?? await _subscriptions.GetLatestForUserAsync(user.Id, group.Id, cancellationToken);

        var display = string.IsNullOrWhiteSpace(user.Username)
            ? $"{user.FirstName} {user.LastName}".Trim()
            : $"@{user.Username}";

        return new SubscriptionStatusDto(
            user.TelegramUserId,
            display,
            membership?.Status,
            sub?.Status,
            sub?.StartDate,
            sub?.ExpirationDate,
            sub?.ReminderSentAt,
            membership is not null);
    }

    public async Task<IReadOnlyList<PaymentHistoryItemDto>> GetHistoryAsync(
        long telegramUserId,
        CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        var user = await _users.GetByTelegramIdAsync(telegramUserId, cancellationToken);
        if (group is null || user is null)
        {
            return Array.Empty<PaymentHistoryItemDto>();
        }

        var payments = await _payments.GetHistoryForUserAsync(user.Id, group.Id, cancellationToken);
        return payments
            .Select(p => new PaymentHistoryItemDto(
                p.ConfirmedAt,
                p.PreviousExpirationDate,
                p.NewExpirationDate,
                p.ConfirmedByAdminTelegramId,
                p.Notes))
            .ToList();
    }

    public async Task<int?> GetTelegramCountAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return null;
        }

        return await _telegram.GetChatMemberCountAsync(group.TelegramChatId, cancellationToken);
    }

    private static IReadOnlyList<MemberSummaryDto> Map(IReadOnlyList<Domain.Entities.Subscription> subs) =>
        subs.Select(s => new MemberSummaryDto(
            s.User.TelegramUserId,
            s.User.Username,
            s.User.FirstName,
            s.User.LastName,
            s.Membership.JoinedAt,
            s.ExpirationDate,
            s.Status)).ToList();
}
