using Egma.Technical.Messaging.Notifications;
using MassTransit;
using Microsoft.Extensions.Logging;
using NSubstitute.Core;

namespace Egma.Technical.Tests.Messaging;

public class NotificationConsumerTests
{
    [Fact]
    public async Task Consume_HandlesNotificationAndLogsSuccess()
    {
        var notification = new TestNotification { Destination = NotificationDestination.Both };
        using var cancellation = new CancellationTokenSource();
        var context = Substitute.For<ConsumeContext<TestNotification>>();
        context.Message.Returns(notification);
        context.CancellationToken.Returns(cancellation.Token);
        var logger = CreateLogger();
        var consumer = new TestConsumer(logger);

        await consumer.Consume(context);

        Assert.Same(notification, consumer.HandledNotification);
        Assert.Equal(cancellation.Token, consumer.HandledCancellationToken);
        Assert.Equal(2, GetLogCalls(logger).Count);
        Assert.All(GetLogCalls(logger), call => Assert.Equal(LogLevel.Information, call.GetArguments()[0]));
    }

    [Fact]
    public async Task Consume_LogsAndRethrowsHandlerFailure()
    {
        var notification = new TestNotification { Destination = NotificationDestination.External };
        var context = Substitute.For<ConsumeContext<TestNotification>>();
        context.Message.Returns(notification);
        var logger = CreateLogger();
        var failure = new InvalidOperationException("Handler failed");
        var consumer = new TestConsumer(logger, (_, _) => Task.FromException(failure));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => consumer.Consume(context));

        Assert.Same(failure, actual);
        var logCalls = GetLogCalls(logger);
        Assert.Equal(2, logCalls.Count);
        Assert.Equal(LogLevel.Information, logCalls[0].GetArguments()[0]);
        Assert.Equal(LogLevel.Error, logCalls[1].GetArguments()[0]);
        Assert.Same(failure, logCalls[1].GetArguments()[3]);
    }

    [Fact]
    public void Constructor_RejectsNullLogger()
    {
        Assert.Throws<ArgumentNullException>(() => new TestConsumer(null!));
    }

    private static ILogger CreateLogger()
    {
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private static List<ICall> GetLogCalls(ILogger logger) =>
        logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log)).ToList();

    public sealed class TestNotification : INotification
    {
        public NotificationDestination Destination { get; set; }
        public Guid CorrelationId { get; } = Guid.NewGuid();
        public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;
    }

    private sealed class TestConsumer(
        ILogger logger,
        Func<TestNotification, CancellationToken, Task>? handler = null)
        : NotificationConsumerBase<TestNotification>(logger)
    {
        public TestNotification? HandledNotification { get; private set; }
        public CancellationToken HandledCancellationToken { get; private set; }

        protected override Task HandleNotificationAsync(
            TestNotification notification,
            CancellationToken cancellationToken)
        {
            HandledNotification = notification;
            HandledCancellationToken = cancellationToken;
            return handler?.Invoke(notification, cancellationToken) ?? Task.CompletedTask;
        }
    }
}
