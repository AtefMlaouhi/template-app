using Serilog.Context;

namespace Egma.Technical.Correlation;

public static class CorrelationContext
{
    public const string HeaderName = "x-correlation-id";
    public const string LogPropertyName = "CorrelationId";

    private static readonly AsyncLocal<string?> CurrentCorrelationId = new();

    public static string? Current => CurrentCorrelationId.Value;

    public static IDisposable Begin(string correlationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);

        var previous = CurrentCorrelationId.Value;
        CurrentCorrelationId.Value = correlationId;
        return new Scope(previous, LogContext.PushProperty(LogPropertyName, correlationId));
    }

    private sealed class Scope(string? previous, IDisposable logContext) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            logContext.Dispose();
            CurrentCorrelationId.Value = previous;
        }
    }
}
