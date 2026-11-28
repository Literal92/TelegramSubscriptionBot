using TelegramSubscriptionBot.Application.Interfaces;

namespace TelegramSubscriptionBot.Application.Services;

public interface IUserResolutionService
{
    Task<(bool Ok, long TelegramUserId, string Error)> ResolveAsync(string argument, CancellationToken cancellationToken = default);
}

public sealed class UserResolutionService : IUserResolutionService
{
    private readonly IUserRepository _users;

    public UserResolutionService(IUserRepository users)
    {
        _users = users;
    }

    public async Task<(bool Ok, long TelegramUserId, string Error)> ResolveAsync(
        string argument,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            return (false, 0, "Missing USER_ID. Provide a numeric Telegram user ID or @username.");
        }

        var value = argument.Trim();
        if (long.TryParse(value, out var numericId))
        {
            return (true, numericId, string.Empty);
        }

        var username = value.TrimStart('@');
        var user = await _users.GetByUsernameAsync(username, cancellationToken);
        if (user is null)
        {
            return (false, 0, $"Could not resolve '{argument}'. Use a numeric Telegram user ID (preferred) or a known @username.");
        }

        return (true, user.TelegramUserId, string.Empty);
    }
}
