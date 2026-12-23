using Egma.Technical.Abstractions.Messaging.Publisher;
using Egma.Technical.Messaging;
using Egma.Technical.Messaging.Notifications;

namespace Egma.Technical.Tests.Messaging;

public class ExternalBusMessageTests
{
    [Fact]
    public void From_ThenRead_RestoresAnIntegrationEvent()
    {
        var integrationEvent = new IntegrationEvent(Guid.NewGuid(), "Apple");

        var envelope = ExternalBusMessage.From(integrationEvent);

        Assert.Equal($"{typeof(IntegrationEvent).FullName}, {typeof(IntegrationEvent).Assembly.GetName().Name}", envelope.MessageType);
        Assert.Equal((integrationEvent, typeof(IntegrationEvent)), envelope.Read());
    }

    [Fact]
    public void From_ThenRead_RestoresANotification()
    {
        var notification = new Notification { Destination = NotificationDestination.External, CorrelationId = Guid.NewGuid() };

        Assert.Equal((notification, typeof(Notification)), ExternalBusMessage.From(notification).Read());
    }

    [Fact]
    public void From_SerializesTheRuntimeType()
    {
        IIntegrationEventMarker integrationEvent = new IntegrationEvent(Guid.NewGuid(), "Apple");

        var (message, type) = ExternalBusMessage.From(integrationEvent).Read();

        Assert.Equal(typeof(IntegrationEvent), type);
        Assert.Equal(integrationEvent, message);
    }

    [Fact]
    public void From_RejectsNull()
        => Assert.Throws<ArgumentNullException>(() => ExternalBusMessage.From(null!));

    [Theory]
    [InlineData("Unknown.Type, Unknown.Assembly")]
    [InlineData("System.Uri, System.Private.Uri")]
    [InlineData("")]
    public void Read_RejectsTypesThatAreNotKnownMessageContracts(string messageType)
    {
        var envelope = ExternalBusMessage.From(new IntegrationEvent(Guid.NewGuid(), "Apple")) with { MessageType = messageType };

        var exception = Assert.Throws<InvalidOperationException>(() => envelope.Read());

        Assert.Contains("cannot be relayed", exception.Message);
    }

    [Fact]
    public void Read_RejectsAnEmptyPayload()
    {
        var envelope = ExternalBusMessage.From(new IntegrationEvent(Guid.NewGuid(), "Apple")) with { Body = "null" };

        var exception = Assert.Throws<InvalidOperationException>(() => envelope.Read());

        Assert.Contains("Unable to deserialize", exception.Message);
    }

    public sealed record IntegrationEvent(Guid Id, string Name) : IIntegrationEventMarker;

    public sealed record Notification : INotification
    {
        public NotificationDestination Destination { get; set; }
        public Guid CorrelationId { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}
