using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Infrastructure.Messaging;

/// <summary>
/// Configuration options for Azure Service Bus transport in MassTransit.
/// </summary>
public sealed class AzureServiceBusOptions
{
    public const string SectionName = "AzureServiceBus";

    /// <summary>
    /// Connection string for Azure Service Bus namespace.
    /// Format: "Endpoint=sb://[namespace].servicebus.windows.net/;SharedAccessKeyName=[key-name];SharedAccessKey=[key-value]"
    /// </summary>
    [Required(ErrorMessage = "AzureServiceBus connection string is required when Azure Service Bus transport is enabled.")]
    public string ConnectionString { get; set; } = default!;
}
