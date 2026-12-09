using HtmlAgilityPack;

namespace Egma.Technical.Extensions.Pages;

using Egma.Technical.Extensions.Pages.Infrastructure;

internal static class HtmlWelcomePageBuilder
{
    private const string DefaultTitle = "ENGIE Global Markets";

    public static EmbeddedResource CreateHtml(WelcomePageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return CreateHtml(options, new EmbeddedResourcesReader().EmbeddedResources);
    }

    internal static EmbeddedResource CreateHtml(WelcomePageOptions options, IEnumerable<EmbeddedResource> embeddedResources)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(embeddedResources);

        var resources = embeddedResources.ToArray();
        var index = resources.SingleOrDefault(r => r.FileName == "index.html");
        var part = resources.SingleOrDefault(r => r.FileName == "part.html");

        if (index == null)
            throw new InvalidOperationException("The embedded resource 'index.html' was not found.");

        if (part == null)
            throw new InvalidOperationException("The embedded resource 'part.html' was not found.");

        var doc = new HtmlDocument();
        doc.LoadHtml(index.Content);

        var titleNode = doc.DocumentNode.SelectSingleNode("//head/title");
        if (titleNode != null) titleNode.InnerHtml = options.Title ?? DefaultTitle;

        var serviceName = doc.GetElementbyId("servicename") ?? throw new InvalidOperationException("The 'servicename' element was not found in the HTML template.");
        serviceName.InnerHtml = options.ServiceName;

        var description = doc.GetElementbyId("description") ?? throw new InvalidOperationException("The 'description' element was not found in the HTML template.");

        if (options.HasApiDescription)
        {
            var htmlNode = HtmlNode.CreateNode(GetPartContent(part, WelcomePageOptions.SwaggerOptions));
            description.AppendChild(htmlNode);
        }

        if (options.JobsOptions != null)
        {
            var htmlNode = HtmlNode.CreateNode(GetPartContent(part, options.JobsOptions));
            description.AppendChild(htmlNode);
        }

        if (options.HealthinessOptions != null)
        {
            var htmlNode = HtmlNode.CreateNode(GetPartContent(part, options.HealthinessOptions));
            description.AppendChild(htmlNode);
        }

        if (options.HealthinessDetailsOptions != null)
        {
            var htmlNode = HtmlNode.CreateNode(GetPartContent(part, options.HealthinessDetailsOptions));
            description.AppendChild(htmlNode);
        }

        var footer = doc.GetElementbyId("footer") ?? throw new InvalidOperationException("The 'footer' element was not found in the HTML template.");
        footer.InnerHtml = $"&copy;ENGIE Global Markets ({DateTime.Now.Year})";
        index.Content = doc.DocumentNode.OuterHtml;
        return index;
    }

    private static string GetPartContent(EmbeddedResource resource, PartialPageOptions options)
    {
        if (options == null) return null;
        var content = resource.Content
                                 .Replace("#Path#", options.Path)
                                 .Replace("#Description#", options.Description);
        return content;
    }
}
