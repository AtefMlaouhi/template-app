using Egma.Technical.Messaging.Notifications;
using MassTransit;

namespace Egma.Technical.Tests.Messaging;

public class NotificationDestinationFilterTests
{
    [Theory]
    [InlineData(NotificationDestination.Internal, NotificationDestination.Internal)]
    [InlineData(NotificationDestination.External, NotificationDestination.External)]
    [InlineData(NotificationDestination.Both, NotificationDestination.Internal)]
    [InlineData(NotificationDestination.Both, NotificationDestination.External)]
    public async Task Send_AllowsMatchingOrBothDestination(
        NotificationDestination destination,
        NotificationDestination expectedDestination)
    {
        var notification = new TestNotification { Destination = destination };
        var context = Substitute.For<ConsumeContext<TestNotification>>();
        context.Message.Returns(notification);
        var next = Substitute.For<IPipe<ConsumeContext<TestNotification>>>();

        await new NotificationDestinationFilter<TestNotification>(expectedDestination).Send(context, next);

        await next.Received(1).Send(context);
    }

    [Theory]
    [InlineData(NotificationDestination.Internal, NotificationDestination.External)]
    [InlineData(NotificationDestination.External, NotificationDestination.Internal)]
    public async Task Send_RejectsMismatchedDestination(
        NotificationDestination destination,
        NotificationDestination expectedDestination)
    {
        var notification = new TestNotification { Destination = destination };
        var context = Substitute.For<ConsumeContext<TestNotification>>();
        context.Message.Returns(notification);
        var next = Substitute.For<IPipe<ConsumeContext<TestNotification>>>();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new NotificationDestinationFilter<TestNotification>(expectedDestination).Send(context, next));

        Assert.Contains(destination.ToString(), exception.Message);
        Assert.Contains(expectedDestination.ToString(), exception.Message);
        await next.DidNotReceive().Send(context);
    }

    [Fact]
    public void Constructor_RejectsBothAsExpectedDestination()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => new NotificationDestinationFilter<TestNotification>(NotificationDestination.Both));

        Assert.Equal("expectedDestination", exception.ParamName);
    }

    [Fact]
    public void Probe_ExposesExpectedDestination()
    {
        var context = Substitute.For<ProbeContext>();
        var filterScope = Substitute.For<ProbeContext>();
        context.CreateScope("filters").Returns(filterScope);

        new NotificationDestinationFilter<TestNotification>(NotificationDestination.External).Probe(context);

        filterScope.Received(1).Add("filterType", "notification-destination-filter");
        filterScope.Received(1).Add("expectedDestination", "External");
    }

    public sealed class TestNotification : INotification
    {
        public NotificationDestination Destination { get; set; }
        public Guid CorrelationId { get; } = Guid.NewGuid();
        public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;
    }
}
