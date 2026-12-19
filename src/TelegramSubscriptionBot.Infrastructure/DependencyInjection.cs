using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using TelegramSubscriptionBot.Application.Interfaces;
using TelegramSubscriptionBot.Application.Options;
using TelegramSubscriptionBot.Infrastructure.Persistence;
using TelegramSubscriptionBot.Infrastructure.Repositories;
using TelegramSubscriptionBot.Infrastructure.Telegram;

namespace TelegramSubscriptionBot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        bool useRealTelegram)
    {
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var botOptions = sp.GetRequiredService<IOptions<BotOptions>>().Value;
            options.UseNpgsql(botOptions.PostgresConnectionString);
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IManagedGroupRepository, ManagedGroupRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<INotificationLogRepository, NotificationLogRepository>();
        services.AddScoped<IProcessedUpdateRepository, ProcessedUpdateRepository>();
        services.AddScoped<IBotStateRepository, BotStateRepository>();
        services.AddScoped<IGroupChatMemberRepository, GroupChatMemberRepository>();

        if (useRealTelegram)
        {
            services.AddSingleton<ITelegramBotClient>(sp =>
            {
                var token = sp.GetRequiredService<IOptions<BotOptions>>().Value.TelegramBotToken;
                return new TelegramBotClient(token);
            });
            services.AddSingleton<ITelegramApi, TelegramBotApi>();
        }
        else
        {
            services.AddSingleton<ITelegramApi, NullTelegramApi>();
        }

        return services;
    }
}
