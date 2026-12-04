using MassTransit;

namespace Egma.Technical.Messaging;

public sealed partial class ConsumerMemoryCleanupFilter<T>(
    ILogger<ConsumerMemoryCleanupFilter<T>> logger) : IFilter<ConsumeContext<T>>
    where T : class
{
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        try
        {
            await next.Send(context);
        }
        finally
        {
            LogForcedCollection(logger, typeof(T).Name);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: false);
        }
    }

    public void Probe(ProbeContext context)
        => context.CreateFilterScope("consumerMemoryCleanup");

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Forcing a full process-wide GC after consuming {MessageType}. Disable Messaging:ForceGcAfterConsume outside diagnostics.")]
    private static partial void LogForcedCollection(ILogger logger, string messageType);
}
