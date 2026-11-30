using MassTransit;
using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Messaging.Consumers;

using Contract.IntegrationEvents;

/// <summary>
/// Example consumer of an integration event, in the same application (in real life, usually another service).
/// Runs behind the EF inbox: a message delivered twice is processed once.
/// </summary>
internal sealed partial class ItemCreatedConsumer(ILogger<ItemCreatedConsumer> logger) : IConsumer<ItemCreatedIntegrationEvent>
{
    public Task Consume(ConsumeContext<ItemCreatedIntegrationEvent> context)
    {
        LogItemCreated(logger, context.Message.ItemId, context.Message.Name);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Item {ItemId} ({Name}) was created")]
    private static partial void LogItemCreated(ILogger logger, Guid itemId, string name);
}
