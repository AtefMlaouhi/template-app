using Egma.Technical.Messaging;
using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Egma.Technical.Tests.Messaging;

public class ConsumerMemoryCleanupFilterTests
{
    [Fact]
    public async Task Send_CollectsAfterSuccessfulConsumption()
    {
        var context = Substitute.For<ConsumeContext<Message>>();
        var next = Substitute.For<IPipe<ConsumeContext<Message>>>();
        next.Send(context).Returns(Task.CompletedTask);
        var filter = new ConsumerMemoryCleanupFilter<Message>(
            NullLogger<ConsumerMemoryCleanupFilter<Message>>.Instance);
        var collections = GC.CollectionCount(GC.MaxGeneration);

        await filter.Send(context, next);

        Assert.True(GC.CollectionCount(GC.MaxGeneration) > collections);
        await next.Received(1).Send(context);
    }

    [Fact]
    public async Task Send_CollectsAfterFailedConsumptionAndPreservesException()
    {
        var context = Substitute.For<ConsumeContext<Message>>();
        var next = Substitute.For<IPipe<ConsumeContext<Message>>>();
        var exception = new InvalidOperationException("Consumer failed");
        next.Send(context).Returns(Task.FromException(exception));
        var filter = new ConsumerMemoryCleanupFilter<Message>(
            NullLogger<ConsumerMemoryCleanupFilter<Message>>.Instance);
        var collections = GC.CollectionCount(GC.MaxGeneration);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => filter.Send(context, next));

        Assert.Same(exception, actual);
        Assert.True(GC.CollectionCount(GC.MaxGeneration) > collections);
    }

    [Fact]
    public async Task Send_CollectsAfterCancellationAndPreservesToken()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var context = Substitute.For<ConsumeContext<Message>>();
        var next = Substitute.For<IPipe<ConsumeContext<Message>>>();
        next.Send(context).Returns(Task.FromCanceled(cancellation.Token));
        var filter = new ConsumerMemoryCleanupFilter<Message>(
            NullLogger<ConsumerMemoryCleanupFilter<Message>>.Instance);
        var collections = GC.CollectionCount(GC.MaxGeneration);

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => filter.Send(context, next));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.True(GC.CollectionCount(GC.MaxGeneration) > collections);
        await next.Received(1).Send(context);
    }

    [Fact]
    public async Task Send_WaitsForConsumerBeforeLoggingCleanup()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = Substitute.For<ConsumeContext<Message>>();
        var next = Substitute.For<IPipe<ConsumeContext<Message>>>();
        next.Send(context).Returns(completion.Task);
        var logger = Substitute.For<ILogger<ConsumerMemoryCleanupFilter<Message>>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        var filter = new ConsumerMemoryCleanupFilter<Message>(logger);

        var send = filter.Send(context, next);

        Assert.False(send.IsCompleted);
        Assert.DoesNotContain(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        completion.SetResult();
        await send.WaitAsync(TimeSpan.FromSeconds(5));

        var log = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Equal(LogLevel.Warning, log.GetArguments()[0]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(log.GetArguments()[2]);
        Assert.Contains(state, value => value.Key == "MessageType" && Equals(value.Value, nameof(Message)));
    }

    [Fact]
    public void Probe_ExposesMemoryCleanupFilterScope()
    {
        var context = Substitute.For<ProbeContext>();
        var filters = Substitute.For<ProbeContext>();
        context.CreateScope("filters").Returns(filters);

        new ConsumerMemoryCleanupFilter<Message>(
            NullLogger<ConsumerMemoryCleanupFilter<Message>>.Instance).Probe(context);

        filters.Received(1).Add("filterType", "consumerMemoryCleanup");
    }

    public sealed record Message;
}
