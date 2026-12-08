using System.Diagnostics;
using Hangfire;
using Hangfire.Client;
using Hangfire.Common;
using Hangfire.Server;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Egma.Technical.Observability;

using Configurations;

/// <summary>
/// Creates a DEDICATED tracer provider for Hangfire background jobs.
/// Jobs execute outside HTTP request context, so they need their own provider
/// to export spans independently (similar to MassTransit).
/// </summary>
internal static class HangfireTracing
{
    internal static void AddHangfireTracingProvider(this WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri)
    {
        var protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfiguration) ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;

        // DEDICATED TracerProvider for Hangfire jobs (independent of HTTP context)
        var provider = Sdk.CreateTracerProviderBuilder()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: ObservabilityConstants.HANGFIRE,
                    serviceInstanceId: ObservabilityResource.ServiceInstanceId,
                    autoGenerateServiceInstanceId: false)
                .AddAttributes(new Dictionary<string, object>
                {
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT] = builder.Environment.EnvironmentName,
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT_NAME] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.ENV] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.APP_NAME] = ObservabilityResource.GetServiceName(builder.Environment),
                }))
            .AddSource("Hangfire.Jobs")
            .AddOtlpExporter(otlpOptions =>
            {
                otlpOptions.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfiguration, "traces");
                otlpOptions.Protocol = protocol;
            });

        if (observabilityConfiguration.UseZipkin)
        {
#pragma warning disable CS0618
            provider.AddZipkinExporter(zipkinOptions => builder.Configuration.GetSection("Zipkin").Bind(zipkinOptions));
#pragma warning restore CS0618
        }

        builder.Services.AddHostedService(_ => new TracerProviderLifetime(provider.Build()));
    }

    /// <summary>Manages lifecycle of the Hangfire tracer provider on shutdown.</summary>
    private sealed class TracerProviderLifetime(TracerProvider? provider) : IHostedService, IDisposable
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            provider?.ForceFlush();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            provider?.Dispose();
        }
    }
}

/// <summary>
/// OpenTelemetry instrumentation for Hangfire background jobs.
/// Creates spans for job execution, capturing start, completion, and errors.
/// </summary>
internal sealed class HangfireObservabilityFilter : IServerFilter
{
    private static readonly ActivitySource ActivitySource = new ActivitySource("Hangfire.Jobs");

    /// <summary>Hangfire server filter for creating OpenTelemetry spans on job execution.</summary>
    public void OnPerforming(PerformingContext context)
    {
        var activity = ActivitySource.StartActivity("Hangfire.Execute", ActivityKind.Internal);
        if (activity == null) return;

        var jobDisplayName = GetJobDisplayName(context.BackgroundJob.Job);
        activity.DisplayName = $"Hangfire Execute: {jobDisplayName}";
        activity.SetTag("hangfire.job_id", context.BackgroundJob.Id);
        activity.SetTag("hangfire.job_name", jobDisplayName);
        activity.SetTag("hangfire.action", "execute");
        activity.SetTag("peer.service", "hangfire");
        activity.SetTag("background_job.name", jobDisplayName);
        activity.SetTag("background_job.execution_start", DateTime.UtcNow.ToString("O"));

        // Extract job details
        if (context.BackgroundJob.Job is Job job)
        {
            activity.SetTag("hangfire.job_method", job.Method.Name);
            activity.SetTag("hangfire.job_type", job.Type.Name);
            activity.SetTag("hangfire.job_args_count", job.Args.Count);
        }

        // Store activity in context for later retrieval
        context.Items["otel_execute_activity"] = activity;
    }

    public void OnPerformed(PerformedContext context)
    {
        if (context.Items.TryGetValue("otel_execute_activity", out var activityObj) && activityObj is Activity activity)
        {
            var jobDisplayName = GetJobDisplayName(context.BackgroundJob.Job);
            
            if (context.Exception != null)
            {
                activity.SetTag("hangfire.exception", context.Exception.GetType().Name);
                activity.SetTag("hangfire.exception_message", context.Exception.Message);
                activity.SetTag("hangfire.job_state", "failed");
                activity.SetTag("otel.status_code", "ERROR");
                activity.AddException(context.Exception);
            }
            else
            {
                activity.SetTag("hangfire.job_state", "completed");
                activity.SetTag("otel.status_code", "OK");
            }

            activity.SetTag("hangfire.job_id", context.BackgroundJob.Id);
            activity.SetTag("background_job.execution_end", DateTime.UtcNow.ToString("O"));

            activity.Dispose();
        }
    }

    /// <summary>
    /// Helper to extract a human-readable job display name.
    /// </summary>
    private static string GetJobDisplayName(Job job)
    {
        if (job == null) return "Unknown";
        return $"{job.Type.Name}.{job.Method.Name}";
    }
}

/// <summary>
/// Extension to register Hangfire observability in the DI container.
/// </summary>
internal static class HangfireObservabilityExtensions
{
    /// <summary>
    /// Registers Hangfire observability filter with the TracerProvider.
    /// Call this during Hangfire configuration to enable OpenTelemetry tracing.
    /// </summary>
    internal static IGlobalConfiguration AddHangfireObservability(this IGlobalConfiguration hangfireConfig)
    {
        // Register the filter globally
        return hangfireConfig.UseFilter(new HangfireObservabilityFilter());
    }
}
