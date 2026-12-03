using System.Net;
using System.Text.Json;
using Egma.Technical.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenApi;

namespace Egma.Technical.Tests.Http;

[Collection("Presentation configuration")]
public class ApplicationBuilderExtensionsTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Localhost", true)]
    [InlineData("Production", false)]
    public async Task UsePresentation_PreservesEnvironmentSpecificPipeline(string environment, bool local)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:ExportMetrics"] = "false",
            ["OpenTelemetry:ExportTraces"] = "false",
            ["Auth:Authority"] = "https://identity.example/realm",
            ["Auth:Audience"] = "example-api",
            ["Auth:ClientId"] = "example-client",
            ["Auth:Roles:Reader:0"] = "read",
            ["Auth:Roles:User:0"] = "write",
            ["Auth:Roles:Admin:0"] = "admin",
            ["Cors:AllowedOrigins:0"] = "https://frontend.example"
        });
        builder.AddApiHost();
        builder.AddPresentation("frontend", new OpenApiInfo { Title = "Other Service", Version = "v1" },
            typeof(ApplicationBuilderExtensionsTests).Assembly);
        builder.Services.Configure<HttpsRedirectionOptions>(options => options.HttpsPort = 443);
        await using var app = builder.Build();
        app.UsePresentation("frontend", "Other Service V1", options =>
        {
            options.Title = "Other Service Home";
            options.ServiceName = "Other.Service";
            options.HasApiDescription = true;
        });
        app.MapGet("/probe", () => Results.Ok("ok")).AllowAnonymous();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();

        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(app.Urls.Single()) };
        using var swagger = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        using var json = JsonDocument.Parse(await swagger.Content.ReadAsStringAsync());
        Assert.StartsWith("3.0.", json.RootElement.GetProperty("openapi").GetString());
        Assert.Equal("Other Service", json.RootElement.GetProperty("info").GetProperty("title").GetString());
        Assert.False(swagger.Headers.Contains("Server"));

        using var ui = await client.GetAsync("/swagger/index.html");
        using var health = await client.GetAsync("/q/health/ready");
        using var home = await client.GetAsync("/");
        if (local)
        {
            Assert.Equal(HttpStatusCode.OK, ui.StatusCode);
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
            Assert.Equal(HttpStatusCode.OK, home.StatusCode);
            Assert.Contains("Other Service Home", await home.Content.ReadAsStringAsync());
            using var request = new HttpRequestMessage(HttpMethod.Options, "/probe");
            request.Headers.Add("Origin", "https://frontend.example");
            request.Headers.Add("Access-Control-Request-Method", "GET");
            using var response = await client.SendAsync(request);
            Assert.Equal("https://frontend.example", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        }
        else
        {
            Assert.Equal(HttpStatusCode.TemporaryRedirect, ui.StatusCode);
            Assert.Equal(HttpStatusCode.TemporaryRedirect, health.StatusCode);
            Assert.Equal(HttpStatusCode.TemporaryRedirect, home.StatusCode);
            Assert.Equal("https", home.Headers.Location!.Scheme);
        }
    }

    [Fact]
    public void AddApiHost_ValidatesServiceRegistrationsOnBuild()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddApiHost();
        builder.Services.AddSingleton<ServiceWithMissingDependency>();

        var exception = Assert.Throws<AggregateException>(() => builder.Build());

        Assert.Contains(nameof(MissingDependency), exception.ToString());
    }

    [Fact]
    public void AddApiHost_RejectsScopedDependenciesOfSingletons()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddApiHost();
        builder.Services.AddScoped<ScopedDependency>();
        builder.Services.AddSingleton<SingletonWithScopedDependency>();

        var exception = Assert.Throws<AggregateException>(() => builder.Build());

        Assert.Contains("scoped", exception.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ServiceWithMissingDependency(MissingDependency dependency)
    {
        public MissingDependency Dependency { get; } = dependency;
    }
    private sealed class MissingDependency;
    private sealed class SingletonWithScopedDependency(ScopedDependency dependency)
    {
        public ScopedDependency Dependency { get; } = dependency;
    }
    private sealed class ScopedDependency;
}
