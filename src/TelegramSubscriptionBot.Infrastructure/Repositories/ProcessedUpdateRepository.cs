using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class ProcessedUpdateRepository : IProcessedUpdateRepository
{
    private readonly AppDbContext _db;

    public ProcessedUpdateRepository(AppDbContext db) => _db = db;

    public async Task<bool> TryMarkProcessedAsync(
        long updateId,
        DateTimeOffset processedAt,
        CancellationToken cancellationToken = default)
    {
        if (await _db.ProcessedTelegramUpdates.AnyAsync(x => x.UpdateId == updateId, cancellationToken))
        {
            return false;
        }

        _db.ProcessedTelegramUpdates.Add(new ProcessedTelegramUpdate
        {
            UpdateId = updateId,
            ProcessedAt = processedAt
        });

        try
        {
            // Caller may save later; for uniqueness we rely on PK + transaction.
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public Task<bool> IsProcessedAsync(long updateId, CancellationToken cancellationToken = default) =>
        _db.ProcessedTelegramUpdates.AnyAsync(x => x.UpdateId == updateId, cancellationToken);
}
