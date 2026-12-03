using Egma.Technical.Configurations;
using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Tests.Configurations;

public class OpenTelemetryOptionsTests
{
    [Fact]
    public void ConfigurationBinding_PreservesDefaultsForUnspecifiedValues()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Telemetry:ServiceName"] = "catalog"
        });

        Assert.Equal("catalog", options.ServiceName);
        Assert.Null(options.ActivityName);
        Assert.Null(options.CollectorHost);
        Assert.Null(options.CollectorUri);
        Assert.Null(options.MeterName);
        Assert.Null(options.Protocol);
        Assert.False(options.ExportMetrics);
        Assert.False(options.ExportTraces);
        Assert.False(options.UseZipkin);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void ConfigurationBinding_MapsTelemetrySettings(bool exportMetrics, bool exportTraces, bool useZipkin)
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Telemetry:ActivityName"] = "catalog.activity",
            ["Telemetry:CollectorHost"] = "collector",
            ["Telemetry:CollectorUri"] = "http://collector:4317",
            ["Telemetry:ExportMetrics"] = exportMetrics.ToString(),
            ["Telemetry:ExportTraces"] = exportTraces.ToString(),
            ["Telemetry:MeterName"] = "catalog.meter",
            ["Telemetry:Protocol"] = "grpc",
            ["Telemetry:ServiceName"] = "catalog",
            ["Telemetry:UseZipkin"] = useZipkin.ToString()
        });

        Assert.Equal("catalog.activity", options.ActivityName);
        Assert.Equal("collector", options.CollectorHost);
        Assert.Equal("http://collector:4317", options.CollectorUri);
        Assert.Equal(exportMetrics, options.ExportMetrics);
        Assert.Equal(exportTraces, options.ExportTraces);
        Assert.Equal("catalog.meter", options.MeterName);
        Assert.Equal("grpc", options.Protocol);
        Assert.Equal("catalog", options.ServiceName);
        Assert.Equal(useZipkin, options.UseZipkin);
    }

    private static OpenTelemetryOptions Bind(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return Assert.IsType<OpenTelemetryOptions>(
            configuration.GetSection(OpenTelemetryOptions.SectionName).Get<OpenTelemetryOptions>());
    }
}
