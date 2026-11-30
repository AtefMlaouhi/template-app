namespace Egma.Template.Api.Extensions.Observability.Configurations;

[ExcludeFromCodeCoverage]
public class ObservabilityConfiguration
{
    public const string SectionName = "OpenTelemetry";

    public string ActivityName { get; set; } = null!;
    public string CollectorHost { get; set; } = null!;
    public string CollectorUri { get; set; } = null!;
    public string ZipkinUri { get; set; } = null!;
    public string ElasticSearchUri { get; set; } = null!;
    public string LokiUri { get; set; } = null!;
    public string KeycloakUri { get; set; } = null!;
    public bool ExportTraces { get; set; } = true;
    public string? TracingExporter { get; set; }
    public bool ExportMetrics { get; set; } = true;
    public string? MetricsExporter { get; set; }
    public string? LogExporter { get; set; }
    public string Protocol { get; set; } = null!;
    public bool UseZipkin { get; set; } = false;
}
