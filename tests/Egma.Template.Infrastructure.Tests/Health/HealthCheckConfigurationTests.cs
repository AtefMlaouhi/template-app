using Egma.Template.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Egma.Template.Infrastructure.Tests.Health;

public class HealthCheckConfigurationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" \t", false)]
    [InlineData("Endpoint=sb://[your-namespace].servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=test", false)]
    [InlineData("Endpoint=sb://test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=[your-key]", false)]
    [InlineData("Endpoint=sb://test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==", true)]
    [InlineData("  Endpoint=sb://test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==  ", true)]
    [InlineData("Endpoint=sb://localhost;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==;UseDevelopmentEmulator=true;", true)]
    public async Task AddInfrastructure_RegistersAzureBusHealthCheckOnlyWhenConfigured(
        string? connectionString, bool expected)
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["Redis:Enabled"] = "false",
            ["Redis:ConnectionString"] = "localhost:6379",
            ["Messaging:AzureServiceBus:ConnectionString"] = connectionString
        });
        builder.Environment.EnvironmentName = "Localhost";

        builder.AddInfrastructure(builder.Configuration);

        await using var provider = builder.Services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        Assert.Equal(expected, registrations.Any(registration => registration.Name == "azure-service-bus"));
        Assert.DoesNotContain(registrations, registration => registration.Name == "IAzureBus");
        Assert.Contains(registrations, registration => registration.Name == "rabbitmq");

        if (expected)
        {
            var registration = Assert.Single(registrations, registration => registration.Name == "azure-service-bus");
            var check = registration.Factory(provider);
            var result = await check.CheckHealthAsync(new HealthCheckContext { Registration = registration });

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
        }
    }

    [Fact]
    public void AddInfrastructure_RequiresRedisConnectionStringWhenRedisCheckIsEnabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["Redis:Enabled"] = "true",
            ["Redis:ConnectionString"] = ""
        });

        var exception = Assert.Throws<InvalidOperationException>(
            () => builder.AddInfrastructure(builder.Configuration));

        Assert.Contains("Redis:ConnectionString", exception.Message);
    }

    [Fact]
    public async Task AddInfrastructure_DoesNotRegisterRedisWhenCheckIsDisabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["HealthChecks:Database:Enabled"] = "false",
            ["Redis:Enabled"] = "false",
            ["HealthChecks:RabbitMq:Enabled"] = "false"
        });

        builder.AddInfrastructure(builder.Configuration);

        Assert.DoesNotContain(builder.Services, descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer));

        await using var provider = builder.Services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        Assert.DoesNotContain(registrations, registration => registration.Name == "database");
        Assert.DoesNotContain(registrations, registration => registration.Name == "redis");
        Assert.Contains(registrations, registration => registration.Name == "rabbitmq");
    }

    [Fact]
    public async Task AddInfrastructure_RegistersRedisCheckWhenEnabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["Redis:ConnectionString"] = "localhost:6379,abortConnect=false",
            ["Redis:Enabled"] = "true",
            ["Redis:HealthCheckName"] = "redis"
        });

        builder.AddInfrastructure(builder.Configuration);

        Assert.Contains(builder.Services, descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer));

        await using var provider = builder.Services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        Assert.Contains(registrations, registration => registration.Name == "redis");
    }

    private static WebApplicationBuilder CreateBuilder(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com";
        builder.Configuration["ExternalServices:GitHub:OAuth2:httpClientName"] = "Egma.Technical.OAuth2";
        builder.Configuration["Redis:Enabled"] = "false";
        builder.Configuration["Redis:ConnectionString"] = "localhost:6379";
        foreach (var (key, value) in settings)
            builder.Configuration[key] = value;
        return builder;
    }
}
