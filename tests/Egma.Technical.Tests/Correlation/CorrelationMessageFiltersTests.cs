using System.Collections.Concurrent;
using Egma.Technical.Correlation;
using MassTransit;
using MassTransit.Testing;

namespace Egma.Technical.Tests.Correlation;

public class CorrelationMessageFiltersTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("existing", false)]
    public async Task SendFilter_PropagatesCorrelationOnlyWhenHeaderIsMissing(string? header, bool shouldSet)
    {
        var context = Substitute.For<SendContext<FirstMessage>>();
        var headers = Substitute.For<SendHeaders>();
        context.Headers.Returns(headers);
        headers.Get<string>(CorrelationContext.HeaderName, default!).Returns(header);
        var next = Substitute.For<IPipe<SendContext<FirstMessage>>>();

        using (CorrelationContext.Begin("corr-1"))
        {
            await new CorrelationSendFilter<FirstMessage>().Send(context, next);
        }

        if (shouldSet)
            headers.Received(1).Set(CorrelationContext.HeaderName, "corr-1");
        else
            headers.DidNotReceive().Set(CorrelationContext.HeaderName, Arg.Any<object>());
        await next.Received(1).Send(context);
    }

    [Fact]
    public void Filters_ExposeTheirProbeScopes()
    {
        var context = Substitute.For<ProbeContext>();
        var filters = Substitute.For<ProbeContext>();
        context.CreateScope("filters").Returns(filters);

        new CorrelationSendFilter<FirstMessage>().Probe(context);
        new CorrelationPublishFilter<FirstMessage>().Probe(context);
        new CorrelationConsumeFilter<FirstMessage>().Probe(context);

        filters.Received(1).Add("filterType", "correlationSend");
        filters.Received(1).Add("filterType", "correlationPublish");
        filters.Received(1).Add("filterType", "correlationConsume");
    }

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
