namespace Egma.Template.Application.Features.Outbox;

using Egma.Technical.Messaging;
using Contract.IntegrationEvents;

public sealed class OutboxReplayMessageRegistry : IOutboxReplayMessageRegistry
{
    private static readonly IReadOnlyList<OutboxReplayMessageRegistration> Registrations =
    [
        new(typeof(ItemCreatedIntegrationEvent), OutboxReplayMode.Publish),
        new(typeof(ItemUpdatedIntegrationEvent), OutboxReplayMode.Publish),
        new(typeof(ItemDeletedIntegrationEvent), OutboxReplayMode.Publish)
    ];

    public OutboxReplayMessageRegistration? Resolve(string messageType)
        => Registrations.FirstOrDefault(registration =>
            messageType.Contains(registration.MessageType.Name, StringComparison.Ordinal));
}
