using System.Collections.Concurrent;
using OpenTelemetry;

namespace Egma.Technical.Tests.Observability;

internal sealed class ExternalServiceTestExporter<T> : BaseExporter<T> where T : class
{
    internal ConcurrentBag<T> Items { get; } = [];

    public override ExportResult Export(in Batch<T> batch)
    {
        foreach (var item in batch)
            Items.Add(item);
        return ExportResult.Success;
    }
}
