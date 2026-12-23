using Egma.Technical.Messaging;
using Egma.Template.Contract.IntegrationEvents;
using Egma.Template.Infrastructure.Messaging;
using Egma.Template.Infrastructure.Messaging.Consumers;
using MassTransit;

namespace Egma.Template.Infrastructure.Tests.Messaging;

public class AzureServiceBusRelayConsumerTests
{
    [Fact]
    public async Task Consume_PublishesTheArchivedMessageOnAzureServiceBus()
    {
        using var cancellation = new CancellationTokenSource();
        var azureBus = Substitute.For<IAzureBus>();
        var integrationEvent = new ItemCreatedIntegrationEvent(Guid.NewGuid(), "Apple");
        var context = Substitute.For<ConsumeContext<ExternalBusMessage>>();
        context.Message.Returns(ExternalBusMessage.From(integrationEvent));
        context.CancellationToken.Returns(cancellation.Token);

        await new AzureServiceBusRelayConsumer(azureBus).Consume(context);

        await azureBus.Received(1).Publish(integrationEvent, typeof(ItemCreatedIntegrationEvent), cancellation.Token);
    }
}
