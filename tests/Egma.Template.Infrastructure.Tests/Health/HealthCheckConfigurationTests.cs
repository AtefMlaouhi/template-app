using Egma.Template.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Egma.Template.Infrastructure.Tests.Health;

public class HealthCheckConfigurationTests
{
    [Fact]
    public void AddInfrastructure_RequiresRedisConnectionStringWhenRedisCheckIsEnabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["HealthChecks:Redis:Enabled"] = "true",
            ["ConnectionStrings:Redis"] = ""
        });

        var exception = Assert.Throws<InvalidOperationException>(
            () => builder.AddInfrastructure(builder.Configuration));

        Assert.Contains("ConnectionStrings:Redis", exception.Message);
    }

    [Fact]
    public async Task AddInfrastructure_DoesNotRegisterRedisWhenCheckIsDisabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["HealthChecks:Database:Enabled"] = "false",
            ["HealthChecks:Redis:Enabled"] = "false",
            ["HealthChecks:RabbitMq:Enabled"] = "false"
        });

        builder.AddInfrastructure(builder.Configuration);

        Assert.DoesNotContain(builder.Services, descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer));

        await using var provider = builder.Services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        Assert.DoesNotContain(registrations, registration => registration.Name == "database");
        Assert.Contains(registrations, registration => registration.Name == "rabbitmq");
    }

    [Fact]
    public async Task AddInfrastructure_RegistersRedisCheckWhenEnabled()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["ConnectionStrings:Redis"] = "localhost:6379,abortConnect=false",
            ["HealthChecks:Redis:Enabled"] = "true"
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
        foreach (var (key, value) in settings)
            builder.Configuration[key] = value;
        return builder;
    }
}
