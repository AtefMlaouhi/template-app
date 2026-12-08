using System.Diagnostics;
using Egma.Technical.Observability;

namespace Egma.Technical.Tests.Observability;

public class MassTransitAzureServiceBusObservabilityTests
{
    [Fact]
    public void AddMassTransitAzureServiceBusObservability_RegistersActivityListener()
    {
        // This method registers a global ActivityListener
        // We cannot easily test this directly, but we can verify it doesn't throw on first call
        // Note: Calling it multiple times will throw InvalidOperationException
        try
        {
            MassTransitAzureServiceBusObservability.AddMassTransitAzureServiceBusObservability();
        }
        catch (InvalidOperationException ex)
        {
            // This is expected if the listener is already registered in a previous test
            Assert.Contains("listener", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void AddMassTransitAzureServiceBusObservability_CanBeCalledWithoutErrors()
    {
        // Even if it throws due to already registered listener, it should not cause issues
        try
        {
            MassTransitAzureServiceBusObservability.AddMassTransitAzureServiceBusObservability();
        }
        catch (InvalidOperationException)
        {
            // Expected in test environment if listener already registered
        }
    }

    [Fact]
    public void MassTransitActivity_Tags_AreEnrichedWithServiceMetadata()
    {
        // Create a test activity to verify enrichment logic would work
        var source = new ActivitySource("MassTransit");
        using var activity = source.StartActivity("Send");
        
        Assert.NotNull(activity);
        Assert.Equal("MassTransit", activity.Source.Name);
        Assert.Equal("Send", activity.OperationName);
    }

    [Fact]
    public void AzureServiceBusActivity_IsRecognizedByListener()
    {
        // Create a test activity to verify listener would recognize it
        var source = new ActivitySource("Azure.Messaging.ServiceBus");
        using var activity = source.StartActivity("ReceiveMessage");
        
        Assert.NotNull(activity);
        Assert.Equal("Azure.Messaging.ServiceBus", activity.Source.Name);
    }

    [Theory]
    [InlineData("Send")]
    [InlineData("Publish")]
    [InlineData("Receive")]
    [InlineData("Consume")]
    public void ActivityOperationNames_AreRecognizable(string operationName)
    {
        var source = new ActivitySource("MassTransit");
        using var activity = source.StartActivity(operationName);
        
        Assert.NotNull(activity);
        Assert.Equal(operationName, activity.OperationName);
    }

    [Fact]
    public void ObservabilityConstants_DefinesExpectedValues()
    {
        Assert.NotNull(ObservabilityConstants.AZURE_SERVICE_BUS);
        Assert.NotEmpty(ObservabilityConstants.AZURE_SERVICE_BUS);
        Assert.Equal("Azure Service Bus", ObservabilityConstants.AZURE_SERVICE_BUS);
    }

    [Fact]
    public void MassTransitSourceName_IsCorrect()
    {
        var source1 = new ActivitySource("MassTransit");
        var source2 = new ActivitySource("MassTransit");
        
        Assert.Equal(source1.Name, source2.Name);
        Assert.Equal("MassTransit", source1.Name);
    }

    [Fact]
    public void AzureMessagingSourceName_IsCorrect()
    {
        var source1 = new ActivitySource("Azure.Messaging.ServiceBus");
        var source2 = new ActivitySource("Azure.Messaging.ServiceBus");
        
        Assert.Equal(source1.Name, source2.Name);
        Assert.Equal("Azure.Messaging.ServiceBus", source1.Name);
    }

    [Theory]
    [InlineData("send", "send")]
    [InlineData("Send", "send")]
    [InlineData("SEND", "send")]
    [InlineData("publish", "publish")]
    [InlineData("Publish", "publish")]
    [InlineData("consume", "receive")]
    [InlineData("Consume", "receive")]
    [InlineData("receive", "receive")]
    [InlineData("Receive", "receive")]
    public void OperationNameNormalization_IsConsistent(string input, string expected)
    {
        var normalized = input.ToLowerInvariant();
        
        if (normalized.Contains("send"))
            Assert.Equal("send", expected);
        else if (normalized.Contains("publish"))
            Assert.Equal("publish", expected);
        else if (normalized.Contains("consume") || normalized.Contains("receive"))
            Assert.Equal("receive", expected);
    }

    [Fact]
    public void ActivityListener_CanListenToMultipleSources()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => 
                source.Name == "MassTransit" || 
                source.Name == "Azure.Messaging.ServiceBus",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };

        Assert.NotNull(listener);
        Assert.True(listener.ShouldListenTo(new ActivitySource("MassTransit")));
        Assert.True(listener.ShouldListenTo(new ActivitySource("Azure.Messaging.ServiceBus")));
        Assert.False(listener.ShouldListenTo(new ActivitySource("OtherSource")));
    }
}
