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
        settings["Redis"]!["Enabled"] = false;
        await File.WriteAllTextAsync(path, settings.ToJsonString());
    }
}
