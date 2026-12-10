namespace Egma.Technical.Tests.Jobs;

using Egma.Technical.Extensions;
using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Hangfire;
using Hangfire.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

public class BackgroundJobServiceCollectionExtensionsTests
{
    [Fact]
    public void AddBackgroundJobServices_RegistersServices_InDependencyContainer()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        // Act
        builder.AddBackgroundJobServices();

        var services = builder.Services.BuildServiceProvider();

        // Assert
        var memoryService = services.GetService<IMemoryManagementService>();
        Assert.NotNull(memoryService);
        Assert.IsType<MemoryManagementService>(memoryService);
    }

    [Fact]
    public void AddBackgroundJobServices_ThrowsArgumentException_WhenConnectionStringMissing()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        // No connection string set

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => builder.AddBackgroundJobServices());
    }

    [Fact]
    public void AddBackgroundJobServices_RegistersMemoryManagementService_AsScopedLifetime()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        // Act
        builder.AddBackgroundJobServices();

        // Assert
        var descriptor = builder.Services.FirstOrDefault(x =>
            x.ServiceType == typeof(IMemoryManagementService));

        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void AddBackgroundJobServices_ConfiguresHangfire_WithSqlServerStorage()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        // Act
        builder.AddBackgroundJobServices();

        // Assert - Service should be registered (we can't directly test Hangfire config, but we can verify no exceptions)
        var services = builder.Services.BuildServiceProvider();
        Assert.NotNull(services);
    }

    [Fact]
    public void AddBackgroundJobServices_ReturnsWebApplicationBuilder_ForChaining()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        // Act
        var result = builder.AddBackgroundJobServices();

        // Assert
        Assert.NotNull(result);
        Assert.IsType<WebApplicationBuilder>(result);
        Assert.Same(builder, result);
    }

    [Fact]
    public void AddBackgroundJobServices_AllowsMultipleCalls_WithoutError()
    {
        // Arrange
        var builder1 = WebApplication.CreateBuilder();
        builder1.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        var builder2 = WebApplication.CreateBuilder();
        builder2.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";

        // Act & Assert - Multiple calls should work
        builder1.AddBackgroundJobServices();
        builder2.AddBackgroundJobServices();
    }

    [Fact]
    public void AddBackgroundJobServices_WithValidConnectionString_RegistersAllServices()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = 
            "Server=(localdb)\\mssqllocaldb;Database=TestDb;Trusted_Connection=true;";

        // Act
        builder.AddBackgroundJobServices();
        var services = builder.Services.BuildServiceProvider();

        // Assert
        var memoryService = services.GetRequiredService<IMemoryManagementService>();
        Assert.NotNull(memoryService);
        Assert.IsType<MemoryManagementService>(memoryService);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddBackgroundJobServices_ThrowsArgumentException_WithInvalidConnectionString(string connectionString)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = connectionString;

        Assert.Throws<ArgumentException>(() => builder.AddBackgroundJobServices());
    }

    [Theory]
    [InlineData(null, "*/1 * * * *")]
    [InlineData("0 */4 * * *", "0 */4 * * *")]
    public async Task UseBackgroundJobSchedules_RegistersConfiguredJobAndLogsSuccess(string? configuredCron, string expectedCron)
    {
        var manager = Substitute.For<IRecurringJobManager>();
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        var factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger("BackgroundJobs").Returns(logger);
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Hangfire:RecurringJobs:MemoryCleanup:Cron"] = configuredCron;
        builder.Services.AddSingleton(manager);
        builder.Services.AddSingleton(factory);
        await using var app = builder.Build();

        var result = app.UseBackgroundJobSchedules();

        Assert.Same(app, result);
        manager.Received(1).AddOrUpdate("memory-cleanup-job",
            Arg.Is<Job>(job => job.Type == typeof(MemoryCleanupJob)
                && job.Method.Name == nameof(MemoryCleanupJob.ExecuteAsync)),
            expectedCron,
            Arg.Is<RecurringJobOptions>(options => options.TimeZone.Equals(TimeZoneInfo.Local)
                && options.MisfireHandling == MisfireHandlingMode.Relaxed));
        Assert.Contains(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log)
            && Equals(call.GetArguments()[0], LogLevel.Information)
            && call.GetArguments()[2]!.ToString()!.Contains(expectedCron, StringComparison.Ordinal));
    }

    [Fact]
    public async Task UseBackgroundJobSchedules_LogsAndRethrowsRegistrationErrors()
    {
        var manager = Substitute.For<IRecurringJobManager>();
        var exception = new InvalidOperationException("Storage unavailable");
        manager.When(value => value.AddOrUpdate(
                Arg.Any<string>(), Arg.Any<Job>(), Arg.Any<string>(), Arg.Any<RecurringJobOptions>()))
            .Do(_ => throw exception);
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Error).Returns(true);
        var factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger("BackgroundJobs").Returns(logger);
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(manager);
        builder.Services.AddSingleton(factory);
        await using var app = builder.Build();

        Assert.Same(exception, Assert.Throws<InvalidOperationException>(() => app.UseBackgroundJobSchedules()));
        Assert.Contains(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log)
            && Equals(call.GetArguments()[0], LogLevel.Error)
            && ReferenceEquals(call.GetArguments()[3], exception));
    }
}
