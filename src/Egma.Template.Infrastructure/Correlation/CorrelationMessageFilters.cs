using MassTransit;
using SerilogLogContext = Serilog.Context.LogContext;

namespace Egma.Template.Infrastructure.Correlation;

/// <summary>
/// Adds the current correlation id as the <c>x-correlation-id</c> header of outgoing messages (sent or published,
/// including through the bus outbox).
/// </summary>
public sealed class CorrelationSendFilter<T> : IFilter<SendContext<T>>
    where T : class
{
    public Task Send(SendContext<T> context, IPipe<SendContext<T>> next)
    {
        CorrelationHeaders.Apply(context);
        return next.Send(context);
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationSend");
}

public sealed class CorrelationPublishFilter<T> : IFilter<PublishContext<T>>
    where T : class
{
    public Task Send(PublishContext<T> context, IPipe<PublishContext<T>> next)
    {
        CorrelationHeaders.Apply(context);
        return next.Send(context);
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationPublish");
}

/// <summary>
/// Restores the correlation id of a consumed message (header, else conversation id, else message id) and pushes
/// <c>MessageId</c>, <c>ConversationId</c> and <c>MessageType</c> to the log context while the message is consumed.
/// </summary>
public sealed class CorrelationConsumeFilter<T> : IFilter<ConsumeContext<T>>
    where T : class
{
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        var correlationId = context.Headers.Get<string>(CorrelationContext.HeaderName);
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = (context.ConversationId ?? context.MessageId ?? NewId.NextGuid()).ToString("N");
        }

        using (CorrelationContext.Begin(correlationId))
        using (SerilogLogContext.PushProperty("MessageId", context.MessageId))
        using (SerilogLogContext.PushProperty("ConversationId", context.ConversationId))
        using (SerilogLogContext.PushProperty("MessageType", typeof(T).Name))
        {
            await next.Send(context);
        }
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationConsume");
}

public static class CorrelationMessageFilterExtensions
{
    public static void UseCorrelationFilters(this IBusFactoryConfigurator configurator, IRegistrationContext context)
    {
        configurator.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);
        configurator.UseSendFilter(typeof(CorrelationSendFilter<>), context);
        configurator.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
    }
}

internal static class CorrelationHeaders
{
    internal static void Apply(SendContext context)
    {
        if (CorrelationContext.Current is { } correlationId
            && string.IsNullOrEmpty(context.Headers.Get<string>(CorrelationContext.HeaderName)))
        {
            context.Headers.Set(CorrelationContext.HeaderName, correlationId);
        }
    }
}
