using Egma.Technical.Extensions.Pages;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using WelcomePageOptions = Egma.Technical.Extensions.Pages.WelcomePageOptions;

namespace Egma.Technical.Tests.Extensions.Pages;

public class WelcomePageTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void PageBuilder_RendersEachOptionalLinkIndependently(bool api, bool jobs, bool health)
    {
        var options = new WelcomePageOptions
        {
            ServiceName = "Test service",
            HasApiDescription = api
        };
        if (jobs)
            options.JobsOptions = new PartialPageOptions { Path = "/jobs", Description = "Jobs" };
        if (health)
            options.HealthinessOptions = new PartialPageOptions { Path = "/health", Description = "Health" };
        var page = HtmlWelcomePageBuilder.CreateHtml(options);

        var document = new HtmlDocument();
        document.LoadHtml(page.Content);
        var description = document.GetElementbyId("description");
        Assert.Equal(api, description.SelectSingleNode(".//a[@href='swagger']") is not null);
        Assert.Equal(jobs, description.SelectSingleNode(".//a[@href='/jobs']") is not null);
        Assert.Equal(health, description.SelectSingleNode(".//a[@href='/health']") is not null);
    }

    [Fact]
    public void PageBuilder_GeneratesIndependentPagesAndCurrentYearFooter()
    {
        var yearBefore = DateTime.Now.Year;
        var first = HtmlWelcomePageBuilder.CreateHtml(new WelcomePageOptions
        {
            Title = "First title",
            ServiceName = "First service",
            JobsOptions = new PartialPageOptions { Path = "/jobs", Description = "Jobs" }
        });
        var second = HtmlWelcomePageBuilder.CreateHtml(new WelcomePageOptions { ServiceName = "Second service" });
        var firstDocument = new HtmlDocument();
        var secondDocument = new HtmlDocument();
        firstDocument.LoadHtml(first.Content);
        secondDocument.LoadHtml(second.Content);

        Assert.Equal("First service", firstDocument.GetElementbyId("servicename").InnerText);
        Assert.Equal("Second service", secondDocument.GetElementbyId("servicename").InnerText);
        Assert.Contains("/jobs", first.Content);
        Assert.DoesNotContain("/jobs", second.Content);
        var footer = secondDocument.GetElementbyId("footer").InnerText;
        Assert.True(footer.Contains(yearBefore.ToString()) || footer.Contains(DateTime.Now.Year.ToString()));
        Assert.DoesNotContain("#Path#", first.Content);
        Assert.DoesNotContain("#Description#", first.Content);
    }

    [Fact]
    public async Task ConfiguredPage_RendersServiceAndOptionalLinks()
    {
        var pipeline = BuildPipeline(options =>
        {
            options.Path = "/welcome";
            options.Title = "Test title";
            options.ServiceName = "Test service";
            options.HasApiDescription = true;
            options.JobsOptions = WelcomePageOptions.HangfireOptions;
            options.HealthinessOptions = new PartialPageOptions { Path = "/health", Description = "Health" };
        });

        var context = await SendAsync(pipeline, "/welcome");
        var body = await ReadBodyAsync(context);

        Assert.Equal(200, context.Response.StatusCode);
        Assert.Contains("<title>Test title</title>", body);
        Assert.Contains("Test service", body);
        Assert.Contains("href=\"swagger\"", body);
        Assert.Contains("href=\"hangfire\"", body);
        Assert.Contains("href=\"/health\"", body);
        Assert.Contains("Health", body);
    }

    [Fact]
    public async Task DefaultPage_OmitsOptionalLinks_AndOtherPathsFallThrough()
    {
        var pipeline = BuildPipeline(options => options.ServiceName = "Minimal service");

        var page = await SendAsync(pipeline, "/");
        var body = await ReadBodyAsync(page);
        var other = await SendAsync(pipeline, "/other");

        Assert.Contains("<title>ENGIE Global Markets</title>", body);
        Assert.Contains("Minimal service", body);
        Assert.DoesNotContain("API Documentation(Swagger)", body);
        Assert.DoesNotContain("Background Jobs (Hangfire)", body);
        Assert.Equal(StatusCodes.Status404NotFound, other.Response.StatusCode);
    }

    [Theory]
    [InlineData("/wwwroot/assets/img/engie.png", "image/png")]
    [InlineData("/wwwroot/assets/favicon.ico", "image/x-icon")]
    [InlineData("/wwwroot/assets/css/docs.css", "text/css")]
    public async Task EmbeddedAssets_AreServedFromTechnicalAssembly(string path, string contentType)
    {
        var pipeline = BuildPipeline(options => options.ServiceName = "Test service");

        var context = await SendAsync(pipeline, path);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.StartsWith(contentType, context.Response.ContentType);
        Assert.True(context.Response.Body.Length > 0);
    }

    [Fact]
    public async Task WelcomePage_SetsHtmlContentTypeWhenResponseStarts()
    {
        var builder = WebApplication.CreateBuilder();
        await using var app = builder.Build();
        app.UseWelcomePage(options =>
        {
            options.Path = null;
            options.ServiceName = "Test service";
        });
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var response = await client.GetAsync("/");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Test service", await response.Content.ReadAsStringAsync());
    }

    private static RequestDelegate BuildPipeline(Action<WelcomePageOptions>? configure = null)
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.WebRootFileProvider.Returns(new NullFileProvider());
        var services = new ServiceCollection()
            .AddLogging()
            .AddOptions()
            .AddSingleton(environment)
            .BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseWelcomePage(configure);
        app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
        return app.Build();
    }

    private static async Task<DefaultHttpContext> SendAsync(RequestDelegate pipeline, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        await pipeline(context);
        return context;
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }
}
