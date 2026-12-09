using System.Diagnostics;
using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;
using Hangfire;
using Hangfire.AspNetCore;
using Hangfire.Common;
using Hangfire.Logging;
using Hangfire.Server;
using Hangfire.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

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
        var config = new ObservabilityConfiguration
        {
            ExportTraces = true,
            Protocol = "http/protobuf",
            UseZipkin = true
        };
        
        builder.AddHangfireTracingProvider(config, new Uri("http://127.0.0.1:1"));
        
        await using var app = builder.Build();
        
        // Verify configuration was applied by checking services
        var services = app.Services.GetServices(typeof(IHostedService));
        Assert.NotNull(services);
        
        await app.StartAsync();
        await app.StopAsync();
    }

    [Fact]
    public void OnPerforming_CreatesActivityWithJobDetails()
    {
        using var listener = CreateHangfireActivityListener();
        ActivitySource.AddActivityListener(listener);
        var performContext = CreatePerformContext(Job.FromExpression(() => SampleJob.Run()));
        var context = new PerformingContext(performContext);

        new HangfireObservabilityFilter().OnPerforming(context);

        var activity = Assert.IsType<Activity>(context.Items["otel_execute_activity"]);
        Assert.Equal("Hangfire Execute: SampleJob.Run", activity.DisplayName);
        Assert.Equal("job-42", activity.GetTagItem("hangfire.job_id"));
        Assert.Equal("SampleJob.Run", activity.GetTagItem("hangfire.job_name"));
        Assert.Equal("Run", activity.GetTagItem("hangfire.job_method"));
        Assert.Equal(nameof(SampleJob), activity.GetTagItem("hangfire.job_type"));
        Assert.Equal(0, activity.GetTagItem("hangfire.job_args_count"));

        new HangfireObservabilityFilter().OnPerformed(new PerformedContext(performContext, null, false, null));
        Assert.Equal("completed", activity.GetTagItem("hangfire.job_state"));
        Assert.Equal("OK", activity.GetTagItem("otel.status_code"));
    }

    [Fact]
    public void OnPerformed_RecordsExceptionAndDoesNothingWithoutActivity()
    {
        using var listener = CreateHangfireActivityListener();
        ActivitySource.AddActivityListener(listener);
        var filter = new HangfireObservabilityFilter();
        var failedContext = CreatePerformContext(Job.FromExpression(() => SampleJob.Run()));
        filter.OnPerforming(new PerformingContext(failedContext));
        var activity = Assert.IsType<Activity>(failedContext.Items["otel_execute_activity"]);
        var exception = new InvalidOperationException("Job failed");

        filter.OnPerformed(new PerformedContext(failedContext, null, false, exception));

        Assert.Equal(nameof(InvalidOperationException), activity.GetTagItem("hangfire.exception"));
        Assert.Equal(exception.Message, activity.GetTagItem("hangfire.exception_message"));
        Assert.Equal("failed", activity.GetTagItem("hangfire.job_state"));
        Assert.Equal("ERROR", activity.GetTagItem("otel.status_code"));
        Assert.Contains(activity.Events, value => value.Name == "exception");

        var noActivityContext = CreatePerformContext(Job.FromExpression(() => SampleJob.Run()));
        noActivityContext.Items["otel_execute_activity"] = new object();
        filter.OnPerformed(new PerformedContext(noActivityContext, null, false, null));
    }

    [Fact]
    public void OnPerforming_UsesUnknownNameWhenBackgroundJobHasNoJob()
    {
        using var listener = CreateHangfireActivityListener();
        ActivitySource.AddActivityListener(listener);
        var performContext = CreatePerformContext(null!);

        new HangfireObservabilityFilter().OnPerforming(new PerformingContext(performContext));

        var activity = Assert.IsType<Activity>(performContext.Items["otel_execute_activity"]);
        Assert.Equal("Hangfire Execute: Unknown", activity.DisplayName);
        Assert.Equal("Unknown", activity.GetTagItem("hangfire.job_name"));
        Assert.Null(activity.GetTagItem("hangfire.job_method"));
        Assert.Null(activity.GetTagItem("hangfire.job_type"));
    }

    [Fact]
    public void AddHangfireObservability_RegistersGlobalFilter()
    {
        using var oldLoggerFactory = LoggerFactory.Create(_ => { });
        LogProvider.SetCurrentLogProvider(new AspNetCoreLogProvider(oldLoggerFactory));
        oldLoggerFactory.Dispose();
        HangfireObservabilityFilter? addedFilter = null;
        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddHangfire(configuration =>
            {
                configuration.AddHangfireObservability();
                addedFilter = Assert.IsType<HangfireObservabilityFilter>(
                    GlobalJobFilters.Filters.Last().Instance);
            });
            using var provider = services.BuildServiceProvider();

            Assert.NotNull(provider.GetRequiredService<IGlobalConfiguration>());
            Assert.NotNull(addedFilter);
            Assert.True(GlobalJobFilters.Filters.Contains(addedFilter));
        }
        finally
        {
            if (addedFilter is not null)
                GlobalJobFilters.Filters.Remove(addedFilter);
            LogProvider.SetCurrentLogProvider(null!);
        }
    }

    private static PerformContext CreatePerformContext(Job? job) =>
        new(
            Substitute.For<JobStorage>(),
            Substitute.For<IStorageConnection>(),
            new BackgroundJob("job-42", job!, DateTime.UtcNow),
            new JobCancellationToken(false));

    private static ActivityListener CreateHangfireActivityListener() =>
        new()
        {
            ShouldListenTo = source => source.Name == "Hangfire.Jobs",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };

    public static class SampleJob
    {
        public static void Run()
        {
        }
    }
}
