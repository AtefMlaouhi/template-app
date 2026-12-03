using Serilog.Context;
using Serilog.Core;
using Serilog.Events;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Middlewares;

using Egma.Technical.Correlation;
using Egma.Technical.Extensions;

/// <summary>
/// Single place handling request correlation. Registered first in the pipeline so every log of the request
/// (request summary, exception handlers, application logs) carries <c>CorrelationId</c> and <c>UserId</c>:
/// <list type="bullet">
/// <item>reads <c>x-correlation-id</c> or generates it (W3C trace id of the request when available),</item>
/// <item>writes it back on the request (for header propagation) and on the response,</item>
/// <item>makes it the ambient <see cref="CorrelationContext"/> (Serilog <c>LogContext</c>, Hangfire jobs and MassTransit messages created during the request) and tags the current <see cref="Activity"/>.</item>
/// </list>
/// The user is resolved lazily because authentication runs later in the pipeline.
/// <c>TraceId</c>/<c>SpanId</c> are captured natively by Serilog from <see cref="Activity.Current"/>.
/// </summary>
internal class LogEnricherMiddleware(RequestDelegate next)
{
    internal const string CorrelationIdHeader = CorrelationContext.HeaderName;
    private const string ActivityUserIdTag = "application.user_id";
    private const string ActivityCorrelationIdTag = "application.correlation_id";

    public async Task InvokeAsync(HttpContext context)
    {
        var activity = Activity.Current;
        var correlationId = GetOrCreateCorrelationId(context, activity);
        context.Request.Headers[CorrelationIdHeader] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationIdHeader] = correlationId;
            return Task.CompletedTask;
        });
        activity?.SetTag(ActivityCorrelationIdTag, correlationId);

        var userIdEnricher = new UserIdEnricher(context);
        using (CorrelationContext.Begin(correlationId))
        using (LogContext.Push(userIdEnricher))
        {
            try
            {
                await next(context);
            }
            finally
            {
                var userId = userIdEnricher.Complete();
                if (!string.IsNullOrEmpty(userId))
                {
                    activity?.SetTag(ActivityUserIdTag, userId);
                }
            }
        }
    }

    private static string GetOrCreateCorrelationId(HttpContext context, Activity? activity)
    {
        var correlationId = context.Request.Headers[CorrelationIdHeader].ToString();
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            return correlationId;
        }

        return activity is { IdFormat: ActivityIdFormat.W3C }
            ? activity.TraceId.ToHexString()
            : Guid.NewGuid().ToString("N");
    }

    private sealed class UserIdEnricher(HttpContext httpContext) : ILogEventEnricher
    {
        private HttpContext? _httpContext = httpContext;
        private string? _userId;

        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            var userId = Volatile.Read(ref _httpContext) is { } context ? context.GetUserIdClaimValue() : _userId;
            if (!string.IsNullOrEmpty(userId))
            {
                logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("UserId", userId));
            }
        }

        // Snapshots the user and releases the HttpContext: it is recycled after the request, while the
        // log context may still flow to background work started during the request.
        public string? Complete()
        {
            _userId = Volatile.Read(ref _httpContext)?.GetUserIdClaimValue();
            Volatile.Write(ref _httpContext, null);
            return _userId;
        }
    }
}
