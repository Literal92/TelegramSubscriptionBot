using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class ManagedGroupRepository : IManagedGroupRepository
{
    private readonly AppDbContext _db;

    public ManagedGroupRepository(AppDbContext db) => _db = db;

    public Task<ManagedGroup?> GetActiveAsync(CancellationToken cancellationToken = default) =>
        _db.ManagedGroups
            .OrderByDescending(g => g.CreatedAt)
            .FirstOrDefaultAsync(g => g.IsActive, cancellationToken);

    public Task<ManagedGroup?> GetByTelegramChatIdAsync(long chatId, CancellationToken cancellationToken = default) =>
        _db.ManagedGroups.FirstOrDefaultAsync(g => g.TelegramChatId == chatId, cancellationToken);

    public async Task<ManagedGroup> SetGroupAsync(
        long chatId,
        string title,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.ManagedGroups.ToListAsync(cancellationToken);
        foreach (var g in existing)
        {
            g.IsActive = g.TelegramChatId == chatId;
            if (g.TelegramChatId == chatId)
            {
                g.Title = title;
            }
        }

        var group = existing.FirstOrDefault(g => g.TelegramChatId == chatId);
        if (group is null)
        {
            group = new ManagedGroup
            {
                Id = Guid.NewGuid(),
                TelegramChatId = chatId,
                Title = title,
                IsActive = true,
                CreatedAt = utcNow
            };
            _db.ManagedGroups.Add(group);
        }

        return group;
    }
}
