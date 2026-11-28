using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public UserRepository(AppDbContext db) => _db = db;

    public Task<User?> GetByTelegramIdAsync(long telegramUserId, CancellationToken cancellationToken = default) =>
        _db.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        var normalized = username.Trim().TrimStart('@').ToLowerInvariant();
        return _db.Users.FirstOrDefaultAsync(
            u => u.Username != null && u.Username.ToLower() == normalized,
            cancellationToken);
    }

    public async Task<User> UpsertAsync(
        IncomingTelegramUser info,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default)
    {
        var user = await GetByTelegramIdAsync(info.Id, cancellationToken);
        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                TelegramUserId = info.Id,
                Username = info.Username,
                FirstName = info.FirstName,
                LastName = info.LastName,
                CreatedAt = utcNow,
                UpdatedAt = utcNow
            };
            _db.Users.Add(user);
            return user;
        }

        user.Username = info.Username;
        user.FirstName = info.FirstName;
        user.LastName = info.LastName;
        user.UpdatedAt = utcNow;
        return user;
    }

    public async Task<IReadOnlyList<User>> GetAllTrackedAsync(CancellationToken cancellationToken = default) =>
        await _db.Users.AsNoTracking().OrderBy(u => u.FirstName).ToListAsync(cancellationToken);
}
