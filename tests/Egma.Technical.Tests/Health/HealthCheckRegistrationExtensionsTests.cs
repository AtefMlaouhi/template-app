using Egma.Technical.Health;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Egma.Technical.Tests.Health;

public class HealthCheckRegistrationExtensionsTests
{
    [Theory]
    [InlineData(false, "database", HealthStatus.Unhealthy)]
    [InlineData(true, "custom-database", HealthStatus.Degraded)]
    public async Task AddDatabaseHealthCheck_RegistersConfiguredCheck(bool custom, string name, HealthStatus failureStatus)
    {
        var services = new ServiceCollection();
        services.AddDbContext<DbContext>();
        var builder = services.AddHealthChecks();

        var result = custom
            ? builder.AddDatabaseHealthCheck<DbContext>(name, failureStatus)
            : builder.AddDatabaseHealthCheck<DbContext>(name);

        Assert.Same(builder, result);
        await using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
        Assert.Equal(name, registration.Name);
        Assert.Equal(failureStatus, registration.FailureStatus);
        using var scope = provider.CreateScope();
        Assert.IsType<DatabaseHealthCheck<DbContext>>(registration.Factory(scope.ServiceProvider));
    }

    [Fact]
    public void AddDatabaseHealthCheck_RejectsNullBuilder()
    {
        var exception = Assert.Throws<ArgumentNullException>(
            () => HealthCheckRegistrationExtensions.AddDatabaseHealthCheck<DbContext>(null!, "database"));

        Assert.Equal("builder", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void AddDatabaseHealthCheck_RejectsInvalidName(string? name)
    {
        var services = new ServiceCollection();
        services.AddOptions();
        var builder = services.AddHealthChecks();

        var exception = Assert.ThrowsAny<ArgumentException>(() => builder.AddDatabaseHealthCheck<DbContext>(name!));

        Assert.Equal("name", exception.ParamName);
        Assert.Equal(name is null ? typeof(ArgumentNullException) : typeof(ArgumentException), exception.GetType());
        using var provider = services.BuildServiceProvider();
        Assert.Empty(provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
    }

    [Theory]
    [InlineData(false, "redis", HealthStatus.Unhealthy)]
    [InlineData(true, "custom-redis", HealthStatus.Degraded)]
    public async Task AddRedisHealthCheck_RegistersConfiguredCheck(bool custom, string name, HealthStatus failureStatus)
    {
        var services = new ServiceCollection();
        var result = custom
            ? services.AddRedisHealthCheck("localhost:6379", name, failureStatus)
            : services.AddRedisHealthCheck("localhost:6379");

        Assert.Same(services, result);
        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(IConnectionMultiplexer));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.NotNull(descriptor.ImplementationFactory);

        services.AddSingleton(Substitute.For<IConnectionMultiplexer>());
        await using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
        Assert.Equal(name, registration.Name);
        Assert.Equal(failureStatus, registration.FailureStatus);
        Assert.IsType<RedisHealthCheck>(registration.Factory(provider));
    }

    [Fact]
    public void AddRedisHealthCheck_RejectsNullServices()
    {
        var exception = Assert.Throws<ArgumentNullException>(
            () => HealthCheckRegistrationExtensions.AddRedisHealthCheck(null!, "localhost:6379"));

        Assert.Equal("services", exception.ParamName);
    }

    [Fact]
    public void AddRedisHealthCheck_DefersConnectionAndPropagatesInvalidConfiguration()
    {
        var services = new ServiceCollection();
        services.AddRedisHealthCheck("localhost:6379,unknownOption=value");
        using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<ArgumentException>(() => provider.GetRequiredService<IConnectionMultiplexer>());

        Assert.Contains("unknownOption", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void AddRedisHealthCheck_RejectsInvalidConnectionString(string? connectionString)
    {
        var services = new ServiceCollection();

        var exception = Assert.ThrowsAny<ArgumentException>(() => services.AddRedisHealthCheck(connectionString!));

        Assert.Equal("connectionString", exception.ParamName);
        Assert.Equal(connectionString is null ? typeof(ArgumentNullException) : typeof(ArgumentException), exception.GetType());
        Assert.Empty(services);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void AddRedisHealthCheck_RejectsInvalidName(string? name)
    {
        var services = new ServiceCollection();

        var exception = Assert.ThrowsAny<ArgumentException>(() => services.AddRedisHealthCheck("localhost:6379", name!));

        Assert.Equal("name", exception.ParamName);
        Assert.Equal(name is null ? typeof(ArgumentNullException) : typeof(ArgumentException), exception.GetType());
        Assert.Empty(services);
    }

    [Fact]
    public async Task ConfigureRabbitMqHealthCheck_RegistersRabbitMqName()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMassTransit(configurator =>
        {
            configurator.ConfigureRabbitMqHealthCheck();
            configurator.UsingInMemory((_, _) => { });
        });

        await using var provider = services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        Assert.Contains(registrations, registration => registration.Name == "rabbitmq");
    }

    [Fact]
    public void ConfigureRabbitMqHealthCheck_RejectsNullConfigurator()
    {
        var exception = Assert.Throws<ArgumentNullException>(
            () => HealthCheckRegistrationExtensions.ConfigureRabbitMqHealthCheck(null!));

        Assert.Equal("configurator", exception.ParamName);
    }
}
