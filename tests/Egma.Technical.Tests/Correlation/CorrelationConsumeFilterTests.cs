using Egma.Technical.Correlation;
using MassTransit;

namespace Egma.Technical.Tests.Correlation;

public class CorrelationConsumeFilterTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Send_FallsBackToConversationMessageOrGeneratedId(bool hasConversation, bool hasMessage)
    {
        var context = Substitute.For<ConsumeContext<Sample>>();
        var headers = Substitute.For<Headers>();
        context.Headers.Returns(headers);
        var conversation = Guid.NewGuid();
        var message = Guid.NewGuid();
        context.ConversationId.Returns(hasConversation ? conversation : null);
        context.MessageId.Returns(hasMessage ? message : null);
        var next = Substitute.For<IPipe<ConsumeContext<Sample>>>();
        string? during = null;
        next.Send(context).Returns(_ =>
        {
            during = CorrelationContext.Current;
            return Task.CompletedTask;
        });

        using (CorrelationContext.Begin("parent"))
        {
            await new CorrelationConsumeFilter<Sample>().Send(context, next);
            Assert.Equal("parent", CorrelationContext.Current);
        }

        if (hasConversation)
            Assert.Equal(conversation.ToString("N"), during);
        else if (hasMessage)
            Assert.Equal(message.ToString("N"), during);
        else
            Assert.True(Guid.TryParseExact(during, "N", out _));
    }

    [Fact]
    public async Task Send_RestoresOuterCorrelationWhenConsumerFails()
    {
        var context = Substitute.For<ConsumeContext<Sample>>();
        var headers = Substitute.For<Headers>();
        context.Headers.Returns(headers);
        headers.Get<string>(CorrelationContext.HeaderName, default!).Returns("message-id");
        var next = Substitute.For<IPipe<ConsumeContext<Sample>>>();
        next.Send(context).Returns(_ =>
        {
            Assert.Equal("message-id", CorrelationContext.Current);
            throw new InvalidOperationException("consumer failed");
        });

        using (CorrelationContext.Begin("parent"))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => new CorrelationConsumeFilter<Sample>().Send(context, next));
            Assert.Equal("parent", CorrelationContext.Current);
        }
    }

    public sealed record Sample;
}
