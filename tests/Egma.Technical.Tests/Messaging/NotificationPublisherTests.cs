using Egma.Technical.Messaging;
using Egma.Technical.Messaging.Notifications;
using MassTransit;

namespace Egma.Technical.Tests.Messaging;

public class NotificationPublisherTests
{
    [Theory]
    [InlineData(NotificationDestination.Internal, 1, 0)]
    [InlineData(NotificationDestination.External, 0, 1)]
    [InlineData(NotificationDestination.Both, 1, 1)]
    public async Task PublishAsync_RoutesExternalDestinationsThroughTheRelayEnvelope(
        NotificationDestination destination, int published, int relayed)
    {
        var endpoint = Substitute.For<IPublishEndpoint>();
        var notification = new Notification { Destination = destination, CorrelationId = Guid.NewGuid() };
        var envelopes = new List<ExternalBusMessage>();
        await endpoint.Publish(Arg.Do<ExternalBusMessage>(envelopes.Add), CancellationToken.None);

        await new NotificationPublisher(endpoint).PublishAsync(notification, CancellationToken.None);

        await endpoint.Received(published).Publish(notification, CancellationToken.None);
        Assert.Equal(relayed, envelopes.Count);
        Assert.All(envelopes, envelope => Assert.Equal((notification, typeof(Notification)), envelope.Read()));
    }

    [Fact]
    public async Task PublishFireAndForgetAsync_DoesNotPropagatePublishFailure()
    {
        var endpoint = Substitute.For<IPublishEndpoint>();
        var notification = new Notification();
        endpoint.Publish(notification, CancellationToken.None).Returns(Task.FromException(new InvalidOperationException("Publish failed")));

        await new NotificationPublisher(endpoint).PublishFireAndForgetAsync(notification, CancellationToken.None);

        await endpoint.Received(1).Publish(notification, CancellationToken.None);
    }

    [Fact]
    public async Task PublishFireAndForgetAsync_PublishesTheNotification()
    {
        using var cancellation = new CancellationTokenSource();
        var endpoint = Substitute.For<IPublishEndpoint>();
        var notification = new Notification();

        await new NotificationPublisher(endpoint).PublishFireAndForgetAsync(notification, cancellation.Token);

        await endpoint.Received(1).Publish(notification, cancellation.Token);
    }

    [Fact]
    public async Task PublishFireAndForgetAsync_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var endpoint = Substitute.For<IPublishEndpoint>();
        var notification = new Notification();
        endpoint.Publish(notification, cancellation.Token).Returns(Task.FromCanceled(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new NotificationPublisher(endpoint).PublishFireAndForgetAsync(notification, cancellation.Token));
    }

    [Fact]
    public async Task PublishAsync_RejectsAnInvalidDestination()
    {
        var endpoint = Substitute.For<IPublishEndpoint>();
        var notification = new Notification { Destination = (NotificationDestination)99 };

        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new NotificationPublisher(endpoint).PublishAsync(notification, CancellationToken.None));

        Assert.Equal((NotificationDestination)99, exception.ActualValue);
        Assert.Empty(endpoint.ReceivedCalls());
    }

    [Fact]
    public async Task Publish_RejectsNullNotification()
    {
        var publisher = new NotificationPublisher(Substitute.For<IPublishEndpoint>());

        await Assert.ThrowsAsync<ArgumentNullException>(() => publisher.PublishAsync<Notification>(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>(() => publisher.PublishFireAndForgetAsync<Notification>(null!, CancellationToken.None));
    }

    public sealed record Notification : INotification
    {
        public NotificationDestination Destination { get; set; }
        public Guid CorrelationId { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}
