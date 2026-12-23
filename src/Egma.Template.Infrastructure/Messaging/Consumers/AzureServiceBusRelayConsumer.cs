using MassTransit;

namespace Egma.Template.Infrastructure.Messaging.Consumers;

using Technical.Messaging;

// Relays archived outbox messages to Azure Service Bus. Delivery is at least once: external consumers must be idempotent.
internal sealed class AzureServiceBusRelayConsumer(IAzureBus azureBus) : IConsumer<ExternalBusMessage>
{
    public Task Consume(ConsumeContext<ExternalBusMessage> context)
    {
        var (message, type) = context.Message.Read();
        return azureBus.Publish(message, type, context.CancellationToken);
    }
}
