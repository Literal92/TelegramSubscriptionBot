using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class BotStateRepository : IBotStateRepository
{
    private readonly AppDbContext _db;

    public BotStateRepository(AppDbContext db) => _db = db;

    public async Task<long> GetOffsetAsync(CancellationToken cancellationToken = default)
    {
        var state = await _db.BotStates.FirstOrDefaultAsync(cancellationToken);
        return state?.LastUpdateOffset ?? 0;
    }

    public async Task SetOffsetAsync(long offset, DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        var state = await _db.BotStates.FirstOrDefaultAsync(cancellationToken);
        if (state is null)
        {
            _db.BotStates.Add(new BotState
            {
                Id = 1,
                LastUpdateOffset = offset,
                UpdatedAt = updatedAt
            });
        }
        else
        {
            state.LastUpdateOffset = offset;
            state.UpdatedAt = updatedAt;
        }
    }
}
