namespace Egma.Template.Api.Extensions.Observability;

using Configurations;

/// <summary>
/// Single source of truth for the OpenTelemetry resource and OTLP endpoints shared by logs, traces and metrics.
/// </summary>
[ExcludeFromCodeCoverage]
internal static class ObservabilityResource
{
    internal const string SERVICE_NAME = "service.name";
    internal const string SERVICE_INSTANCE_ID = "service.instance.id";
    internal const string DEPLOYMENT_ENVIRONMENT = "deployment.environment";
    internal const string DEPLOYMENT_ENVIRONMENT_NAME = "deployment.environment.name";

    internal static string GetServiceName(IHostEnvironment environment) => environment.ApplicationName;

    internal static string ServiceInstanceId => Environment.MachineName;

    internal static Dictionary<string, object> GetAttributes(IHostEnvironment environment) => new()
    {
        [SERVICE_NAME] = GetServiceName(environment),
        [SERVICE_INSTANCE_ID] = ServiceInstanceId,
        [DEPLOYMENT_ENVIRONMENT] = environment.EnvironmentName,
        [DEPLOYMENT_ENVIRONMENT_NAME] = environment.EnvironmentName
    };

    internal static bool UsesHttpProtobuf(ObservabilityConfiguration configuration) =>
        string.Equals(configuration.Protocol, "http/protobuf", StringComparison.OrdinalIgnoreCase)
        || string.Equals(configuration.Protocol, "HttpProtobuf", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// gRPC uses the collector URI as-is; HTTP/protobuf requires the signal path (e.g. <c>/v1/logs</c>) when the endpoint is set explicitly.
    /// </summary>
    internal static Uri GetSignalEndpoint(Uri collectorUri, ObservabilityConfiguration configuration, string signal) =>
        UsesHttpProtobuf(configuration)
            ? new Uri(collectorUri, $"{collectorUri.AbsolutePath.TrimEnd('/')}/v1/{signal}")
            : collectorUri;
}
