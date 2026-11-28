using Microsoft.Extensions.Logging;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Worker.Commands;

namespace TelegramSubscriptionBot.Worker.Handlers;

public sealed class CommandRouter
{
    private readonly IReadOnlyDictionary<string, ICommandHandler> _handlers;
    private readonly IAdminAuthorizationService _auth;
    private readonly ITelegramApi _telegram;
    private readonly ILogger<CommandRouter> _logger;

    public CommandRouter(
        IEnumerable<ICommandHandler> handlers,
        IAdminAuthorizationService auth,
        ITelegramApi telegram,
        ILogger<CommandRouter> logger)
    {
        _handlers = handlers.ToDictionary(h => h.Command, StringComparer.OrdinalIgnoreCase);
        _auth = auth;
        _telegram = telegram;
        _logger = logger;
    }

    public async Task RouteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (!_handlers.TryGetValue(context.Command, out var handler))
        {
            return;
        }

        if (handler.AdminOnly && !_auth.IsAdmin(context.FromUserId))
        {
            await _telegram.SendMessageAsync(
                context.ChatId,
                "Unauthorized. Admin commands require a configured numeric Telegram user ID.",
                cancellationToken);
            _logger.LogWarning(
                "Rejected admin command {Command} from non-admin {UserId}",
                context.Command,
                context.FromUserId);
            return;
        }

        await handler.HandleAsync(context, cancellationToken);
    }

    public static bool TryParse(string text, out string command, out string[] args)
    {
        command = string.Empty;
        args = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(text) || !text.StartsWith('/'))
        {
            return false;
        }

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var cmd = parts[0];
        var at = cmd.IndexOf('@');
        if (at > 0)
        {
            cmd = cmd[..at];
        }

        command = cmd.ToLowerInvariant();
        args = parts.Skip(1).ToArray();
        return true;
    }
}
