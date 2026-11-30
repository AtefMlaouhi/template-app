namespace Egma.Template.Application.Tests.Abstractions.Messaging;

using Application.Abstractions.Messaging.DomainEvents;
using Application.Abstractions.Messaging.Publisher;
using MediatR;

public class OrderedNotificationPublisherTest
{
    private readonly List<string> _calls = [];

    [Fact]
    public async Task Publish_RunsHandlersByOrderAttributeThenTypeName_WhateverTheRegistrationOrder()
    {
        object[] handlers = [new LastHandler(), new BHandler(), new FirstHandler(), new AHandler()];

        await new OrderedNotificationPublisher().Publish(
            handlers.Select(Executor),
            new TestNotification(),
            CancellationToken.None);

        _calls.Should().Equal(nameof(FirstHandler), nameof(AHandler), nameof(BHandler), nameof(LastHandler));
    }

    [Fact]
    public async Task Publish_WhenAHandlerFails_DoesNotRunTheNextOnes()
    {
        var failing = new NotificationHandlerExecutor(new AHandler(), (_, _) => throw new InvalidOperationException("boom"));

        var publish = () => new OrderedNotificationPublisher().Publish(
            [Executor(new BHandler()), failing], new TestNotification(), CancellationToken.None);

        await publish.Should().ThrowAsync<InvalidOperationException>();
        _calls.Should().BeEmpty();
    }

    private NotificationHandlerExecutor Executor(object handler)
        => new(handler, (_, _) =>
        {
            _calls.Add(handler.GetType().Name);
            return Task.CompletedTask;
        });

    private sealed record TestNotification : INotification;

    private sealed class AHandler;

    private sealed class BHandler;

    [DomainEventHandlerOrder(-1)]
    private sealed class FirstHandler;

    [DomainEventHandlerOrder(DomainEventHandlerOrderAttribute.IntegrationEvents)]
    private sealed class LastHandler;
}
