using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Integration.Tests.Api;

public sealed class EnvironmentConfigurationTests
{
    [Fact]
    public async Task ReferenceSettings_ContainOnlyTypedPlaceholders()
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "appsettings.json")));

        AssertPlaceholders(document.RootElement);
    }

    [Theory]
    [InlineData("Localhost")]
    [InlineData("Development")]
    [InlineData("Uat")]
    [InlineData("Prod")]
    public void EnvironmentSettings_DoNotContainCredentialsOrConnectionStrings(string environment)
    {
        using var configuration = new ConfigurationManager();
        configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, $"appsettings.{environment}.json"), optional: false);

        foreach (var setting in configuration.AsEnumerable())
        {
            var parts = setting.Key.Split(':');
            var isSensitive = parts.Any(part => part.Equals("ConnectionStrings", StringComparison.OrdinalIgnoreCase)
                    || part.Contains("ConnectionString", StringComparison.OrdinalIgnoreCase))
                || parts[^1].ToLowerInvariant() is "password" or "username" or "clientsecret"
                    or "apikey" or "token" or "accesstoken" or "refreshtoken";
            if (isSensitive)
                Assert.True(string.IsNullOrEmpty(setting.Value), $"'{setting.Key}' belongs in the environment secrets file.");
        }
    }

    [Fact]
    public void LocalhostSettings_ProvideGitHubValueOverTheEmptyReference()
    {
        using var configuration = new ConfigurationManager();
        configuration
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.Localhost.json"), optional: false);

        Assert.True(Uri.TryCreate(configuration["ExternalServices:GitHub:BaseUrl"], UriKind.Absolute, out var baseUrl));
        Assert.Equal(Uri.UriSchemeHttps, baseUrl.Scheme);
    }

    private static void AssertPlaceholders(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    AssertPlaceholders(property.Value);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    AssertPlaceholders(item);
                break;
            case JsonValueKind.String:
                Assert.Empty(element.GetString()!);
                break;
            case JsonValueKind.Number:
                Assert.Equal(0, element.GetDecimal());
                break;
            default:
                Assert.Equal(JsonValueKind.False, element.ValueKind);
                break;
        }
    }
}
