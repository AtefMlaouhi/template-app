using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Claims;
using Egma.Technical.Correlation;
using Egma.Technical.Middlewares;
using Microsoft.AspNetCore.Http;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Egma.Technical.Tests.Middlewares;

public class LogEnricherMiddlewareUnitTests
{
    [Fact]
    public async Task MissingActivityAndUser_GeneratesCorrelationWithoutUserProperty()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        var sink = new CaptureSink();
        using var logger = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();
        var context = new DefaultHttpContext();
        var middleware = new LogEnricherMiddleware(_ =>
        {
            logger.Information("request");
            return Task.CompletedTask;
        });

        try
        {
            await middleware.InvokeAsync(context);
            Assert.True(Guid.TryParseExact(context.Request.Headers[CorrelationContext.HeaderName].ToString(), "N", out _));
            Assert.DoesNotContain("UserId", Assert.Single(sink.Events).Properties.Keys);
            Assert.Null(CorrelationContext.Current);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task BackgroundLog_UsesSnapshottedUserAfterRequestFinishes()
    {
        var sink = new CaptureSink();
        using var logger = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();
        using var activity = new Activity("hierarchical").SetIdFormat(ActivityIdFormat.Hierarchical).Start();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("userid", "original-user")], "test"))
        };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? background = null;
        var middleware = new LogEnricherMiddleware(_ =>
        {
            background = Task.Run(async () =>
            {
                await release.Task;
                logger.Information("background");
            });
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);
        context.User = new ClaimsPrincipal();
        release.SetResult();
        Assert.NotNull(background);
        await background;

        Assert.Equal("\"original-user\"", Assert.Single(sink.Events).Properties["UserId"].ToString());
        Assert.Equal("original-user", activity.GetTagItem("application.user_id"));
        Assert.True(Guid.TryParseExact(context.Request.Headers[CorrelationContext.HeaderName].ToString(), "N", out _));
    }

    private sealed class CaptureSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();
        public IReadOnlyCollection<LogEvent> Events => _events.ToArray();
        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
    }
}
