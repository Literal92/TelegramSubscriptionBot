namespace TelegramSubscriptionBot.Worker.Commands;

public interface ICommandHandler
{
    string Command { get; }
    bool AdminOnly { get; }
    Task HandleAsync(CommandContext context, CancellationToken cancellationToken);
}

public sealed class CommandContext
{
    public required long UpdateId { get; init; }
    public required long FromUserId { get; init; }
    public required string? FromUsername { get; init; }
    public required string FromFirstName { get; init; }
    public required string? FromLastName { get; init; }
    public required long ChatId { get; init; }
    public required string RawText { get; init; }
    public required string Command { get; init; }
    public required string[] Args { get; init; }
}
