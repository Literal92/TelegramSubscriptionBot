using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Worker.Commands;

public sealed class SetGroupCommandHandler : ICommandHandler
{
    private readonly IManagedGroupRepository _groups;
    private readonly IUnitOfWork _uow;
    private readonly ITelegramApi _telegram;
    private readonly TimeProvider _time;

    public SetGroupCommandHandler(
        IManagedGroupRepository groups,
        IUnitOfWork uow,
        ITelegramApi telegram,
        TimeProvider time)
    {
        _groups = groups;
        _uow = uow;
        _telegram = telegram;
        _time = time;
    }

    public string Command => "/setgroup";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        long chatId;
        if (context.Args.Length > 0 && long.TryParse(context.Args[0], out var argId))
        {
            chatId = argId;
        }
        else if (context.ChatId < 0)
        {
            chatId = context.ChatId;
        }
        else
        {
            await _telegram.SendMessageAsync(
                context.ChatId,
                "Usage: /setgroup [CHAT_ID]. Run inside the group, or pass the numeric chat id.",
                cancellationToken);
            return;
        }

        var title = await _telegram.GetChatTitleAsync(chatId, cancellationToken) ?? $"Group {chatId}";
        await _groups.SetGroupAsync(chatId, title, _time.GetUtcNow(), cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        await _telegram.SendMessageAsync(
            context.ChatId,
            $"Managed group set to '{title}' ({chatId}). Membership tracking begins from now.",
            cancellationToken);
    }
}

public sealed class MembersCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly ITelegramApi _telegram;

    public MembersCommandHandler(ISubscriptionQueryService queries, ITelegramApi telegram)
    {
        _queries = queries;
        _telegram = telegram;
    }

    public string Command => "/members";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var members = await _queries.GetMembersAsync(cancellationToken);
        if (members.Count == 0)
        {
            await _telegram.SendMessageAsync(context.ChatId, "No tracked active members.", cancellationToken);
            return;
        }

        var lines = members.Take(50).Select(m =>
            $"- {m.FirstName} {(string.IsNullOrWhiteSpace(m.Username) ? "" : "@" + m.Username)} ({m.TelegramUserId}) exp {m.ExpirationDate:u} [{m.SubscriptionStatus}]");
        var text = $"Tracked members ({members.Count}):\n" + string.Join('\n', lines);
        if (members.Count > 50)
        {
            text += "\n...truncated";
        }

        await _telegram.SendMessageAsync(context.ChatId, text, cancellationToken);
    }
}

public sealed class CountCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly ITelegramApi _telegram;

    public CountCommandHandler(ISubscriptionQueryService queries, ITelegramApi telegram)
    {
        _queries = queries;
        _telegram = telegram;
    }

    public string Command => "/count";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var members = await _queries.GetMembersAsync(cancellationToken);
        int? tg = null;
        try
        {
            tg = await _queries.GetTelegramCountAsync(cancellationToken);
        }
        catch
        {
            // ignore
        }

        await _telegram.SendMessageAsync(
            context.ChatId,
            $"Tracked active members: {members.Count}\nTelegram GetChatMemberCount: {(tg?.ToString() ?? "n/a")}",
            cancellationToken);
    }
}

public sealed class StatsCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly ITelegramApi _telegram;

    public StatsCommandHandler(ISubscriptionQueryService queries, ITelegramApi telegram)
    {
        _queries = queries;
        _telegram = telegram;
    }

    public string Command => "/stats";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var s = await _queries.GetStatsAsync(cancellationToken);
        await _telegram.SendMessageAsync(
            context.ChatId,
            $"""
             Stats:
             Tracked active members: {s.TrackedActiveMembers}
             Active subscriptions: {s.ActiveSubscriptions}
             Expiring: {s.ExpiringSubscriptions}
             Expired: {s.ExpiredSubscriptions}
             Telegram member count: {s.TelegramMemberCount?.ToString() ?? "n/a"}
             """,
            cancellationToken);
    }
}

public sealed class ExpiringCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly ITelegramApi _telegram;

    public ExpiringCommandHandler(ISubscriptionQueryService queries, ITelegramApi telegram)
    {
        _queries = queries;
        _telegram = telegram;
    }

    public string Command => "/expiring";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var list = await _queries.GetExpiringAsync(cancellationToken);
        await SendList(context.ChatId, "Expiring", list, _telegram, cancellationToken);
    }

    internal static async Task SendList(
        long chatId,
        string title,
        IReadOnlyList<Application.DTOs.MemberSummaryDto> list,
        ITelegramApi telegram,
        CancellationToken cancellationToken)
    {
        if (list.Count == 0)
        {
            await telegram.SendMessageAsync(chatId, $"{title}: none.", cancellationToken);
            return;
        }

        var lines = list.Select(m =>
            $"- {m.FirstName} ({m.TelegramUserId}) exp {m.ExpirationDate:u}");
        await telegram.SendMessageAsync(chatId, $"{title} ({list.Count}):\n" + string.Join('\n', lines), cancellationToken);
    }
}

public sealed class ExpiredCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly ITelegramApi _telegram;

    public ExpiredCommandHandler(ISubscriptionQueryService queries, ITelegramApi telegram)
    {
        _queries = queries;
        _telegram = telegram;
    }

    public string Command => "/expired";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var list = await _queries.GetExpiredAsync(cancellationToken);
        await ExpiringCommandHandler.SendList(context.ChatId, "Expired", list, _telegram, cancellationToken);
    }
}

public sealed class PaidCommandHandler : ICommandHandler
{
    private readonly IPaymentConfirmationService _payments;
    private readonly IUserResolutionService _resolver;
    private readonly ITelegramApi _telegram;

    public PaidCommandHandler(
        IPaymentConfirmationService payments,
        IUserResolutionService resolver,
        ITelegramApi telegram)
    {
        _payments = payments;
        _resolver = resolver;
        _telegram = telegram;
    }

    public string Command => "/paid";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Args.Length < 1)
        {
            await _telegram.SendMessageAsync(context.ChatId, "Usage: /paid USER_ID", cancellationToken);
            return;
        }

        var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
        if (!ok)
        {
            await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
            return;
        }

        var result = await _payments.ConfirmPaymentAsync(
            userId,
            context.FromUserId,
            context.UpdateId,
            notes: null,
            cancellationToken);

        await _telegram.SendMessageAsync(context.ChatId, result.Message, cancellationToken);
    }
}

public sealed class StatusCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly IUserResolutionService _resolver;
    private readonly IAdminAuthorizationService _auth;
    private readonly ITelegramApi _telegram;

    public StatusCommandHandler(
        ISubscriptionQueryService queries,
        IUserResolutionService resolver,
        IAdminAuthorizationService auth,
        ITelegramApi telegram)
    {
        _queries = queries;
        _resolver = resolver;
        _auth = auth;
        _telegram = telegram;
    }

    public string Command => "/status";
    public bool AdminOnly => false;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        long targetId = context.FromUserId;
        if (context.Args.Length > 0)
        {
            if (!_auth.IsAdmin(context.FromUserId))
            {
                await _telegram.SendMessageAsync(context.ChatId, "Only admins can query other users.", cancellationToken);
                return;
            }

            var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
            if (!ok)
            {
                await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
                return;
            }

            targetId = userId;
        }

        var status = await _queries.GetStatusAsync(targetId, cancellationToken);
        if (status is null)
        {
            await _telegram.SendMessageAsync(context.ChatId, "No status found for that user.", cancellationToken);
            return;
        }

        await _telegram.SendMessageAsync(
            context.ChatId,
            $"""
             Status for {status.DisplayName} ({status.TelegramUserId}):
             In group: {status.IsCurrentlyInGroup}
             Membership: {status.MembershipStatus?.ToString() ?? "n/a"}
             Subscription: {status.SubscriptionStatus?.ToString() ?? "n/a"}
             Start: {status.StartDate?.ToString("u") ?? "n/a"}
             Expiration: {status.ExpirationDate?.ToString("u") ?? "n/a"}
             Reminder sent: {status.ReminderSentAt?.ToString("u") ?? "no"}
             """,
            cancellationToken);
    }
}

public sealed class HistoryCommandHandler : ICommandHandler
{
    private readonly ISubscriptionQueryService _queries;
    private readonly IUserResolutionService _resolver;
    private readonly ITelegramApi _telegram;

    public HistoryCommandHandler(
        ISubscriptionQueryService queries,
        IUserResolutionService resolver,
        ITelegramApi telegram)
    {
        _queries = queries;
        _resolver = resolver;
        _telegram = telegram;
    }

    public string Command => "/history";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Args.Length < 1)
        {
            await _telegram.SendMessageAsync(context.ChatId, "Usage: /history USER_ID", cancellationToken);
            return;
        }

        var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
        if (!ok)
        {
            await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
            return;
        }

        var history = await _queries.GetHistoryAsync(userId, cancellationToken);
        if (history.Count == 0)
        {
            await _telegram.SendMessageAsync(context.ChatId, "No payment history.", cancellationToken);
            return;
        }

        var lines = history.Take(20).Select(h =>
            $"- {h.ConfirmedAt:u}: {h.PreviousExpirationDate:u} -> {h.NewExpirationDate:u} by {h.ConfirmedByAdminTelegramId}"
            + (string.IsNullOrWhiteSpace(h.Notes) ? "" : $" ({h.Notes})"));
        await _telegram.SendMessageAsync(context.ChatId, "Payment history:\n" + string.Join('\n', lines), cancellationToken);
    }
}

public sealed class AddDaysCommandHandler : ICommandHandler
{
    private readonly IPaymentConfirmationService _payments;
    private readonly IUserResolutionService _resolver;
    private readonly ITelegramApi _telegram;

    public AddDaysCommandHandler(
        IPaymentConfirmationService payments,
        IUserResolutionService resolver,
        ITelegramApi telegram)
    {
        _payments = payments;
        _resolver = resolver;
        _telegram = telegram;
    }

    public string Command => "/adddays";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Args.Length < 2 || !int.TryParse(context.Args[1], out var days))
        {
            await _telegram.SendMessageAsync(context.ChatId, "Usage: /adddays USER_ID DAYS", cancellationToken);
            return;
        }

        var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
        if (!ok)
        {
            await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
            return;
        }

        var result = await _payments.AddDaysAsync(userId, context.FromUserId, days, cancellationToken);
        await _telegram.SendMessageAsync(context.ChatId, result.Message, cancellationToken);
    }
}

public sealed class BanCommandHandler : ICommandHandler
{
    private readonly IUserResolutionService _resolver;
    private readonly IManagedGroupRepository _groups;
    private readonly IMembershipRepository _memberships;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _uow;
    private readonly ITelegramApi _telegram;
    private readonly TimeProvider _time;

    public BanCommandHandler(
        IUserResolutionService resolver,
        IManagedGroupRepository groups,
        IMembershipRepository memberships,
        IUserRepository users,
        IUnitOfWork uow,
        ITelegramApi telegram,
        TimeProvider time)
    {
        _resolver = resolver;
        _groups = groups;
        _memberships = memberships;
        _users = users;
        _uow = uow;
        _telegram = telegram;
        _time = time;
    }

    public string Command => "/ban";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Args.Length < 1)
        {
            await _telegram.SendMessageAsync(context.ChatId, "Usage: /ban USER_ID", cancellationToken);
            return;
        }

        var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
        if (!ok)
        {
            await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
            return;
        }

        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            await _telegram.SendMessageAsync(context.ChatId, "No managed group configured.", cancellationToken);
            return;
        }

        try
        {
            await _telegram.BanChatMemberAsync(group.TelegramChatId, userId, cancellationToken);
        }
        catch (Exception ex)
        {
            await _telegram.SendMessageAsync(context.ChatId, $"Ban failed: {ex.Message}", cancellationToken);
            return;
        }

        var user = await _users.GetByTelegramIdAsync(userId, cancellationToken);
        if (user is not null)
        {
            var membership = await _memberships.GetCurrentActiveAsync(user.Id, group.Id, cancellationToken);
            if (membership is not null)
            {
                membership.Status = MembershipStatus.Kicked;
                membership.LeftAt = _time.GetUtcNow();
                await _memberships.UpdateAsync(membership, cancellationToken);
                await _uow.SaveChangesAsync(cancellationToken);
            }
        }

        await _telegram.SendMessageAsync(context.ChatId, $"User {userId} banned.", cancellationToken);
    }
}

public sealed class RosterCommandHandler : ICommandHandler
{
    private readonly IGroupRosterService _roster;
    private readonly ITelegramApi _telegram;

    public RosterCommandHandler(IGroupRosterService roster, ITelegramApi telegram)
    {
        _roster = roster;
        _telegram = telegram;
    }

    public string Command => "/roster";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var members = await _roster.GetPresentAsync(cancellationToken);
        var (present, tgCount) = await _roster.GetCountsAsync(cancellationToken);
        if (members.Count == 0)
        {
            await _telegram.SendMessageAsync(
                context.ChatId,
                $"Roster is empty. Telegram count: {(tgCount?.ToString() ?? "n/a")}",
                cancellationToken);
            return;
        }

        var lines = members.Take(60).Select(m =>
            $"- {m.FirstName} {(string.IsNullOrWhiteSpace(m.Username) ? "" : "@" + m.Username)} ({m.TelegramUserId}) [{m.TelegramStatus}]{(m.IsBot ? " bot" : "")}");
        var text =
            $"Roster present: {present} / Telegram: {(tgCount?.ToString() ?? "n/a")}\n"
            + string.Join('\n', lines);
        if (members.Count > 60)
        {
            text += "\n...truncated";
        }

        await _telegram.SendMessageAsync(context.ChatId, text, cancellationToken);
    }
}

public sealed class UntrackedCommandHandler : ICommandHandler
{
    private readonly IGroupRosterService _roster;
    private readonly IAdminAuthorizationService _admins;
    private readonly ITelegramApi _telegram;

    public UntrackedCommandHandler(
        IGroupRosterService roster,
        IAdminAuthorizationService admins,
        ITelegramApi telegram)
    {
        _roster = roster;
        _admins = admins;
        _telegram = telegram;
    }

    public string Command => "/untracked";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var members = (await _roster.GetUntrackedPresentAsync(cancellationToken))
            .Where(m => !_admins.IsAdmin(m.TelegramUserId))
            .ToList();
        if (members.Count == 0)
        {
            await _telegram.SendMessageAsync(
                context.ChatId,
                "No untracked members in roster (everyone present is subscription-tracked, or roster incomplete).",
                cancellationToken);
            return;
        }

        var lines = members.Select(m =>
            $"- {m.FirstName} {(string.IsNullOrWhiteSpace(m.Username) ? "" : "@" + m.Username)} ({m.TelegramUserId}) — /track {m.TelegramUserId}");
        await _telegram.SendMessageAsync(
            context.ChatId,
            $"In roster but not subscription-tracked ({members.Count}):\n" + string.Join('\n', lines),
            cancellationToken);
    }
}

public sealed class TrackCommandHandler : ICommandHandler
{
    private readonly IMembershipService _memberships;
    private readonly IGroupRosterService _roster;
    private readonly IManagedGroupRepository _groups;
    private readonly IUserResolutionService _resolver;
    private readonly IUserRepository _users;
    private readonly ITelegramApi _telegram;

    public TrackCommandHandler(
        IMembershipService memberships,
        IGroupRosterService roster,
        IManagedGroupRepository groups,
        IUserResolutionService resolver,
        IUserRepository users,
        ITelegramApi telegram)
    {
        _memberships = memberships;
        _roster = roster;
        _groups = groups;
        _resolver = resolver;
        _users = users;
        _telegram = telegram;
    }

    public string Command => "/track";
    public bool AdminOnly => true;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Args.Length < 1)
        {
            await _telegram.SendMessageAsync(
                context.ChatId,
                "Usage: /track USER_ID [FirstName]\nRegisters a member who is already in the group but not tracked yet.",
                cancellationToken);
            return;
        }

        var (ok, userId, error) = await _resolver.ResolveAsync(context.Args[0], cancellationToken);
        if (!ok)
        {
            if (!long.TryParse(context.Args[0].Trim(), out userId))
            {
                await _telegram.SendMessageAsync(context.ChatId, error, cancellationToken);
                return;
            }
        }

        var existing = await _users.GetByTelegramIdAsync(userId, cancellationToken);
        var firstName = context.Args.Length >= 2
            ? string.Join(' ', context.Args.Skip(1))
            : (existing?.FirstName ?? $"User{userId}");
        var username = existing?.Username;
        var lastName = existing?.LastName;
        var incoming = new IncomingTelegramUser(userId, username, firstName, lastName);

        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is not null)
        {
            await _roster.ObserveAsync(
                group.TelegramChatId,
                incoming,
                "member",
                isBot: false,
                isPresent: true,
                cancellationToken);
        }

        var (_, message) = await _memberships.TrackUserManuallyAsync(incoming, cancellationToken);
        await _telegram.SendMessageAsync(context.ChatId, message, cancellationToken);
    }
}
