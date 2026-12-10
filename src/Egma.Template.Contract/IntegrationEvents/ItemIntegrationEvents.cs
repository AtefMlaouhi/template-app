namespace Egma.Template.Contract.IntegrationEvents;

using MassTransit;

[MessageUrn(MessageName)]
[EntityName(MessageName)]
public sealed record ItemCreatedIntegrationEvent(Guid ItemId, string Name) : IntegrationEvent
{
    public const string MessageName = "egma-template.item-created";
}

public sealed record ItemUpdatedIntegrationEvent(Guid ItemId, string Name) : IntegrationEvent;

public sealed record ItemDeletedIntegrationEvent(Guid ItemId) : IntegrationEvent;
