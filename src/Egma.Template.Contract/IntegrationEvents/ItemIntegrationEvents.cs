namespace Egma.Template.Contract.IntegrationEvents;

using MassTransit;

/// <summary>
/// Published on RabbitMQ once an item creation is committed (outbox). The URN and the exchange name are fixed so that
/// external consumers never depend on this namespace: declare the same <c>[MessageUrn]</c> and <c>[EntityName]</c> on their side.
/// </summary>
[MessageUrn(MessageName)]
[EntityName(MessageName)]
public sealed record ItemCreatedIntegrationEvent(Guid ItemId, string Name) : IntegrationEvent
{
    public const string MessageName = "egma-template.item-created";
}

public sealed record ItemUpdatedIntegrationEvent(Guid ItemId, string Name) : IntegrationEvent;

public sealed record ItemDeletedIntegrationEvent(Guid ItemId) : IntegrationEvent;
