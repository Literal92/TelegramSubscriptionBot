using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.UnitTests.Authorization;

public class AdminAuthorizationServiceTests
{
    [Fact]
    public void Authorizes_By_Numeric_Id_Only()
    {
        var options = Options.Create(new BotOptions { TelegramAdminIds = "111,222" });
        var auth = new AdminAuthorizationService(options);

        Assert.True(auth.IsAdmin(111));
        Assert.True(auth.IsAdmin(222));
        Assert.False(auth.IsAdmin(333));
    }

    [Fact]
    public void Ignores_Invalid_Tokens_In_List()
    {
        var options = Options.Create(new BotOptions { TelegramAdminIds = "111, notanid, 222" });
        var auth = new AdminAuthorizationService(options);
        Assert.True(auth.IsAdmin(111));
        Assert.True(auth.IsAdmin(222));
    }
}
