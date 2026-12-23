using System.Text.Json.Nodes;

namespace Egma.Template.Integration.Tests.Api;

internal static class ConfigurationTestSettings
{
    internal static async Task WriteEnvironmentAsync(string path)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "appsettings.Localhost.json");
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(source))!;
        settings["OpenTelemetry"]!["ExportMetrics"] = false;
        settings["OpenTelemetry"]!["ExportTraces"] = false;
        settings["OpenTelemetry"]!["CollectorUri"] = "";
        settings["OpenTelemetry"]!["UseZipkin"] = false;
        settings["Elasticsearch"]!["Uri"] = "";
        settings["Redis"]!["Enabled"] = false;
        var sinks = settings["Serilog"]!["WriteTo"]!.AsArray();
        for (var index = sinks.Count - 1; index >= 0; index--)
        {
            if (sinks[index]?["Name"]?.GetValue<string>() == "Seq")
                sinks.RemoveAt(index);
        }
        await File.WriteAllTextAsync(path, settings.ToJsonString());
    }
}
