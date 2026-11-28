using Microsoft.EntityFrameworkCore;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;
using TelegramSubscriptionBot.Infrastructure.Persistence;

namespace TelegramSubscriptionBot.Infrastructure.Repositories;

public sealed class PaymentRepository : IPaymentRepository
{
    private readonly AppDbContext _db;

    public PaymentRepository(AppDbContext db) => _db = db;

    public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        _db.Payments.Add(payment);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsForUpdateAsync(long updateId, CancellationToken cancellationToken = default) =>
        _db.Payments.AnyAsync(p => p.SourceTelegramUpdateId == updateId, cancellationToken);

    public async Task<IReadOnlyList<Payment>> GetHistoryForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        await _db.Payments
            .Where(p => p.UserId == userId && p.GroupId == groupId)
            .OrderByDescending(p => p.ConfirmedAt)
            .ToListAsync(cancellationToken);
}
