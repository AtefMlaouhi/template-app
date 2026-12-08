namespace Egma.Technical.Abstractions.Messaging;

/// <summary>
/// Specifies the destination for publishing an event: internal (RabbitMQ) or external (Azure Service Bus).
/// </summary>
public enum EventDestination
{
    /// <summary>Internal events on RabbitMQ for intra-application communication.</summary>
    Internal = 0,

    /// <summary>External events on Azure Service Bus for inter-application integration.</summary>
    External = 1,

    /// <summary>Publish to both RabbitMQ and Azure Service Bus.</summary>
    Both = 2
}
