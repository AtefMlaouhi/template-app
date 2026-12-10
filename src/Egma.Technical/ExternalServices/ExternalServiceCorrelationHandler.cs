using System.Diagnostics;
using Egma.Technical.Correlation;

namespace Egma.Technical.ExternalServices;

internal sealed class ExternalServiceCorrelationHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var correlationId = request.Headers.TryGetValues(CorrelationContext.HeaderName, out var values)
            ? values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
            : null;
        correlationId ??= CorrelationContext.Current
            ?? (Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity
                ? activity.TraceId.ToHexString()
                : Guid.NewGuid().ToString("N"));

        request.Headers.Remove(CorrelationContext.HeaderName);
        request.Headers.Add(CorrelationContext.HeaderName, correlationId);
        using (CorrelationContext.Begin(correlationId))
            return await base.SendAsync(request, cancellationToken);
    }
}
