namespace Egma.Template.Api.Extensions.Loggings;

[ExcludeFromCodeCoverage]
internal sealed class ElasticsearchLoggingOptions
{
    internal const string SectionName = "Elasticsearch";

    public string? Uri { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? ApiKey { get; set; }

    /// <summary>Data stream dataset: lowercase, no '-'.</summary>
    public string Dataset { get; set; } = "app.standard.api";
}
