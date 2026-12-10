using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Egma.Technical.ExternalServices;

public static class ExternalServiceTelemetry
{
    public const string SourceName = "Egma.Technical.ExternalServices";

    internal static readonly ActivitySource Source = new(SourceName);
    private static readonly Meter Meter = new(SourceName);
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>(
        "egma.external_services.requests", description: "External service requests by service, method and outcome.");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
        "egma.external_services.duration", unit: "ms", description: "External service request duration, including OAuth2 acquisition.");

    internal static void Record(string serviceName, string method, string outcome, int? statusCode, double elapsedMilliseconds)
    {
        var tags = new TagList
        {
            { "external_service.name", serviceName },
            { "http.request.method", method },
            { "external_service.outcome", outcome }
        };
        if (statusCode.HasValue)
            tags.Add("http.response.status_code", statusCode.Value);
        Requests.Add(1, tags);
        Duration.Record(elapsedMilliseconds, tags);
    }
}
