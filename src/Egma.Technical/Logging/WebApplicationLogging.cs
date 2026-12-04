using Serilog;
using Serilog.Enrichers.ShortTypeName;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;
using Elastic.Ingest.Elasticsearch;
using Elastic.Ingest.Elasticsearch.DataStreams;
using Elastic.Serilog.Sinks;
using Elastic.Transport;

namespace Egma.Technical.Logging;

using Egma.Technical.Middlewares;
using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;

public static class WebApplicationLogging
{
    public static void AddLogging(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.AddHeaderPropagation();
        builder.AddSemanticLogging(GetElasticsearchOptions(builder.Configuration));
    }

    /// <summary>
    /// Captures the correlation header of the incoming request (see <c>UseHeaderPropagation</c>). Outgoing HTTP clients opt in with
    /// <c>services.AddHttpClient&lt;T&gt;().AddHeaderPropagation()</c>; not applied to every client by default because the handler
    /// throws outside an HTTP request (OTLP exporter, MSAL, background jobs).
    /// </summary>
    public static void AddHeaderPropagation(this WebApplicationBuilder builder)
    {
        builder.Services.AddHeaderPropagation(options => options.Headers.Add(LogEnricherMiddleware.CorrelationIdHeader));
    }

    public static void UseRequestLogging(this IApplicationBuilder builder)
    {
        builder.UseSerilogRequestLogging(options =>
        {
            options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestHost", httpContext.Request.Host);
            diagnosticContext.Set("RequestProtocol", httpContext.Request.Protocol);
            diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
            diagnosticContext.Set("RequestContentType", httpContext.Request.ContentType ?? string.Empty);
            diagnosticContext.Set("RequestMethod", httpContext.Request.Method);
            diagnosticContext.Set("RequestParams", MaskQueryString(httpContext.Request.Query));
            diagnosticContext.Set("RequestPath", httpContext.Request.Path);
            diagnosticContext.Set("ResponseStatusCode", httpContext.Response.StatusCode);

            var endpoint = httpContext.GetEndpoint();
            if (endpoint is not null)
            {
                diagnosticContext.Set("EndpointName", endpoint);
            }
        };
            options.GetLevel = (httpContext, _, exception) =>
            GetRequestLogLevel(httpContext, exception);
        });
    }

    // Validated before the host is built so a misconfiguration is reported through the bootstrap logger instead of crashing startup.
    private static ElasticsearchLoggingOptions? GetElasticsearchOptions(IConfiguration configuration)
    {
        var options = configuration.GetSection(ElasticsearchLoggingOptions.SectionName).Get<ElasticsearchLoggingOptions>();
        if (options is null || string.IsNullOrWhiteSpace(options.Uri))
        {
            return null;
        }

        if (!Uri.TryCreate(options.Uri, UriKind.Absolute, out _))
        {
            Log.Warning("Elasticsearch log sink disabled: {ElasticsearchUri} is not a valid absolute URI", options.Uri);
            return null;
        }

        if (string.IsNullOrEmpty(options.ApiKey) && !string.IsNullOrEmpty(options.Username) && string.IsNullOrEmpty(options.Password))
        {
            Log.Warning("Elasticsearch log sink disabled: no password configured for user {ElasticsearchUser}. " +
                "Set Elasticsearch:Password in appsettings.<environment>.secrets.json or the Elasticsearch__Password environment variable",
                options.Username);
            return null;
        }

        return options;
    }

    private static void AddSemanticLogging(this WebApplicationBuilder builder, ElasticsearchLoggingOptions? elasticsearchOptions)
    {
        builder.Host.UseSerilog((context, configuration) =>
        {
            configuration.Enrich.FromLogContext()
                .Enrich.WithThreadId()
                .Enrich.WithAssemblyName()
                .Enrich.WithShortTypeName()
                .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName!)
                .ReadFrom.Configuration(context.Configuration);

            AddOpenTelemetrySink(configuration, context.Configuration, context.HostingEnvironment);
            if (elasticsearchOptions is not null)
            {
                AddElasticsearchSink(configuration, elasticsearchOptions, context.HostingEnvironment);
            }
        });
    }

    private static void AddElasticsearchSink(LoggerConfiguration loggerConfiguration, ElasticsearchLoggingOptions options, IHostEnvironment environment)
    {
        loggerConfiguration.WriteTo.Elasticsearch(
            [new Uri(options.Uri!)],
            sink =>
            {
                sink.DataStream = new DataStreamName("logs", options.Dataset, environment.EnvironmentName.ToLowerInvariant());
                // Creates the index templates at startup; Silent so an unreachable Elasticsearch never prevents the API from starting.
                // The data stream and its backing index are created on the first write.
                sink.BootstrapMethod = BootstrapMethod.Silent;
            },
            transport =>
            {
                if (!string.IsNullOrEmpty(options.ApiKey))
                {
                    transport.Authentication(new ApiKey(options.ApiKey));
                }
                else if (!string.IsNullOrEmpty(options.Username))
                {
                    transport.Authentication(new BasicAuthentication(options.Username, options.Password ?? string.Empty));
                }
            });
    }

    // Configured in code (not in appsettings) so logs share the same collector endpoint, protocol and resource as traces/metrics.
    private static void AddOpenTelemetrySink(LoggerConfiguration loggerConfiguration, IConfiguration configuration, IHostEnvironment environment)
    {
        var observabilityConfig = configuration.GetSection(ObservabilityConfiguration.SectionName).Get<ObservabilityConfiguration>() ?? new ObservabilityConfiguration();
        if (!Uri.TryCreate(observabilityConfig.CollectorUri, UriKind.Absolute, out var collectorUri))
        {
            return;
        }

        loggerConfiguration.WriteTo.OpenTelemetry(options =>
        {
            options.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfig, "logs").ToString();
            options.Protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfig) ? OtlpProtocol.HttpProtobuf : OtlpProtocol.Grpc;
            options.ResourceAttributes = ObservabilityResource.GetAttributes(environment);
        });
    }

    private const string MaskedValue = "***";

    /// <summary>
    /// Keeps parameter names (useful to diagnose a request) but masks every value: query strings may carry
    /// personal data or tokens. Example: <c>?page=2&amp;token=abc</c> becomes <c>?page=***&amp;token=***</c>.
    /// </summary>
    internal static string MaskQueryString(IQueryCollection query) =>
        query.Count == 0
            ? string.Empty
            : "?" + string.Join('&', query.Keys.Select(key => $"{key}={MaskedValue}"));

    internal static LogEventLevel GetRequestLogLevel(HttpContext httpContext, Exception? exception) =>
        httpContext.Response.StatusCode switch
        {
            _ when exception is not null => LogEventLevel.Error,
            >= StatusCodes.Status500InternalServerError => LogEventLevel.Error,
            >= StatusCodes.Status400BadRequest => LogEventLevel.Warning,
            _ when IsTechnicalEndpoint(httpContext.Request.Path) => LogEventLevel.Verbose,
            _ => LogEventLevel.Information
        };

    private static bool IsTechnicalEndpoint(PathString path) =>
        path.Equals(ObservabilityConstants.HEALTH_PATH, StringComparison.OrdinalIgnoreCase)
        || path.Equals(ObservabilityConstants.HEALTH_READY_PATH, StringComparison.OrdinalIgnoreCase)
        || path.Equals(ObservabilityConstants.HEALTH_DETAILS_PATH, StringComparison.OrdinalIgnoreCase)
        || path.Equals(ObservabilityConstants.METRICS_PATH, StringComparison.OrdinalIgnoreCase);
}
