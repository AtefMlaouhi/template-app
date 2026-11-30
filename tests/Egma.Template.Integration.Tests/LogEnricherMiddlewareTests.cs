using System.Collections.Concurrent;
using System.Security.Claims;
using Egma.Template.Api.Extensions.Loggings;
using Egma.Template.Api.Middleware;
using Egma.Template.Api.Middlewares.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace Egma.Template.Integration.Tests;

[Collection(nameof(StaticSerilogLoggerCollection))]
public sealed class LogEnricherMiddlewareTests
{
    private const string UserIdClaim = "userid";
    private const string CorrelationHeader = "x-correlation-id";

    [Fact]
    public async Task RequestSummaryAndExceptionHandlerLogs_CarryUserIdResolvedAfterAuthentication_AndCorrelationId()
    {
        var sink = new CapturingSink();
        await using var app = await StartAppAsync(sink);

        using var response = await SendAsync(app, "/throw", correlationId: "corr-1");

        Assert.Equal("corr-1", response.Headers.GetValues(CorrelationHeader).Single());
        var exceptionLog = sink.Events.Single(e => e.MessageTemplate.Text.StartsWith("An unexpected error occurred", StringComparison.Ordinal));
        var requestSummary = sink.Events.Single(e => e.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal));
        foreach (var logEvent in new[] { exceptionLog, requestSummary })
        {
            Assert.Equal("\"user-42\"", logEvent.Properties["UserId"].ToString());
            Assert.Equal("\"corr-1\"", logEvent.Properties["CorrelationId"].ToString());
            Assert.NotNull(logEvent.TraceId);
            Assert.NotNull(logEvent.SpanId);
        }
    }

    [Fact]
    public async Task MissingCorrelationId_IsGeneratedFromTraceId_ReturnedAndPropagatedToOutgoingCalls()
    {
        var sink = new CapturingSink();
        await using var app = await StartAppAsync(sink);

        using var response = await SendAsync(app, "/outgoing", correlationId: null);

        var correlationId = response.Headers.GetValues(CorrelationHeader).Single();
        Assert.Equal(correlationId, await response.Content.ReadAsStringAsync());
        var requestSummary = sink.Events.First(e => e.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal)
            && e.Properties["RequestPath"].ToString() == "\"/outgoing\"");
        Assert.Equal(requestSummary.TraceId!.Value.ToHexString(), correlationId);
    }

    private static async Task<WebApplication> StartAppAsync(CapturingSink sink)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Prod" });
        // UseSerilogRequestLogging writes through the static logger, as configured by Host.UseSerilog in Program.
        Log.Logger = new LoggerConfiguration().MinimumLevel.Verbose().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();
        builder.Host.UseSerilog();
        builder.AddHeaderPropagation();
        builder.Services.AddExceptionHandling();
        builder.Services.AddHttpClient("downstream").AddHeaderPropagation();

        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseLogEnricher();
        app.UseHeaderPropagation();
        app.UseRequestLogging();
        app.UseExceptionHandler();
        // Simulates authentication running later in the pipeline than the log enricher.
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(UserIdClaim, "user-42")], "Test"));
            return next(context);
        });
        app.MapGet("/throw", IResult () => throw new InvalidOperationException("boom"));
        app.MapGet("/echo", (HttpRequest request) => request.Headers[CorrelationHeader].ToString());
        app.MapGet("/outgoing", async (IHttpClientFactory factory, HttpContext context) =>
        {
            var client = factory.CreateClient("downstream");
            return await client.GetStringAsync($"{context.Request.Scheme}://{context.Request.Host}/echo");
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpResponseMessage> SendAsync(WebApplication app, string path, string? correlationId)
    {
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (correlationId is not null)
            {
                request.Headers.Add(CorrelationHeader, correlationId);
            }
            var response = await client.SendAsync(request);
            await response.Content.LoadIntoBufferAsync();
            return response;
        }
        finally
        {
            await app.StopAsync();
            await Log.CloseAndFlushAsync();
        }
    }

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();

        public IReadOnlyList<LogEvent> Events => [.. _events];

        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
    }
}

[CollectionDefinition(nameof(StaticSerilogLoggerCollection), DisableParallelization = true)]
public sealed class StaticSerilogLoggerCollection;
