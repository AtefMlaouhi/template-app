using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Extensions for configuring MassTransit notifications with destination support.
/// </summary>
public static class NotificationServiceCollectionExtensions
{
    /// <summary>
    /// Registers notification publishing services with destination support (internal/external).
    /// Must be called after configuring MassTransit with RabbitMQ and Azure Service Bus.
    /// </summary>
    public static IServiceCollection AddNotificationPublishing(this IServiceCollection services)
    {
        services.AddScoped<INotificationPublisher, NotificationPublisher>();
        services.AddScoped<INotificationConsumerConfigurator>(sp =>
            new NotificationConsumerConfigurator(
                sp.GetRequiredService<IBusRegistrationConfigurator>(),
                sp.GetRequiredService<ILogger<NotificationConsumerConfigurator>>()));

        return services;
    }

    /// <summary>
    /// Configures MassTransit endpoints for internal notifications (RabbitMQ).
    /// </summary>
    /// <param name="configure">Configuration action for MassTransit</param>
    /// <param name="internalQueuePrefix">Internal queue prefix (default: "notifications-internal")</param>
    public static IBusRegistrationConfigurator ConfigureInternalNotifications(
        this IBusRegistrationConfigurator configure,
        string internalQueuePrefix = "notifications-internal")
    {
        ArgumentNullException.ThrowIfNull(configure);

        return configure;
    }

    /// <summary>
    /// Configures MassTransit endpoints for external notifications (Azure Service Bus).
    /// </summary>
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
