using Egma.Technical.Abstractions.Messaging.Publisher;
using Egma.Technical.Messaging;
using MassTransit;

namespace Egma.Technical.Tests.Messaging;

public class MassTransitIntegrationEventPublisherTests
{
    [Fact]
    public async Task PublishAsync_ForwardsEventAndTokenAndWaitsForPublish()
    {
        using var cancellation = new CancellationTokenSource();
        var endpoint = Substitute.For<IPublishEndpoint>();
        var message = new IntegrationEvent(Guid.NewGuid());
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        endpoint.Publish(message, cancellation.Token).Returns(completion.Task);
        var publisher = new MassTransitIntegrationEventPublisher(endpoint);

        var publish = publisher.PublishAsync(message, cancellation.Token);

        Assert.False(publish.IsCompleted);
        await endpoint.Received(1).Publish(message, cancellation.Token);
        completion.SetResult();
        await publish.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PublishAsync_PropagatesPublishFailure()
    {
        var endpoint = Substitute.For<IPublishEndpoint>();
        var message = new IntegrationEvent(Guid.NewGuid());
        var exception = new InvalidOperationException("Publish failed");
        endpoint.Publish(message, CancellationToken.None).Returns(Task.FromException(exception));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new MassTransitIntegrationEventPublisher(endpoint).PublishAsync(message, CancellationToken.None));

        Assert.Same(exception, actual);
    }

    [Fact]
    public async Task PublishAsync_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var endpoint = Substitute.For<IPublishEndpoint>();
        var message = new IntegrationEvent(Guid.NewGuid());
        endpoint.Publish(message, cancellation.Token).Returns(Task.FromCanceled(cancellation.Token));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new MassTransitIntegrationEventPublisher(endpoint).PublishAsync(message, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        await endpoint.Received(1).Publish(message, cancellation.Token);
    }

    public sealed record IntegrationEvent(Guid Id) : IIntegrationEventMarker;
}
