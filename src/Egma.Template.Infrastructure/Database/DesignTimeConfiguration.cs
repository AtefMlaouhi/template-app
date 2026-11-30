using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.Database;

using Application.Extensions.Options;

/// <summary>
/// Configuration of the Api project for the EF Core tools, for the environment given by <c>ASPNETCORE_ENVIRONMENT</c>
/// (Localhost by default), so that migrations target the same database as the application.
/// </summary>
[ExcludeFromCodeCoverage]
internal static class DesignTimeConfiguration
{
    internal static IConfiguration Build()
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Localhost";
        var apiProjectPath = new[]
            {
                Path.Combine(Directory.GetCurrentDirectory(), "..", "Egma.Template.Api"),
                Path.Combine(Directory.GetCurrentDirectory(), "src", "Egma.Template.Api")
            }
            .FirstOrDefault(Directory.Exists) ?? Directory.GetCurrentDirectory();

        return new ConfigurationBuilder()
            .SetBasePath(apiProjectPath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.secrets.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
    }

    internal static string ConnectionString(IConfiguration configuration)
        => configuration.GetConnectionString("Default") is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException("Connection string 'Default' is not configured.");

    internal static AppOptions AppOptions(IConfiguration configuration)
        => configuration.GetSection(Application.Extensions.Options.AppOptions.ConfigurationSectionKey).Get<AppOptions>()
           ?? new AppOptions { AppSchema = "dbo", MassTransitSchema = "massTransit" };
}
