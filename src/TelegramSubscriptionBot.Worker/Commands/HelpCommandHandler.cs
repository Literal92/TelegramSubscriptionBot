using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.Worker.Commands;

public sealed class HelpCommandHandler : ICommandHandler
{
    private readonly ITelegramApi _telegram;
    private readonly IAdminAuthorizationService _auth;

    public HelpCommandHandler(ITelegramApi telegram, IAdminAuthorizationService auth)
    {
        _telegram = telegram;
        _auth = auth;
    }

    public string Command => "/help";
    public bool AdminOnly => false;

    public async Task HandleAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var isAdmin = _auth.IsAdmin(context.FromUserId);
        var text = isAdmin
            ? """
              Admin commands:
              /start /help /setgroup
              /members /count /stats
              /roster /untracked
              /expiring /expired
              /paid USER_ID
              /status USER_ID
              /history USER_ID
              /adddays USER_ID DAYS
              /ban USER_ID
              /track USER_ID
              /track USER_ID [FirstName]

              User commands:
              /start /status /help

              USER_ID should be a numeric Telegram user ID (preferred) or a known @username.
              """
            : """
              Available commands:
              /start — welcome
              /status — your subscription status
              /help — this message
              """;

        await _telegram.SendMessageAsync(context.ChatId, text, cancellationToken);
    }
}
