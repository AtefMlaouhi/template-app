namespace Egma.Template.Application.Abstractions.Messaging.Publisher;

using Contract.IntegrationEvents;

public interface IIntegrationEventPublisher
{
    Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEvent;
}
