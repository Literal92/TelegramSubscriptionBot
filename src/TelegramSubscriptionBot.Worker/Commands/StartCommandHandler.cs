using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.Worker.Commands;

public sealed class StartCommandHandler : ICommandHandler
{
    private readonly ITelegramApi _telegram;
    private readonly IAdminAuthorizationService _auth;

    public StartCommandHandler(ITelegramApi telegram, IAdminAuthorizationService auth)
    {
        _telegram = telegram;
        _auth = auth;
    }

    public string Command => "/start";
    public bool AdminOnly => false;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var msg = _auth.IsAdmin(context.FromUserId)
            ? "Telegram Subscription Manager ready. Use /help for admin commands."
            : "Welcome. Use /status to check your subscription, or /help.";
        await _telegram.SendMessageAsync(context.ChatId, msg, cancellationToken);
    }
}
