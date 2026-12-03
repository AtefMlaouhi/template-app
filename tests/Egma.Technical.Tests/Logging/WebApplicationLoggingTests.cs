using System.Collections.Concurrent;
using Egma.Technical.Logging;
using Egma.Technical.Tests.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Egma.Technical.Tests.Logging;

[Collection(nameof(StaticSerilogLoggerCollection))]
public class WebApplicationLoggingTests
{
    [Fact]
    public async Task AddLogging_HandlesAbsentOptionalSinkConfiguration()
    {
        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration.Sources.Clear();
            builder.AddLogging();
            await using var app = builder.Build();
            Assert.NotNull(app.Services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    [Theory]
    [InlineData("not-an-absolute-uri", null, null, "not a valid absolute URI")]
    [InlineData("http://127.0.0.1:1", "test-user", null, "no password configured")]
    public async Task AddLogging_ReportsInvalidElasticsearchConfiguration(string uri, string? username, string? password, string expectedMessage)
    {
        var sink = new CaptureSink();
        Log.Logger = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        try
        {
            var builder = CreateBuilder(uri, username, password, null, "http/protobuf");
            builder.AddLogging();

            Assert.Contains(sink.Events, e => e.Level == LogEventLevel.Warning && e.RenderMessage().Contains(expectedMessage));
            await using var app = builder.Build();
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    [Theory]
    [InlineData(null, null, null, null, "grpc")]
    [InlineData("http://127.0.0.1:1", "test-user", "test-password", null, "http/protobuf")]
    [InlineData("http://127.0.0.1:1", null, null, null, "grpc")]
    [InlineData("http://127.0.0.1:1", null, null, "fake-api-key", "grpc")]
    public async Task AddLogging_RegistersConfiguredSinks(string? uri, string? username, string? password, string? apiKey, string protocol)
    {
        try
        {
            var builder = CreateBuilder(uri, username, password, apiKey, protocol);
            builder.AddLogging();
            await using var app = builder.Build();
            Assert.NotNull(app.Services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static WebApplicationBuilder CreateBuilder(string? uri, string? username, string? password, string? apiKey, string protocol)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Elasticsearch:Uri"] = uri,
            ["Elasticsearch:Username"] = username,
            ["Elasticsearch:Password"] = password,
            ["Elasticsearch:ApiKey"] = apiKey,
            ["OpenTelemetry:CollectorUri"] = "http://127.0.0.1:1",
            ["OpenTelemetry:Protocol"] = protocol
        });
        return builder;
    }

    private sealed class CaptureSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();
        public IEnumerable<LogEvent> Events => _events;
        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
    }
}
