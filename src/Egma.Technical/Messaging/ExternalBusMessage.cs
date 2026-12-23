using System.Text.Json;

namespace Egma.Technical.Messaging;

using Abstractions.Messaging.Publisher;
using Notifications;

// Envelope written to the outbox for messages bound to the external bus: it is archived first, then relayed.
public sealed record ExternalBusMessage(string MessageType, string Body)
{
    public static ExternalBusMessage From(object message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var type = message.GetType();
        return new ExternalBusMessage($"{type.FullName}, {type.Assembly.GetName().Name}", JsonSerializer.Serialize(message, type));
    }

    public (object Message, Type Type) Read()
    {
        // Only known message contracts are materialized: the type name comes from a broker message.
        var type = Type.GetType(MessageType) is { } candidate && IsRelayable(candidate)
            ? candidate
            : throw new InvalidOperationException($"Message type '{MessageType}' cannot be relayed to the external bus.");
        var message = JsonSerializer.Deserialize(Body, type)
            ?? throw new InvalidOperationException($"Unable to deserialize the '{MessageType}' message to relay.");
        return (message, type);
    }

    private static bool IsRelayable(Type type)
        => typeof(IIntegrationEventMarker).IsAssignableFrom(type) || typeof(INotification).IsAssignableFrom(type);
}
