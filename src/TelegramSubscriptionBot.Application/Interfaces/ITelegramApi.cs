namespace TelegramSubscriptionBot.Application.Interfaces;

public interface ITelegramApi
{
    Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken = default);
    Task BanChatMemberAsync(long chatId, long userId, CancellationToken cancellationToken = default);
    Task<int> GetChatMemberCountAsync(long chatId, CancellationToken cancellationToken = default);
    Task<bool> IsUserInChatAsync(long chatId, long userId, CancellationToken cancellationToken = default);
    Task<bool> CanMessageUserAsync(long userId, CancellationToken cancellationToken = default);
    Task<string?> GetChatTitleAsync(long chatId, CancellationToken cancellationToken = default);
    Task<TelegramUserInfo?> GetMeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TelegramChatMemberInfo>> GetChatAdministratorsAsync(
        long chatId,
        CancellationToken cancellationToken = default);
}

public sealed record TelegramUserInfo(long Id, string? Username, string FirstName);

public sealed record TelegramChatMemberInfo(
    long Id,
    string? Username,
    string FirstName,
    string? LastName,
    string Status,
    bool IsBot);

public sealed record IncomingTelegramUser(
    long Id,
    string? Username,
    string FirstName,
    string? LastName);

public enum ChatMemberTransition
{
    Joined,
    Left,
    Kicked,
    RestrictedButCanAccess,
    Other
}
