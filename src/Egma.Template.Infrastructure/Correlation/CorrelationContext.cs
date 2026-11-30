using Serilog.Context;

namespace Egma.Template.Infrastructure.Correlation;

/// <summary>
/// Ambient correlation id of the current unit of work (HTTP request, Hangfire job or MassTransit message).
/// Set by the HTTP middleware and the Hangfire/MassTransit filters; read when enqueuing jobs or sending messages
/// so the id flows across process boundaries. Also pushed to the Serilog <see cref="LogContext"/> as <c>CorrelationId</c>.
/// </summary>
public static class CorrelationContext
{
    public const string HeaderName = "x-correlation-id";
    public const string LogPropertyName = "CorrelationId";

    private static readonly AsyncLocal<string?> CurrentCorrelationId = new();

    public static string? Current => CurrentCorrelationId.Value;

    /// <summary>
    /// Sets <paramref name="correlationId"/> as current until the returned scope is disposed.
    /// Must be called from a synchronous method or the async method that awaits the correlated work.
    /// </summary>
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
