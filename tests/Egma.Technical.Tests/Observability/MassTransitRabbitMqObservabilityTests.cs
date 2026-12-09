using System.Diagnostics;
using Egma.Technical.Observability;

namespace Egma.Technical.Tests.Observability;

[Collection("Transport observability listeners")]
public class MassTransitRabbitMqObservabilityTests
{
    [Fact]
    public void AddMassTransitRabbitMqObservability_RegistersListener()
    {
        using var activity = StartActivity("MassTransit", "send");

        Assert.Equal(ObservabilityConstants.RABBITMQ, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
    }

    [Theory]
    [InlineData("send", "send")]
    [InlineData("publish", "publish")]
    [InlineData("consume", "consume")]
    [InlineData("UnmatchedOperation", null)]
    public void MassTransitActivity_EnrichesOperation(string operationName, string? expectedOperation)
    {
        using var activity = StartActivity("MassTransit", operationName);

        Assert.Equal(ObservabilityConstants.RABBITMQ, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Equal(ObservabilityConstants.RABBITMQ, activity.GetTagItem(ObservabilityConstants.MESSAGING_SYSTEM));
        Assert.Equal("RabbitMQ", activity.GetTagItem("messaging.transport"));
        Assert.Equal(expectedOperation, activity.GetTagItem("messaging.operation"));
    }

    [Fact]
    public void MassTransitActivity_ExtractsMessageTypeFromExistingMessageTag()
    {
        using var activity = StartActivity(
            "MassTransit",
            "publish",
            new Dictionary<string, object?>
            {
                ["message.type"] = "OrderCreated"
            });

        Assert.Equal("OrderCreated", activity.GetTagItem("messaging.message_type"));
    }

    [Fact]
    public void MassTransitActivity_PreservesExistingMessageType()
    {
        using var activity = StartActivity(
            "MassTransit",
            "publish",
            new Dictionary<string, object?>
            {
                ["messaging.message_type"] = "ExistingType",
                ["message.type"] = "OtherType"
            });

        Assert.Equal("ExistingType", activity.GetTagItem("messaging.message_type"));
    }

    [Fact]
    public void RabbitMqActivity_EnrichesQueueDestination()
    {
        using var activity = StartActivity(
            "RabbitMQ.Client",
            "BasicPublish",
            new Dictionary<string, object?>
            {
                ["queue.name"] = "orders",
                ["routing_key"] = "orders.created"
            });

        Assert.Equal(ObservabilityConstants.RABBITMQ, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Equal("amqp", activity.GetTagItem(ObservabilityConstants.MESSAGING_SYSTEM));
        Assert.Equal("RabbitMQ", activity.GetTagItem("messaging.transport"));
        Assert.Equal("orders", activity.GetTagItem("messaging.rabbitmq.destination"));
    }

    [Fact]
    public void RabbitMqActivity_UsesRoutingKeyWhenQueueIsMissing()
    {
        using var activity = StartActivity(
            "RabbitMQ.Client",
            "BasicPublish",
            new Dictionary<string, object?>
            {
                ["routing_key"] = "orders.created"
            });

        Assert.Equal("orders.created", activity.GetTagItem("messaging.rabbitmq.destination"));
    }

    [Fact]
    public void OtherSource_IsNotEnriched()
    {
        using var activity = StartActivity("OtherSource", "send");

        Assert.Null(activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Null(activity.GetTagItem("messaging.operation"));
    }

    private static Activity StartActivity(
        string sourceName,
        string operationName,
        IEnumerable<KeyValuePair<string, object?>>? tags = null)
    {
        using var rabbitMqListener = MassTransitRabbitMqObservability.AddMassTransitRabbitMqObservability();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == sourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(listener);
        var source = new ActivitySource(sourceName);

        return source.StartActivity(
            operationName,
            ActivityKind.Internal,
            default(ActivityContext),
            tags) ?? throw new InvalidOperationException("The test activity was not sampled.");
    }
}
