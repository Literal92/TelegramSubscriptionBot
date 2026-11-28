using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Worker.Handlers;

namespace TelegramSubscriptionBot.UnitTests.Handlers;

public class ChatMemberTransitionTests
{
    [Theory]
    [InlineData(ChatMemberStatus.Left, ChatMemberStatus.Member, ChatMemberTransition.Joined)]
    [InlineData(ChatMemberStatus.Kicked, ChatMemberStatus.Member, ChatMemberTransition.Joined)]
    [InlineData(ChatMemberStatus.Member, ChatMemberStatus.Left, ChatMemberTransition.Left)]
    [InlineData(ChatMemberStatus.Member, ChatMemberStatus.Kicked, ChatMemberTransition.Kicked)]
    public void Classifies_Common_Transitions(ChatMemberStatus oldStatus, ChatMemberStatus newStatus, ChatMemberTransition expected)
    {
        ChatMember newMember = newStatus switch
        {
            ChatMemberStatus.Member => new ChatMemberMember { User = new User { Id = 1, FirstName = "A" } },
            ChatMemberStatus.Left => new ChatMemberLeft { User = new User { Id = 1, FirstName = "A" } },
            ChatMemberStatus.Kicked => new ChatMemberBanned { User = new User { Id = 1, FirstName = "A" } },
            _ => new ChatMemberMember { User = new User { Id = 1, FirstName = "A" } }
        };

        var result = ChatMemberUpdateHandler.Classify(oldStatus, newStatus, newMember);
        Assert.Equal(expected, result);
    }
}
