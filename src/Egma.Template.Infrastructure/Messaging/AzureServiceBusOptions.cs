using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Infrastructure.Messaging;

/// <summary>
/// Configuration options for Azure Service Bus transport in MassTransit.
/// </summary>
public sealed class AzureServiceBusOptions
{
    public const string SectionName = "Messaging:AzureServiceBus";

    /// <summary>
    /// Connection string for Azure Service Bus namespace.
    /// Format: "Endpoint=sb://[namespace].servicebus.windows.net/;SharedAccessKeyName=[key-name];SharedAccessKey=[key-value]"
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// HTTP administration port used only with UseDevelopmentEmulator=true.
    /// </summary>
    [Range(1, 65535)]
    public int EmulatorManagementPort { get; set; } = 5300;
}
