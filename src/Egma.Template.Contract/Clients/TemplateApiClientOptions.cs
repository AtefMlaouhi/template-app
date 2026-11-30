namespace Egma.Template.Contract.Clients;

public sealed class TemplateApiClientOptions
{
    public const string SectionName = "TemplateApiClient";

    public string BaseUrl { get; set; } = string.Empty;
    public string BearerToken { get; set; } = string.Empty;
}