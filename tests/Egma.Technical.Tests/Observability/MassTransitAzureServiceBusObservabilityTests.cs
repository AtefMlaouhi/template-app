using System.Diagnostics;
using Egma.Technical.Observability;

namespace Egma.Technical.Tests.Observability;

[Collection("Transport observability listeners")]
public class MassTransitAzureServiceBusObservabilityTests
{
    [Fact]
    public void AddMassTransitAzureServiceBusObservability_RegistersListener()
    {
        using var activity = StartActivity("MassTransit", "send");

        Assert.Equal(ObservabilityConstants.AZURE_SERVICE_BUS, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
    }

    [Theory]
    [InlineData("send", "send")]
    [InlineData("publish", "publish")]
    [InlineData("consume", "receive")]
    [InlineData("receive", "receive")]
    [InlineData("UnmatchedOperation", null)]
    public void MassTransitActivity_EnrichesOperation(string operationName, string? expectedOperation)
    {
        using var activity = StartActivity("MassTransit", operationName);

        Assert.Equal(ObservabilityConstants.AZURE_SERVICE_BUS, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Equal(ObservabilityConstants.AZURE_SERVICE_BUS, activity.GetTagItem(ObservabilityConstants.MESSAGING_SYSTEM));
        Assert.Equal("Azure Service Bus", activity.GetTagItem("messaging.transport"));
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
    public void MassTransitActivity_ExtractsFirstTypeTagWhenMessageTagExists()
    {
        using var activity = StartActivity(
            "MassTransit",
            "publish",
            new Dictionary<string, object?>
            {
                ["event.type"] = "OrderCreated",
                ["message.name"] = "order"
            });

        Assert.Equal("OrderCreated", activity.GetTagItem("messaging.message_type"));
    }

    [Fact]
    public void AzureServiceBusActivity_EnrichesDestinationAndSubscription()
    {
        using var activity = StartActivity(
            "Azure.Messaging.ServiceBus",
            "ProcessMessage",
            new Dictionary<string, object?>
            {
                ["queue.name"] = "orders",
                ["subscription.name"] = "billing"
            });

        Assert.Equal(ObservabilityConstants.AZURE_SERVICE_BUS, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Equal("azure_service_bus", activity.GetTagItem(ObservabilityConstants.MESSAGING_SYSTEM));
        Assert.Equal("Azure Service Bus", activity.GetTagItem("messaging.transport"));
        Assert.Equal("orders", activity.GetTagItem("messaging.azure_service_bus.destination"));
        Assert.Equal("billing", activity.GetTagItem("messaging.azure_service_bus.subscription"));
    }

    [Theory]
    [InlineData("entity.name")]
    [InlineData("topic.name")]
    public void AzureServiceBusActivity_ExtractsEntityOrTopicWithoutSubscription(string tag)
    {
        using var activity = StartActivity(
            "Azure.Messaging.ServiceBus",
            "SendMessage",
            new Dictionary<string, object?> { [tag] = "events" });

        Assert.Equal("events", activity.GetTagItem("messaging.azure_service_bus.destination"));
        Assert.Null(activity.GetTagItem("messaging.azure_service_bus.subscription"));
    }

    [Fact]
    public void AzureServiceBusActivity_DoesNotInventDestinationOrSubscription()
    {
        using var activity = StartActivity("Azure.Messaging.ServiceBus", "SendMessage");

        Assert.Null(activity.GetTagItem("messaging.azure_service_bus.destination"));
        Assert.Null(activity.GetTagItem("messaging.azure_service_bus.subscription"));
        Assert.Equal("azure_service_bus", activity.GetTagItem(ObservabilityConstants.MESSAGING_SYSTEM));
    }

    [Fact]
    public void OtherSource_IsNotEnriched()
    {
        using var activity = StartActivity("OtherSource", "send");

        Assert.Null(activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        Assert.Null(activity.GetTagItem("messaging.operation"));
    }

    [Fact]
    public void ObservabilityConstants_ExposeAzureServiceBusName()
    {
        Assert.Equal("Azure Service Bus", ObservabilityConstants.AZURE_SERVICE_BUS);
    }

    private static Activity StartActivity(
        string sourceName,
        string operationName,
        IEnumerable<KeyValuePair<string, object?>>? tags = null)
    {
        using var serviceBusListener = MassTransitAzureServiceBusObservability
            .AddMassTransitAzureServiceBusObservability();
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
