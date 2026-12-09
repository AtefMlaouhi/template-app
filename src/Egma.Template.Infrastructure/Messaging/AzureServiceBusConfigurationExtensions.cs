using System.Data.Common;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using MassTransit;
using Microsoft.Extensions.Hosting;

namespace Egma.Template.Infrastructure.Messaging;

internal static class AzureServiceBusConfigurationExtensions
{
    internal static bool ConfigureAzureServiceBusHost(
        this IServiceBusBusFactoryConfigurator bus,
        AzureServiceBusOptions options,
        IHostEnvironment environment)
    {
        var connectionString = options.ConnectionString!.Trim();
        var properties = ServiceBusConnectionStringProperties.Parse(connectionString);
        var managementConnectionString = new DbConnectionStringBuilder
        {
            ConnectionString = connectionString
        };
        if (!managementConnectionString.TryGetValue("UseDevelopmentEmulator", out var value)
            || value is not string emulator
            || !bool.Parse(emulator))
        {
            bus.Host(connectionString);
            return false;
        }

        if (!environment.IsEnvironment("Localhost"))
            throw new InvalidOperationException(
                "Azure Service Bus emulator is only allowed in the Localhost environment. Remove UseDevelopmentEmulator=true and configure an Azure Service Bus namespace for other environments.");

        managementConnectionString["Endpoint"] = new UriBuilder(properties.Endpoint)
        {
            Port = options.EmulatorManagementPort
        }.Uri.AbsoluteUri;

        bus.Host(properties.Endpoint,
            new ServiceBusClient(connectionString),
            new ServiceBusAdministrationClient(managementConnectionString.ConnectionString));
        bus.ConfigureEmulatorQueue();
        return true;
    }

    internal static void ConfigureEmulatorQueue(this IServiceBusEndpointConfigurator endpoint)
    {
        endpoint.DefaultMessageTimeToLive = TimeSpan.FromHours(1);
        endpoint.AutoDeleteOnIdle = TimeSpan.FromHours(1);
    }
}
