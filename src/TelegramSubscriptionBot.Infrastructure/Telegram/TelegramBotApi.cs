using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;

namespace TelegramSubscriptionBot.Infrastructure.Telegram;

public sealed class TelegramBotApi : ITelegramApi
{
    private readonly ITelegramBotClient _client;
    private readonly ILogger<TelegramBotApi> _logger;
    private readonly AsyncRetryPolicy _retry;

    public TelegramBotApi(
        ITelegramBotClient client,
        ILogger<TelegramBotApi> logger)
    {
        _client = client;
        _logger = logger;
        _retry = Policy
            .Handle<ApiRequestException>(ex => ex.ErrorCode == 429 || ex.ErrorCode >= 500)
            .Or<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                3,
                attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                (ex, delay, attempt, _) =>
                {
                    _logger.LogWarning(ex, "Telegram API retry {Attempt} after {Delay}", attempt, delay);
                });
    }

    public Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken = default) =>
        _retry.ExecuteAsync(ct => _client.SendMessage(chatId, text, cancellationToken: ct), cancellationToken);

    public Task SendMessageAsync(
        long chatId,
        string text,
        TelegramUserMention mention,
        CancellationToken cancellationToken = default) =>
        _retry.ExecuteAsync(
            ct => _client.SendMessage(
                chatId,
                text,
                entities:
                [
                    new MessageEntity
                    {
                        Type = MessageEntityType.TextMention,
                        Offset = mention.Offset,
                        Length = mention.Length,
                        User = new User
                        {
                            Id = mention.UserId,
                            FirstName = mention.FirstName,
                            IsBot = false
                        }
                    }
                ],
                cancellationToken: ct),
            cancellationToken);

    public Task BanChatMemberAsync(long chatId, long userId, CancellationToken cancellationToken = default) =>
        _retry.ExecuteAsync(
            ct => _client.BanChatMember(chatId, userId, revokeMessages: false, cancellationToken: ct),
            cancellationToken);

    public Task<int> GetChatMemberCountAsync(long chatId, CancellationToken cancellationToken = default) =>
        _retry.ExecuteAsync(ct => _client.GetChatMemberCount(chatId, ct), cancellationToken);

    public async Task<bool> IsUserInChatAsync(long chatId, long userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var member = await _retry.ExecuteAsync(ct => _client.GetChatMember(chatId, userId, ct), cancellationToken);
            return member.Status is ChatMemberStatus.Member
                or ChatMemberStatus.Administrator
                or ChatMemberStatus.Creator
                or ChatMemberStatus.Restricted;
        }
        catch (ApiRequestException ex) when (ex.ErrorCode == 400 || ex.ErrorCode == 403)
        {
            return false;
        }
    }

    public async Task<bool> CanMessageUserAsync(long userId, CancellationToken cancellationToken = default)
    {
        try
        {
            // A private chat exists only if the user has started the bot.
            var chat = await _client.GetChat(userId, cancellationToken);
            return chat.Type == ChatType.Private;
        }
        catch
        {
            return false;
        }
    }

    public async Task<string?> GetChatTitleAsync(long chatId, CancellationToken cancellationToken = default)
    {
        var chat = await _retry.ExecuteAsync(ct => _client.GetChat(chatId, ct), cancellationToken);
        return chat.Title;
    }

    public async Task<TelegramUserInfo?> GetMeAsync(CancellationToken cancellationToken = default)
    {
        var me = await _retry.ExecuteAsync(ct => _client.GetMe(ct), cancellationToken);
        return new TelegramUserInfo(me.Id, me.Username, me.FirstName);
    }

    public async Task<IReadOnlyList<TelegramChatMemberInfo>> GetChatAdministratorsAsync(
        long chatId,
        CancellationToken cancellationToken = default)
    {
        var admins = await _retry.ExecuteAsync(
            ct => _client.GetChatAdministrators(chatId, cancellationToken: ct),
            cancellationToken);

        return admins.Select(MapChatMember).ToList();
    }

    private static TelegramChatMemberInfo MapChatMember(ChatMember member)
    {
        var user = member.User;
        return new TelegramChatMemberInfo(
            user.Id,
            user.Username,
            user.FirstName,
            user.LastName,
            member.Status.ToString().ToLowerInvariant(),
            user.IsBot);
    }
}

/// <summary>
/// Used when Telegram credentials are missing. Logs clearly and avoids network calls.
/// </summary>
public sealed class NullTelegramApi : ITelegramApi
{
    private readonly ILogger<NullTelegramApi> _logger;

    public NullTelegramApi(ILogger<NullTelegramApi> logger) => _logger = logger;

    public Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("NullTelegramApi: SendMessage skipped (chat {ChatId})", chatId);
        return Task.CompletedTask;
    }

    public Task SendMessageAsync(
        long chatId,
        string text,
        TelegramUserMention mention,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug(
            "NullTelegramApi: SendMessage mention skipped (chat {ChatId}, user {UserId})",
            chatId,
            mention.UserId);
        return Task.CompletedTask;
    }

    public Task BanChatMemberAsync(long chatId, long userId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("NullTelegramApi: BanChatMember skipped (chat {ChatId}, user {UserId})", chatId, userId);
        return Task.CompletedTask;
    }

    public Task<int> GetChatMemberCountAsync(long chatId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<bool> IsUserInChatAsync(long chatId, long userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<bool> CanMessageUserAsync(long userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<string?> GetChatTitleAsync(long chatId, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>("Unmanaged");

    public Task<TelegramUserInfo?> GetMeAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<TelegramUserInfo?>(null);

    public Task<IReadOnlyList<TelegramChatMemberInfo>> GetChatAdministratorsAsync(
        long chatId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TelegramChatMemberInfo>>(Array.Empty<TelegramChatMemberInfo>());
}
