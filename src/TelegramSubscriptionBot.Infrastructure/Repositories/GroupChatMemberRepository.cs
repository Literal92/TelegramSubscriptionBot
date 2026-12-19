using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class GroupChatMemberRepository : IGroupChatMemberRepository
{
    private readonly AppDbContext _db;

    public GroupChatMemberRepository(AppDbContext db) => _db = db;

    public async Task UpsertAsync(
        GroupChatMember incoming,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.GroupChatMembers.FirstOrDefaultAsync(
            m => m.GroupId == incoming.GroupId && m.TelegramUserId == incoming.TelegramUserId,
            cancellationToken);

        // Also check pending inserts in this unit of work (e.g. seed: tracked user who is also admin).
        existing ??= _db.GroupChatMembers.Local.FirstOrDefault(
            m => m.GroupId == incoming.GroupId && m.TelegramUserId == incoming.TelegramUserId);

        if (existing is null)
        {
            incoming.Id = Guid.NewGuid();
            incoming.FirstSeenAt = utcNow;
            incoming.LastSeenAt = utcNow;
            incoming.UpdatedAt = utcNow;
            _db.GroupChatMembers.Add(incoming);
            return;
        }

        existing.Username = incoming.Username;
        existing.FirstName = incoming.FirstName;
        existing.LastName = incoming.LastName;
        existing.TelegramStatus = incoming.TelegramStatus;
        existing.IsBot = incoming.IsBot;
        existing.IsPresent = incoming.IsPresent;
        existing.LastSeenAt = utcNow;
        existing.UpdatedAt = utcNow;
    }

    public async Task<IReadOnlyList<GroupChatMember>> GetPresentAsync(
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        await _db.GroupChatMembers
            .Where(m => m.GroupId == groupId && m.IsPresent)
            .OrderBy(m => m.FirstName)
            .ThenBy(m => m.TelegramUserId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GroupChatMember>> GetUntrackedPresentAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var trackedIds = await _db.GroupMemberships
            .AsNoTracking()
            .Where(m => m.GroupId == groupId && m.Status == MembershipStatus.Active)
            .Select(m => m.User.TelegramUserId)
            .ToListAsync(cancellationToken);

        var tracked = trackedIds.ToHashSet();
        var present = await _db.GroupChatMembers
            .Where(m => m.GroupId == groupId && m.IsPresent && !m.IsBot)
            .OrderBy(m => m.FirstName)
            .ThenBy(m => m.TelegramUserId)
            .ToListAsync(cancellationToken);

        return present.Where(m => !tracked.Contains(m.TelegramUserId)).ToList();
    }

    public Task<int> CountPresentAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        _db.GroupChatMembers.CountAsync(m => m.GroupId == groupId && m.IsPresent, cancellationToken);
}
