using System.ComponentModel.DataAnnotations;

namespace Egma.Technical.Configurations;

/// <summary>
/// Configuration options for Azure Service Bus connection and queue settings.
/// </summary>
public sealed class AzureServiceBusOptions
{
    /// <summary>
    /// Configuration section name in appsettings.
    /// </summary>
    public const string SectionName = "Messaging:AzureServiceBus";

    /// <summary>
    /// Gets or sets the Azure Service Bus connection string.
    /// </summary>
    [Required(ErrorMessage = "Azure Service Bus connection string is required")]
    public required string ConnectionString { get; set; }

    /// <summary>
    /// Gets or sets the Azure Service Bus queue name for notifications.
    /// </summary>
    [Required(ErrorMessage = "Azure Service Bus queue name is required")]
    public required string QueueName { get; set; } = "notifications";
}
