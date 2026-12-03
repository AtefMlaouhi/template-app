using Egma.Technical.Jobs;
using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Tests.Jobs;

public class HangfireExtensionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AddBackgroundJobs_RejectsMissingConnectionString(string? connectionString)
    {
        var builder = CreateBuilder(connectionString);
        Assert.ThrowsAny<ArgumentException>(() => builder.AddBackgroundJobs());
    }

    [Fact]
    public void AddBackgroundJobs_RegistersSqlStorageAndServer()
    {
        var builder = CreateBuilder("Server=127.0.0.1,1;Database=jobs;User Id=test;Password=test;TrustServerCertificate=True;Connect Timeout=1;ConnectRetryCount=0");
        builder.AddBackgroundJobs();
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(JobStorage));
        Assert.Contains(builder.Services, service =>
            service.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
            && (service.ImplementationType?.FullName?.Contains("Hangfire") == true
                || service.ImplementationFactory?.Method.DeclaringType?.FullName?.Contains("Hangfire") == true));
    }

    private static WebApplicationBuilder CreateBuilder(string? connectionString)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString
        });
        return builder;
    }
}
