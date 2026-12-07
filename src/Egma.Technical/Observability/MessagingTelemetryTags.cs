namespace Egma.Technical.Observability;

/// <summary>
/// OpenTelemetry tag constants for messaging systems.
/// Follows the OpenTelemetry Semantic Conventions for messaging.
/// Reference: https://opentelemetry.io/docs/specs/semconv/messaging/messaging-spans/
/// </summary>
internal static class MessagingTelemetryTags
{
    // Messaging System Tags
    internal const string MESSAGING_SYSTEM = "messaging.system";
    internal const string MESSAGING_DESTINATION = "messaging.destination";
    internal const string MESSAGING_MESSAGE_TYPE = "messaging.message_type";
    internal const string MESSAGING_MESSAGE_ID = "messaging.message_id";
    internal const string MESSAGING_OPERATION = "messaging.operation";

    // RabbitMQ Specific Tags
    internal const string MESSAGING_RABBITMQ_SYSTEM = "rabbitmq";
    internal const string MESSAGING_RABBITMQ_EXCHANGE = "messaging.rabbitmq.exchange";
    internal const string MESSAGING_RABBITMQ_ROUTING_KEY = "messaging.rabbitmq.routing_key";
    internal const string MESSAGING_RABBITMQ_QUEUE = "messaging.rabbitmq.queue";
    internal const string MESSAGING_RABBITMQ_DESTINATION = "messaging.destination";

    // Azure Service Bus Specific Tags
    internal const string MESSAGING_AZUREBUS_SYSTEM = "azure-service-bus";
    internal const string MESSAGING_AZUREBUS_QUEUE = "messaging.azurebus.queue";
    internal const string MESSAGING_AZUREBUS_ENDPOINT = "messaging.azurebus.endpoint";

    // Network/Protocol Tags
    internal const string NETWORK_PROTOCOL_VERSION = "network.protocol.version";
    internal const string SERVER_ADDRESS = "server.address";
    internal const string SERVER_PORT = "server.port";

    // Error Tags
    internal const string ERROR_ATTRIBUTE = "error";
    internal const string ERROR_TYPE = "error.type";

    // Notification Specific Tags
    internal const string NOTIFICATION_DESTINATION = "notification.destination";
    internal const string NOTIFICATION_OPERATION_PUBLISH = "publish";
    internal const string NOTIFICATION_OPERATION_ROUTE = "route";
    internal const string NOTIFICATION_OPERATION_SEND = "send";

    // Destination Values
    internal const string DESTINATION_INTERNAL = "Internal";
    internal const string DESTINATION_EXTERNAL = "External";
    internal const string DESTINATION_BOTH = "Both";
}
