using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Domain.Enums;

namespace TelegramSubscriptionBot.Worker.Handlers;

public sealed class ChatMemberUpdateHandler
{
    private readonly IMembershipService _memberships;
    private readonly IGroupRosterService _roster;
    private readonly ILogger<ChatMemberUpdateHandler> _logger;

    public ChatMemberUpdateHandler(
        IMembershipService memberships,
        IGroupRosterService roster,
        ILogger<ChatMemberUpdateHandler> logger)
    {
        _memberships = memberships;
        _roster = roster;
        _logger = logger;
    }

    public async Task HandleAsync(Update update, CancellationToken cancellationToken)
    {
        if (update.ChatMember is null)
        {
            return;
        }

        var change = update.ChatMember;
        var oldStatus = change.OldChatMember.Status;
        var newStatus = change.NewChatMember.Status;
        var user = change.NewChatMember.User;
        var chatId = change.Chat.Id;
        var joinedAt = change.Date;

        var incoming = new IncomingTelegramUser(
            user.Id,
            user.Username,
            user.FirstName,
            user.LastName);

        var isPresent = newStatus is ChatMemberStatus.Member
            or ChatMemberStatus.Administrator
            or ChatMemberStatus.Creator;
        if (newStatus == ChatMemberStatus.Restricted
            && change.NewChatMember is ChatMemberRestricted restricted)
        {
            isPresent = restricted.IsMember;
        }

        await _roster.ObserveAsync(
            chatId,
            incoming,
            newStatus.ToString().ToLowerInvariant(),
            user.IsBot,
            isPresent,
            cancellationToken);

        var transition = Classify(oldStatus, newStatus, change.NewChatMember);
        switch (transition)
        {
            case ChatMemberTransition.Joined:
            case ChatMemberTransition.RestrictedButCanAccess:
                await _memberships.HandleJoinAsync(
                    incoming,
                    chatId,
                    new DateTimeOffset(joinedAt, TimeSpan.Zero),
                    update.Id,
                    cancellationToken);
                break;

            case ChatMemberTransition.Left:
                await _memberships.HandleLeaveAsync(
                    incoming,
                    chatId,
                    new DateTimeOffset(joinedAt, TimeSpan.Zero),
                    MembershipStatus.Left,
                    update.Id,
                    cancellationToken);
                break;

            case ChatMemberTransition.Kicked:
                await _memberships.HandleLeaveAsync(
                    incoming,
                    chatId,
                    new DateTimeOffset(joinedAt, TimeSpan.Zero),
                    MembershipStatus.Kicked,
                    update.Id,
                    cancellationToken);
                break;

            default:
                _logger.LogDebug(
                    "Ignoring subscription transition {Old} -> {New} for {UserId} (roster updated)",
                    oldStatus,
                    newStatus,
                    user.Id);
                break;
        }
    }

    public static ChatMemberTransition Classify(
        ChatMemberStatus oldStatus,
        ChatMemberStatus newStatus,
        ChatMember newMember)
    {
        var wasOut = oldStatus is ChatMemberStatus.Left or ChatMemberStatus.Kicked;
        var isIn = newStatus is ChatMemberStatus.Member
            or ChatMemberStatus.Administrator
            or ChatMemberStatus.Creator;

        if (wasOut && isIn)
        {
            return ChatMemberTransition.Joined;
        }

        if (oldStatus == ChatMemberStatus.Restricted && isIn)
        {
            return ChatMemberTransition.Joined;
        }

        if (newStatus == ChatMemberStatus.Restricted)
        {
            if (newMember is ChatMemberRestricted restricted && restricted.IsMember)
            {
                return wasOut
                    ? ChatMemberTransition.RestrictedButCanAccess
                    : ChatMemberTransition.Other;
            }

            return ChatMemberTransition.Left;
        }

        if (isIn == false && newStatus == ChatMemberStatus.Left)
        {
            return ChatMemberTransition.Left;
        }

        if (newStatus == ChatMemberStatus.Kicked)
        {
            return ChatMemberTransition.Kicked;
        }

        return ChatMemberTransition.Other;
    }
}
