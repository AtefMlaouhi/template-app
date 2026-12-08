namespace Egma.Technical.Observability;

public static class ObservabilityConstants
{
    // Service names
    internal const string SQL_SERVER = "sql-server";
    internal const string LOKI = "LOKI";
    internal const string ELASTICSEARCH = "ELASTICSEARCH";
    internal const string ZIPKIN = "ZIPKIN";
    internal const string KEYCLOAK = "KEYCLOAK";
    internal const string RABBITMQ = "RabbitMq";
    internal const string AZURE_SERVICE_BUS = "Azure Service Bus";
    internal const string MASS_TRANSIT = "Masstransit";
    internal const string HANGFIRE = "Hangfire";

    // Tag keys
    internal const string PEER_SERVICE = "peer.service";
    internal const string MESSAGING_SYSTEM = "messaging.system";
    internal const string NET_PEER_NAME = "net.peer.name";
    internal const string NET_PEER_PORT = "net.peer.port";
    internal const string HTTP_TARGET_SERVICE = "http.target_service";
    internal const string RPC_SERVICE = "rpc.service";
    internal const string OTEL_EXPORT_SUCCESS = "otel.export.success";
    internal const string HTTP_STATUS_CODE = "http.status_code";
    internal const string DB_COMMAND_TYPE = "db.command_type";
    internal const string DB_SYSTEM = "db.system";
    internal const string DB_DATABASE = "db.database";
    internal const string DB_DATA_SOURCE = "db.data_source";

    // Global attribute keys
    internal const string ENV = "env";
    internal const string APP_ID = "appId";
    internal const string APP_NAME = "appName";
    internal const string DB_SERVER = "db.server";
    internal const string DB_NAME = "db.name";

    // Filter paths
    public const string HEALTH_PATH = "/q/health";
    public const string HEALTH_READY_PATH = HEALTH_PATH + "/ready";
    public const string HEALTH_DETAILS_PATH = "/q/healthy";
    internal const string METRICS_PATH = "/q/metrics";
    internal const string SWAGGER_PATH = "/swagger";
}
