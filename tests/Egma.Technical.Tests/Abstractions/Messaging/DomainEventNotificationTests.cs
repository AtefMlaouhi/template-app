using Egma.Technical.Abstractions.Messaging.DomainEvents;
using Egma.Technical.Domain.Core;
using MediatR;

namespace Egma.Technical.Tests.Abstractions.Messaging;

public class DomainEventNotificationTests
{
    [Fact]
    public void Create_WrapsRuntimeEventTypeAndPreservesInstance()
    {
        var domainEvent = new TestEvent();
        var first = Assert.IsType<DomainEventNotification<TestEvent>>(DomainEventNotification.Create(domainEvent));
        var second = Assert.IsType<DomainEventNotification<TestEvent>>(DomainEventNotification.Create(domainEvent));
        Assert.Same(domainEvent, first.DomainEvent);
        Assert.Same(domainEvent, second.DomainEvent);
        Assert.Throws<ArgumentNullException>(() => DomainEventNotification.Create(null!));
    }

    [Fact]
    public async Task HandlerBridge_PassesDomainEventAndCancellationToken()
    {
        var domainEvent = new TestEvent();
        using var cancellation = new CancellationTokenSource();
        var handler = new TestHandler();
        INotificationHandler<DomainEventNotification<TestEvent>> notificationHandler = handler;

        await notificationHandler.Handle(new DomainEventNotification<TestEvent>(domainEvent), cancellation.Token);

        Assert.Same(domainEvent, handler.ReceivedEvent);
        Assert.Equal(cancellation.Token, handler.ReceivedToken);
    }

    private sealed class TestEvent : DomainEvent;

    private sealed class TestHandler : IDomainEventHandler<TestEvent>
    {
        public TestEvent? ReceivedEvent { get; private set; }
        public CancellationToken ReceivedToken { get; private set; }

        public Task Handle(TestEvent domainEvent, CancellationToken cancellationToken)
        {
            ReceivedEvent = domainEvent;
            ReceivedToken = cancellationToken;
            return Task.CompletedTask;
        }
    }
}
