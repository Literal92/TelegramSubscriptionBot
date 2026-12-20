using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Application.Services;

public static class ReminderMessageFormatter
{
    private const string Prefix = "یادآوری: اشتراک ";

    public static (string Text, TelegramUserMention? Mention) Build(User user, string expirationDate)
    {
        if (!string.IsNullOrWhiteSpace(user.Username))
        {
            var username = user.Username.Trim().TrimStart('@');
            var text =
                $"{Prefix}@{username} در تاریخ {expirationDate} به پایان می‌رسد. لطفاً تمدید کنید.";
            return (text, null);
        }

        var displayName = string.IsNullOrWhiteSpace(user.FirstName)
            ? user.TelegramUserId.ToString()
            : user.FirstName.Trim().TrimStart('@');
        var mentionText = "@" + displayName;
        var mentionMessage =
            $"{Prefix}{mentionText} در تاریخ {expirationDate} به پایان می‌رسد. لطفاً تمدید کنید.";

        var mention = new TelegramUserMention(
            user.TelegramUserId,
            displayName,
            Prefix.Length,
            mentionText.Length);

        return (mentionMessage, mention);
    }
}
