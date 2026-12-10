using Egma.Template.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Swashbuckle.AspNetCore.Swagger;

namespace Egma.Template.Integration.Tests.Api;

[Collection("OpenAPI configuration")]
public class OpenApiConfigurationTests
{
    [Theory]
    [InlineData(false, "v1", "Egma Template API", "Egma Template API to manage quotes.", "Atef Mlaouhi")]
    [InlineData(true, "v2", "Configured API", "Configured description", "Configured license")]
    public async Task AddApi_UsesConfiguredMetadataAfterEnvironmentOverrides(
        bool overrideMetadata, string version, string title, string description, string license)
    {
        var directory = Directory.CreateTempSubdirectory("egma-openapi-");
        var overridesPath = Path.Combine(directory.FullName, "appsettings.MetadataTests.secrets.json");
        var environmentPath = Path.Combine(directory.FullName, "appsettings.MetadataTests.json");
        try
        {
            await ConfigurationTestSettings.WriteEnvironmentAsync(environmentPath);
            if (overrideMetadata)
            {
                await File.WriteAllTextAsync(overridesPath, """
                    {
                      "OpenApi": {
                        "Version": "v2",
                        "Title": "Configured API",
                        "Description": "Configured description",
                        "License": { "Name": "Configured license" }
                      }
                    }
                    """);
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "MetadataTests",
                ContentRootPath = directory.FullName
            });
            builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false);
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UseFake"] = "true",
                ["Redis:ConnectionString"] = "localhost:6379,abortConnect=false",
                ["ConnectionStrings:Default"] = "Server=127.0.0.1,1;Database=jobs;User Id=test;Password=test;TrustServerCertificate=True"
            });
            builder.AddApi("frontend");
            await using var app = builder.Build();

            var info = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1").Info;
            Assert.Equal(version, info.Version);
            Assert.Equal(title, info.Title);
            Assert.Equal(description, info.Description);
            Assert.NotNull(info.License);
            Assert.Equal(license, info.License.Name);
        }
        finally
        {
            File.Delete(overridesPath);
            File.Delete(environmentPath);
            directory.Delete();
        }
    }
}

[CollectionDefinition("OpenAPI configuration", DisableParallelization = true)]
public class OpenApiConfigurationCollection;
