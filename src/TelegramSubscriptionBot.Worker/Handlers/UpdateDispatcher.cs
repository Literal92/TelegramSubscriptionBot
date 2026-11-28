using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Worker.Commands;

namespace TelegramSubscriptionBot.Worker.Handlers;

public sealed class UpdateDispatcher
{
    private readonly CommandRouter _commands;
    private readonly ChatMemberUpdateHandler _chatMemberHandler;
    private readonly IProcessedUpdateRepository _processed;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _time;
    private readonly ILogger<UpdateDispatcher> _logger;

    public UpdateDispatcher(
        CommandRouter commands,
        ChatMemberUpdateHandler chatMemberHandler,
        IProcessedUpdateRepository processed,
        IUnitOfWork uow,
        TimeProvider time,
        ILogger<UpdateDispatcher> logger)
    {
        _commands = commands;
        _chatMemberHandler = chatMemberHandler;
        _processed = processed;
        _uow = uow;
        _time = time;
        _logger = logger;
    }

    public async Task DispatchAsync(Update update, CancellationToken cancellationToken)
    {
        if (update.MyChatMember is not null)
        {
            _logger.LogInformation(
                "Bot chat status changed in chat {ChatId}: {Old} -> {New}",
                update.MyChatMember.Chat.Id,
                update.MyChatMember.OldChatMember.Status,
                update.MyChatMember.NewChatMember.Status);
            await MarkProcessed(update.Id, cancellationToken);
            return;
        }

        if (update.ChatMember is not null)
        {
            await _chatMemberHandler.HandleAsync(update, cancellationToken);
            return;
        }

        if (update.Message is { Text: not null } message
            && CommandRouter.TryParse(message.Text, out var command, out var args)
            && message.From is not null)
        {
            // Command handlers also use processed update / payment update id for duplicates.
            if (await _processed.IsProcessedAsync(update.Id, cancellationToken)
                && command is not "/paid")
            {
                return;
            }

            var context = new CommandContext
            {
                UpdateId = update.Id,
                FromUserId = message.From.Id,
                FromUsername = message.From.Username,
                FromFirstName = message.From.FirstName,
                FromLastName = message.From.LastName,
                ChatId = message.Chat.Id,
                RawText = message.Text,
                Command = command,
                Args = args
            };

            await _commands.RouteAsync(context, cancellationToken);
            await MarkProcessed(update.Id, cancellationToken);
            return;
        }

        await MarkProcessed(update.Id, cancellationToken);
    }

    private async Task MarkProcessed(long updateId, CancellationToken cancellationToken)
    {
        await _processed.TryMarkProcessedAsync(updateId, _time.GetUtcNow(), cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
    }
}
