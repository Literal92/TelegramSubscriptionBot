using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application.Options;

namespace TelegramSubscriptionBot.Application.Services;

public interface IAdminAuthorizationService
{
    bool IsAdmin(long telegramUserId);
}

public sealed class AdminAuthorizationService : IAdminAuthorizationService
{
    private readonly HashSet<long> _adminIds;

    public AdminAuthorizationService(IOptions<BotOptions> options)
    {
        _adminIds = options.Value.GetAdminIds().ToHashSet();
    }

    public bool IsAdmin(long telegramUserId) => _adminIds.Contains(telegramUserId);
}
