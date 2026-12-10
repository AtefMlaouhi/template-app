using Serilog.Context;
using Serilog.Core;
using Serilog.Events;
using System.Diagnostics;

namespace Egma.Technical.Middlewares;

using Egma.Technical.Correlation;
using Egma.Technical.Extensions;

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

        public string? Complete()
        {
            _userId = Volatile.Read(ref _httpContext)?.GetUserIdClaimValue();
            Volatile.Write(ref _httpContext, null);
            return _userId;
        }
    }
}
