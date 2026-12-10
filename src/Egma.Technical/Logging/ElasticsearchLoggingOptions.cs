namespace Egma.Technical.Logging;

internal sealed class ElasticsearchLoggingOptions
{
    internal const string SectionName = "Elasticsearch";

    public string? Uri { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? ApiKey { get; set; }

    public string Dataset { get; set; } = "app.standard.api";
}
