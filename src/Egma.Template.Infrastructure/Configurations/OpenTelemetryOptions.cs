namespace Egma.Template.Infrastructure.Configurations;

[ExcludeFromCodeCoverage]
public sealed class OpenTelemetryOptions
{
    public const string SectionName = "Telemetry";
    public string ActivityName { get; set; } = null!;
    public string CollectorHost { get; set; } = null!;
    public string CollectorUri { get; set; } = null!;
    public bool ExportMetrics { get; set; }
    public bool ExportTraces { get; set; } = false;
    public string MeterName { get; set; } = null!;
    public string Protocol { get; set; } = null!;
    public string ServiceName { get; set; } = null!;
    public bool UseZipkin { get; set; } = false;
}