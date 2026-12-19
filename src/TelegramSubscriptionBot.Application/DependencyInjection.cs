using Microsoft.Extensions.DependencyInjection;
using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<CalendarMonthCalculator>();
        services.AddSingleton<IGroupTimezoneProvider, GroupTimezoneProvider>();
        services.AddSingleton<IAdminAuthorizationService, AdminAuthorizationService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<IGroupRosterService, GroupRosterService>();
        services.AddScoped<IPaymentConfirmationService, PaymentConfirmationService>();
        services.AddScoped<ISubscriptionQueryService, SubscriptionQueryService>();
        services.AddScoped<ISubscriptionLifecycleService, SubscriptionLifecycleService>();
        services.AddScoped<IUserResolutionService, UserResolutionService>();
        return services;
    }
}
