using System.Collections.Concurrent;
using Egma.Template.Infrastructure.Correlation;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Egma.Template.Infrastructure.Tests.Correlation;

public class CorrelationMessageFiltersTests
{
    [Fact]
    public async Task MessagePublishedWithinCorrelation_IsConsumedWithSameCorrelation_AndPropagatedToNestedMessages()
    {
        await using var provider = CreateProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        using (CorrelationContext.Begin("corr-1"))
        {
            await harness.Bus.Publish(new FirstMessage());
        }

        Assert.True(await harness.Consumed.Any<SecondMessage>());
        Assert.Equal("corr-1", CorrelationProbe.Seen[nameof(FirstMessage)]);
        Assert.Equal("corr-1", CorrelationProbe.Seen[nameof(SecondMessage)]);
        Assert.Null(CorrelationContext.Current);
    }

    [Fact]
    public async Task MessagePublishedWithoutCorrelation_UsesConversationId()
    {
        await using var provider = CreateProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(new FirstMessage());

        Assert.True(await harness.Consumed.Any<SecondMessage>());
        var consumed = harness.Consumed.Select<FirstMessage>().Single();
        Assert.Equal(consumed.Context.ConversationId!.Value.ToString("N"), CorrelationProbe.Seen[nameof(FirstMessage)]);
        Assert.Equal(CorrelationProbe.Seen[nameof(FirstMessage)], CorrelationProbe.Seen[nameof(SecondMessage)]);
    }

    private static ServiceProvider CreateProvider()
    {
        CorrelationProbe.Seen.Clear();
        return new ServiceCollection()
            .AddMassTransitTestHarness(configurator =>
            {
                configurator.AddConsumer<CorrelationProbe>();
                configurator.UsingInMemory((context, bus) =>
                {
                    bus.UseCorrelationFilters(context);
                    bus.ConfigureEndpoints(context);
                });
            })
            .BuildServiceProvider(true);
    }

    public sealed record FirstMessage;

    public sealed record SecondMessage;

    public sealed class CorrelationProbe : IConsumer<FirstMessage>, IConsumer<SecondMessage>
    {
        public static readonly ConcurrentDictionary<string, string?> Seen = new();

        public async Task Consume(ConsumeContext<FirstMessage> context)
        {
            Seen[nameof(FirstMessage)] = CorrelationContext.Current;
            await context.Publish(new SecondMessage());
        }

        public Task Consume(ConsumeContext<SecondMessage> context)
        {
            Seen[nameof(SecondMessage)] = CorrelationContext.Current;
            return Task.CompletedTask;
        }
    }
}
