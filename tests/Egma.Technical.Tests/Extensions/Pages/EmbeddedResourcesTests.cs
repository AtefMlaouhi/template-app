using Egma.Technical.Extensions.Pages;
using Egma.Technical.Extensions.Pages.Infrastructure;

namespace Egma.Technical.Tests.Extensions.Pages;

public class EmbeddedResourcesTests
{
    [Fact]
    public void EmbeddedResource_RejectsMissingFields()
    {
        Assert.Throws<ArgumentNullException>(() => EmbeddedResource.Create(null!, "content", "text/html"));
        Assert.Throws<ArgumentNullException>(() => EmbeddedResource.Create("index.html", null!, "text/html"));
        Assert.Throws<ArgumentNullException>(() => EmbeddedResource.Create("index.html", "content", null!));
    }

    [Fact]
    public void EmbeddedReader_RejectsMissingAssembly_AndContainsTemplates()
    {
        Assert.Throws<ArgumentNullException>(() => new EmbeddedResourcesReader(null!));
        var resources = new EmbeddedResourcesReader().EmbeddedResources;
        Assert.Contains(resources, resource => resource.FileName == "index.html" && resource.Content.Contains("servicename"));
        Assert.Contains(resources, resource => resource.FileName == "part.html" && resource.Content.Contains("#Path#"));
    }

    [Theory]
    [InlineData("HTML", "text/html")]
    [InlineData("css", "text/css")]
    [InlineData("js", "text/javascript")]
    [InlineData("unknown", "text/plain")]
    public void ContentType_MapsSupportedExtensions(string extension, string expected)
    {
        Assert.Equal(expected, ContentType.FromExtension(extension));
    }

    [Fact]
    public void WelcomePageBuilder_RejectsMissingOptions()
    {
        Assert.Throws<ArgumentNullException>(() => HtmlWelcomePageBuilder.CreateHtml(null!));
    }
}
