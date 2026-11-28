using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class NotificationLogRepository : INotificationLogRepository
{
    private readonly AppDbContext _db;

    public NotificationLogRepository(AppDbContext db) => _db = db;

    public Task AddAsync(NotificationLog log, CancellationToken cancellationToken = default)
    {
        _db.NotificationLogs.Add(log);
        return Task.CompletedTask;
    }
}
