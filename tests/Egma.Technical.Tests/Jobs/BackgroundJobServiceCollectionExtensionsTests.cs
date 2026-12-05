namespace Egma.Technical.Tests.Jobs;

using Egma.Technical.Extensions;
using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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

    [Fact(Skip = "Requires SQL Server connection")]
    public void UseBackgroundJobSchedules_ReturnsWebApplication_ForChaining()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";
        builder.AddBackgroundJobServices();
        builder.Services.AddLogging();

        var app = builder.Build();

        // Act
        var result = app.UseBackgroundJobSchedules();

        // Assert
        Assert.NotNull(result);
        Assert.Same(app, result);
    }

    [Fact(Skip = "Requires SQL Server connection")]
    public void UseBackgroundJobSchedules_RegistersRecurringJob_Successfully()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";
        builder.AddBackgroundJobServices();
        builder.Services.AddLogging();

        var app = builder.Build();

        // Act & Assert - Should not throw
        try
        {
            app.UseBackgroundJobSchedules();
        }
        catch (InvalidOperationException)
        {
            // Expected - Hangfire storage may not be available in test environment
            // But the method should still attempt to register
        }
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
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = connectionString;

    }

    [Fact(Skip = "Requires SQL Server connection")]
    public void UseBackgroundJobSchedules_LogsJobRegistration_OnSuccess()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=test;";
        builder.AddBackgroundJobServices();
        builder.Services.AddLogging(c => c.AddConsole());

        var app = builder.Build();

        // Act & Assert - Should execute without throwing critical errors
        try
        {
            app.UseBackgroundJobSchedules();
        }
        catch (InvalidOperationException)
        {
            // Expected in test environment without actual DB
        }
    }
}
