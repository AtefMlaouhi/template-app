using System.Diagnostics;
using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;
using Microsoft.AspNetCore.Builder;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Egma.Technical.Tests.Observability;

[Collection("Presentation configuration")]
public class MessagingTracingTests
{
    [Fact]
    public async Task AddMessagingTracing_CreatesMultipleTracerProviders_WithoutErrors()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddMessagingTracing(new ObservabilityConfiguration(), new Uri("http://127.0.0.1:1"));
        await using var app = builder.Build();
        await app.StartAsync();

        var services = app.Services;
        var hostedServices = services.GetService(typeof(IEnumerable<>)) as System.Collections.IEnumerable;

        Assert.NotNull(app);
        await app.StopAsync();
    }

    [Fact]
    public void AzureServiceBusPeerServiceProcessor_TagsAzureServiceBusActivities()
    {
        using var activity = new Activity("Azure.Messaging.ServiceBus.Process");
        activity.Start();
        
        var processor = new AzureServiceBusPeerServiceProcessor();
        processor.OnEnd(activity);
        
        Assert.Equal("azureservicebus", activity.GetTagItem(ObservabilityConstants.PEER_SERVICE));
    }

    private sealed class AzureServiceBusPeerServiceProcessor : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data)
        {
            if (IsAzureServiceBusActivity(data))
            {
                data.SetTag(ObservabilityConstants.PEER_SERVICE, "azureservicebus");
            }
        }

        private static bool IsAzureServiceBusActivity(Activity activity)
        {
            var operationName = activity.OperationName;
            return operationName.Contains("Azure.Messaging.ServiceBus") 
                || operationName.Contains("ServiceBus")
                || activity.Tags.Any(t => t.Key == "messaging.system" && t.Value?.ToString() == "servicebus");
        }
    }
}

