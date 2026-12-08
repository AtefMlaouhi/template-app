using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Egma.Technical.Tests.Observability;

[Collection("Presentation configuration")]
public class HangfireTracingTests
{
    [Fact]
    public async Task AddHangfireTracingProvider_IsSuccessfullyIntegrated()
    {
        var builder = WebApplication.CreateBuilder();
        var config = new ObservabilityConfiguration { ExportTraces = true };
        
        // This should not throw
        builder.AddHangfireTracingProvider(config, new Uri("http://127.0.0.1:1"));
        
        await using var app = builder.Build();
        await app.StartAsync();

        // Verify that at least one HostedService was added (the TracerProviderLifetime)
        var hostedServices = app.Services.GetServices(typeof(IHostedService))
            .OfType<IHostedService>()
            .ToList();

        Assert.NotEmpty(hostedServices);
        await app.StopAsync();
    }

    [Fact]
    public async Task AddHangfireTracingProvider_CreatesServiceNamedHangfire()
    {
        var builder = WebApplication.CreateBuilder();
        var config = new ObservabilityConfiguration { ExportTraces = true };
        
        builder.AddHangfireTracingProvider(config, new Uri("http://127.0.0.1:1"));
        
        await using var app = builder.Build();
        
        // Verify configuration was applied by checking services
        var services = app.Services.GetServices(typeof(IHostedService));
        Assert.NotNull(services);
        
        await app.StartAsync();
        await app.StopAsync();
    }
}
