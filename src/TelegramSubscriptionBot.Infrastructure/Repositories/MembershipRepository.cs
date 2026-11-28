using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Domain.Enums;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class MembershipRepository : IMembershipRepository
{
    private readonly AppDbContext _db;

    public MembershipRepository(AppDbContext db) => _db = db;

    public Task<GroupMembership?> GetCurrentActiveAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        _db.GroupMemberships
            .Include(m => m.User)
            .FirstOrDefaultAsync(
                m => m.UserId == userId && m.GroupId == groupId && m.Status == MembershipStatus.Active,
                cancellationToken);

    public async Task<GroupMembership> CreateAsync(
        GroupMembership membership,
        CancellationToken cancellationToken = default)
    {
        _db.GroupMemberships.Add(membership);
        await Task.CompletedTask;
        return membership;
    }

    public Task UpdateAsync(GroupMembership membership, CancellationToken cancellationToken = default)
    {
        _db.GroupMemberships.Update(membership);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<GroupMembership>> GetActiveByGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        await _db.GroupMemberships
            .Include(m => m.User)
            .Where(m => m.GroupId == groupId && m.Status == MembershipStatus.Active)
            .ToListAsync(cancellationToken);
}
