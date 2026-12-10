using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging.Notifications;

public static class NotificationServiceCollectionExtensions
{
    public static IServiceCollection AddNotificationPublishing(this IServiceCollection services)
    {
        services.AddScoped<INotificationConsumerConfigurator>(sp =>
            new NotificationConsumerConfigurator(
                sp.GetRequiredService<IBusRegistrationConfigurator>(),
                sp.GetRequiredService<ILogger<NotificationConsumerConfigurator>>()));

        return services;
    }

    /// <param name="configure">Configuration action for MassTransit</param>
    /// <param name="internalQueuePrefix">Internal queue prefix (default: "notifications-internal")</param>
    public static IBusRegistrationConfigurator ConfigureInternalNotifications(
        this IBusRegistrationConfigurator configure,
        string internalQueuePrefix = "notifications-internal")
    {
        ArgumentNullException.ThrowIfNull(configure);

        return configure;
    }

    /// <param name="configure">Configuration action for MassTransit</param>
    /// <param name="externalQueuePrefix">External queue prefix (default: "notifications-external")</param>
    public static IBusRegistrationConfigurator ConfigureExternalNotifications(
        this IBusRegistrationConfigurator configure,
        string externalQueuePrefix = "notifications-external")
    {
        ArgumentNullException.ThrowIfNull(configure);

        return configure;
    }
}
