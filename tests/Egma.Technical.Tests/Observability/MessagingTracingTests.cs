using System.Diagnostics;
using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;
using Microsoft.AspNetCore.Builder;

namespace Egma.Technical.Tests.Observability;

[Collection("Presentation configuration")]
public class MessagingTracingTests
{
    [Theory]
    [InlineData("RabbitMQ.Client.Publisher", ActivityKind.Producer)]
    [InlineData("RabbitMQ.Client.Subscriber", ActivityKind.Consumer)]
    public async Task RabbitMqActivities_AreTaggedWithRabbitMqPeerService(string sourceName, ActivityKind kind)
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddMessagingTracing(new ObservabilityConfiguration(), new Uri("http://127.0.0.1:1"));
        await using var app = builder.Build();
        await app.StartAsync();
        using var source = new ActivitySource(sourceName);
        using var activity = source.StartActivity("rabbitmq-test", kind);

        Assert.NotNull(activity);
        activity.Stop();

        Assert.Equal(ObservabilityConstants.RABBITMQ, activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
        await app.StopAsync();
    }
}
