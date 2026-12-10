using System.Diagnostics;
using Egma.Technical.Exceptions;
using Egma.Technical.Correlation;

namespace Egma.Technical.ExternalServices;

internal sealed partial class ExternalServiceObservabilityHandler(
    string serviceName,
    ILogger<ExternalServiceObservabilityHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var activity = ExternalServiceTelemetry.Source.StartActivity("external_service.request", ActivityKind.Internal);
        activity?.SetTag("external_service.name", serviceName);
        activity?.SetTag("http.request.method", request.Method.Method);
        activity?.SetTag("server.address", request.RequestUri?.Host);

        var startedAt = Stopwatch.GetTimestamp();
        var outcome = "failure";
        int? statusCode = null;
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            statusCode = (int)response.StatusCode;
            outcome = response.IsSuccessStatusCode ? "success" : "failure";
            activity?.SetTag("http.response.status_code", statusCode);
            return response;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or ExternalServiceException)
        {
            outcome = exception is OperationCanceledException && cancellationToken.IsCancellationRequested ? "canceled" : "failure";
            activity?.SetTag("error.type", exception.GetType().FullName);
            throw;
        }
        finally
        {
            var correlationId = request.Headers.TryGetValues(CorrelationContext.HeaderName, out var values)
                ? values.FirstOrDefault()
                : null;
            activity?.SetTag("application.correlation_id", correlationId);
            activity?.SetTag("external_service.outcome", outcome);
            if (outcome != "success")
                activity?.SetStatus(ActivityStatusCode.Error);
            var elapsedMilliseconds = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            ExternalServiceTelemetry.Record(serviceName, request.Method.Method, outcome, statusCode, elapsedMilliseconds);
            LogCompleted(logger, serviceName, request.Method.Method, outcome, statusCode, elapsedMilliseconds, correlationId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "External service {ExternalService} {HttpMethod} completed with {Outcome}, status {StatusCode}, in {ElapsedMilliseconds} ms, correlation {CorrelationId}")]
    private static partial void LogCompleted(
        ILogger logger, string externalService, string httpMethod, string outcome, int? statusCode, double elapsedMilliseconds, string? correlationId);
}
