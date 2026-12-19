using Microsoft.Extensions.Logging;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Application.Services;

public interface IGroupRosterService
{
    Task ObserveAsync(
        long chatId,
        IncomingTelegramUser user,
        string telegramStatus,
        bool isBot,
        bool isPresent,
        CancellationToken cancellationToken = default);

    Task SeedKnownMembersAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GroupChatMember>> GetPresentAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GroupChatMember>> GetUntrackedPresentAsync(CancellationToken cancellationToken = default);

    Task<(int RosterPresent, int? TelegramCount)> GetCountsAsync(CancellationToken cancellationToken = default);
}

public sealed class GroupRosterService : IGroupRosterService
{
    private readonly IGroupChatMemberRepository _roster;
    private readonly IManagedGroupRepository _groups;
    private readonly IMembershipRepository _memberships;
    private readonly ITelegramApi _telegram;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _time;
    private readonly ILogger<GroupRosterService> _logger;

    public GroupRosterService(
        IGroupChatMemberRepository roster,
        IManagedGroupRepository groups,
        IMembershipRepository memberships,
        ITelegramApi telegram,
        IUnitOfWork uow,
        TimeProvider time,
        ILogger<GroupRosterService> logger)
    {
        _roster = roster;
        _groups = groups;
        _memberships = memberships;
        _telegram = telegram;
        _uow = uow;
        _time = time;
        _logger = logger;
    }

    public async Task ObserveAsync(
        long chatId,
        IncomingTelegramUser user,
        string telegramStatus,
        bool isBot,
        bool isPresent,
        CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetByTelegramChatIdAsync(chatId, cancellationToken)
            ?? await _groups.GetActiveAsync(cancellationToken);
        if (group is null || group.TelegramChatId != chatId)
        {
            return;
        }

        var now = _time.GetUtcNow();
        await _roster.UpsertAsync(
            new GroupChatMember
            {
                GroupId = group.Id,
                TelegramUserId = user.Id,
                Username = user.Username,
                FirstName = string.IsNullOrWhiteSpace(user.FirstName) ? user.Id.ToString() : user.FirstName,
                LastName = user.LastName,
                TelegramStatus = telegramStatus,
                IsBot = isBot,
                IsPresent = isPresent
            },
            now,
            cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
    }

    public async Task SeedKnownMembersAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return;
        }

        var now = _time.GetUtcNow();
        var active = await _memberships.GetActiveByGroupAsync(group.Id, cancellationToken);
        foreach (var membership in active)
        {
            var u = membership.User;
            await _roster.UpsertAsync(
                new GroupChatMember
                {
                    GroupId = group.Id,
                    TelegramUserId = u.TelegramUserId,
                    Username = u.Username,
                    FirstName = string.IsNullOrWhiteSpace(u.FirstName) ? u.TelegramUserId.ToString() : u.FirstName,
                    LastName = u.LastName,
                    TelegramStatus = "member",
                    IsBot = false,
                    IsPresent = true
                },
                now,
                cancellationToken);
        }

        try
        {
            var admins = await _telegram.GetChatAdministratorsAsync(group.TelegramChatId, cancellationToken);
            foreach (var admin in admins)
            {
                await _roster.UpsertAsync(
                    new GroupChatMember
                    {
                        GroupId = group.Id,
                        TelegramUserId = admin.Id,
                        Username = admin.Username,
                        FirstName = string.IsNullOrWhiteSpace(admin.FirstName)
                            ? admin.Id.ToString()
                            : admin.FirstName,
                        LastName = admin.LastName,
                        TelegramStatus = admin.Status,
                        IsBot = admin.IsBot,
                        IsPresent = true
                    },
                    now,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not seed roster from getChatAdministrators");
        }

        await _uow.SaveChangesAsync(cancellationToken);
        var present = await _roster.CountPresentAsync(group.Id, cancellationToken);
        int? tgCount = null;
        try
        {
            tgCount = await _telegram.GetChatMemberCountAsync(group.TelegramChatId, cancellationToken);
        }
        catch
        {
            // ignore
        }

        _logger.LogInformation(
            "Roster seed complete. Present in table: {Present}. Telegram GetChatMemberCount: {TgCount}",
            present,
            tgCount?.ToString() ?? "n/a");
    }

    public async Task<IReadOnlyList<GroupChatMember>> GetPresentAsync(CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return Array.Empty<GroupChatMember>();
        }

        return await _roster.GetPresentAsync(group.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupChatMember>> GetUntrackedPresentAsync(
        CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return Array.Empty<GroupChatMember>();
        }

        return await _roster.GetUntrackedPresentAsync(group.Id, cancellationToken);
    }

    public async Task<(int RosterPresent, int? TelegramCount)> GetCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var group = await _groups.GetActiveAsync(cancellationToken);
        if (group is null)
        {
            return (0, null);
        }

        var present = await _roster.CountPresentAsync(group.Id, cancellationToken);
        int? tg = null;
        try
        {
            tg = await _telegram.GetChatMemberCountAsync(group.TelegramChatId, cancellationToken);
        }
        catch
        {
            // ignore
        }

        return (present, tg);
    }
}
