using Egma.Technical.Http;
using Egma.Template.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenApi;

namespace Egma.Template.Integration.Tests.Api;

[Collection("OpenAPI configuration")]
public class PresentationConfigurationTests
{
    [Theory]
    [InlineData(false, "Egma Template", "Egma.Template.Api", "hangfire", "Background Jobs (Hangfire)", "Egma Template API V1", true)]
    [InlineData(true, "Configured Home", "Configured Service", "/configured-jobs", "Configured Jobs", "Configured Swagger", false)]
    public async Task UseApiPresentation_UsesConfiguredWelcomePageAndSwaggerUi(
        bool overrideSettings, string title, string serviceName, string jobsPath, string jobsDescription, string swaggerName, bool apiDescription)
    {
        var directory = Directory.CreateTempSubdirectory("egma-presentation-");
        var overridesPath = Path.Combine(directory.FullName, "appsettings.Development.secrets.json");
        var environmentPath = Path.Combine(directory.FullName, "appsettings.Development.json");
        try
        {
            await ConfigurationTestSettings.WriteEnvironmentAsync(environmentPath);
            if (overrideSettings)
            {
                await File.WriteAllTextAsync(overridesPath, """
                    {
                      "OpenApi": { "SwaggerUiName": "Configured Swagger" },
                      "WelcomePage": {
                        "Title": "Configured Home",
                        "ServiceName": "Configured Service",
                        "HasApiDescription": false,
                        "JobsOptions": { "Path": "/configured-jobs", "Description": "Configured Jobs" }
                      }
                    }
                    """);
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Development",
                ContentRootPath = directory.FullName
            });
            builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false);
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OpenTelemetry:ExportMetrics"] = "false",
                ["OpenTelemetry:ExportTraces"] = "false"
            });
            builder.AddPresentation("frontend", new OpenApiInfo { Title = "Test", Version = "v1" },
                typeof(PresentationConfigurationTests).Assembly);
            await using var app = builder.Build();
            app.UseApiPresentation("frontend");
            app.Urls.Add("http://127.0.0.1:0");
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            var home = await client.GetStringAsync("/");
            Assert.Contains($"<title>{title}</title>", home);
            Assert.Contains(serviceName, home);
            Assert.Contains($"href=\"{jobsPath}\"", home);
            Assert.Contains(jobsDescription, home);
            Assert.Equal(apiDescription, home.Contains("API Documentation(Swagger)"));

            var ui = await client.GetStringAsync("/swagger/index.js");
            Assert.Contains(swaggerName, ui);
        }
        finally
        {
            File.Delete(overridesPath);
            File.Delete(environmentPath);
            directory.Delete();
        }
    }

    [Fact]
    public async Task UseApiPresentation_RejectsMissingSwaggerUiName()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenApi:SwaggerUiName"] = " "
        });
        await using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => app.UseApiPresentation("frontend"));

        Assert.Contains("OpenApi:SwaggerUiName", exception.Message);
    }
}
