using TelegramSubscriptionBot.Application.Services;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.UnitTests.Services;

public class ReminderMessageFormatterTests
{
    [Fact]
    public void With_Username_Uses_At_Username_And_No_Text_Mention()
    {
        var user = new User
        {
            TelegramUserId = 42,
            Username = "alice",
            FirstName = "Alice"
        };

        var (text, mention) = ReminderMessageFormatter.Build(user, "2026-12-25");

        Assert.Equal(
            "یادآوری: اشتراک @alice در تاریخ 2026-12-25 به پایان می‌رسد. لطفاً تمدید کنید.",
            text);
        Assert.Null(mention);
    }

    [Fact]
    public void Without_Username_Prefixes_At_And_Mentions_By_User_Id()
    {
        var user = new User
        {
            TelegramUserId = 777,
            Username = null,
            FirstName = "mhdi"
        };

        var (text, mention) = ReminderMessageFormatter.Build(user, "2026-12-25");

        Assert.Equal(
            "یادآوری: اشتراک @mhdi در تاریخ 2026-12-25 به پایان می‌رسد. لطفاً تمدید کنید.",
            text);
        Assert.NotNull(mention);
        Assert.Equal(777, mention.UserId);
        Assert.Equal("mhdi", mention.FirstName);
        Assert.Equal("@mhdi", text.Substring(mention.Offset, mention.Length));
    }
}
