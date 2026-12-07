## Messaging Telemetry & Observability

### Overview

The Egma Template project includes comprehensive OpenTelemetry instrumentation for messaging operations across RabbitMQ and Azure Service Bus. This enables end-to-end tracing of notification events in distributed tracing backends like Zipkin.

### Telemetry Architecture

```
Application (Egma.Template.Api)
  ↓
NotificationPublisher [Activity: "publish {NotificationType}"]
  ├─ Tags: messaging.system=rabbitmq, notification.destination=Internal|External|Both
  ├─ Tags: messaging.operation=publish, server.address=localhost, server.port=5672
  ├─ Tags: messaging.rabbitmq.exchange=E_{NotificationType}
  ↓
MassTransit Bus (RabbitMQ)
  ├─ Internal notifications: stopped here (RabbitMQ)
  ├─ External/Both notifications: routed to consumer
  ↓
ExternalNotificationRoutingConsumer [Activity: "route {NotificationType} to azurebus"]
  ├─ Tags: messaging.system=azure-service-bus, notification.destination=External
  ├─ Tags: messaging.operation=route, messaging.azurebus.queue=queue.1
  ↓
AzureServiceBusNotificationSender [Activity: "send-to-azure-servicebus"]
  ├─ Tags: messaging.system=azure-service-bus, messaging.azurebus.queue=queue.1
  ├─ Tags: messaging.operation=send, messaging.azurebus.endpoint=sb://localhost
  ↓
Azure Service Bus Queue
```

### OpenTelemetry Tags Reference

#### RabbitMQ Publishing Tags
- `messaging.system`: "rabbitmq" - identifies the messaging broker
- `notification.destination`: "Internal" | "External" | "Both" - routing destination
- `messaging.message_type`: "{NotificationType}" - notification class name
- `messaging.operation`: "publish" - indicates publishing operation
- `server.address`: "localhost" - RabbitMQ host
- `server.port`: 5672 - RabbitMQ port
- `messaging.rabbitmq.exchange`: "E_{NotificationType}" - exchange name

#### Azure Service Bus Tags
- `messaging.system`: "azure-service-bus" - identifies Azure Service Bus
- `messaging.azurebus.queue`: "queue.1" - queue name
- `messaging.message_type`: "{NotificationType}" - notification class name
- `messaging.operation`: "route" | "send" - routing or sending operation
- `messaging.azurebus.endpoint`: "sb://localhost" - Service Bus endpoint
- `server.address`: "localhost" - Service Bus host

#### Error Tags
- `error`: true - indicates an error occurred
- `error.type`: "{ExceptionType}" - exception type name

### Configuration

Telemetry is configured in `MessagingTracing.cs`:

```csharp
// RabbitMQ instrumentation
tracerProviderBuilder.AddRabbitMQInstrumentation()

// Application activity sources
.AddSource("Egma.Technical.Messaging.Notifications")
.AddSource("Egma.Technical.Messaging.External")

// Export to OTLP (Zipkin/Jaeger)
.AddOtlpExporter(otlpOptions =>
{
    otlpOptions.Endpoint = "http://localhost:4317";
    otlpOptions.Protocol = OtlpExportProtocol.Grpc;
});
```

### Activity Sources

Two custom activity sources emit spans:

1. **Egma.Technical.Messaging.Notifications**
   - `NotificationPublisher`: Publishes notifications to MassTransit/RabbitMQ
   - Operation: "publish {NotificationType}"
   - Kind: Producer (ActivityKind.Producer)

2. **Egma.Technical.Messaging.External**
   - `ExternalNotificationRoutingConsumer`: Routes to Azure Service Bus
   - `AzureServiceBusNotificationSender`: Sends to Azure Service Bus
   - Operations: "route {NotificationType} to azurebus", "send-to-azure-servicebus"
   - Kind: Internal (ActivityKind.Internal)

### Zipkin Visualization

In Zipkin, the full trace shows:

**Example Trace for "Both" Notification:**
```
Trace ID: abc123def456...

│ egma.template.api (Root)
│  ├─ publish DemoNotification
│  │   ├─ messaging.system=rabbitmq
│  │   ├─ notification.destination=Both
│  │   └─ message_type=DemoNotification
│  │
│  ├─ rabbitmq (MassTransit/RabbitMQ instrumentation)
│  │   ├─ AMQP Publish
│  │   └─ routing_key=DemoNotification
│  │
│  ├─ route DemoNotification to azurebus
│  │   ├─ messaging.system=azure-service-bus
│  │   ├─ messaging.operation=route
│  │   └─ messaging.azurebus.queue=queue.1
│  │
│  └─ send-to-azure-servicebus
│      ├─ messaging.system=azure-service-bus
│      ├─ messaging.operation=send
│      └─ messaging.azurebus.endpoint=sb://localhost
```

### Filtering in Zipkin

**Filter by RabbitMQ operations:**
```
tag: messaging.system = "rabbitmq"
tag: messaging.operation = "publish"
```

**Filter by Azure Service Bus operations:**
```
tag: messaging.system = "azure-service-bus"
tag: messaging.operation = "send"
```

**Filter by notification destination:**
```
tag: notification.destination = "External"
tag: messaging.azurebus.queue = "queue.1"
```

**Filter by message type:**
```
tag: messaging.message_type = "DemoNotification"
```

### Export Configuration

Tracing is exported to OpenTelemetry Collector (OTLP) or Zipkin based on `OpenTelemetry` configuration:

```json
{
  "OpenTelemetry": {
    "ExportTraces": true,
    "CollectorUri": "http://localhost:4317",
    "UseZipkin": true
  }
}
```

### Testing Telemetry

To verify telemetry is working:

1. Start application with `ASPNETCORE_ENVIRONMENT=Development`
2. Startup demo sends three notifications:
   - Internal notification → RabbitMQ only
   - External notification → RabbitMQ + Azure Service Bus (via consumer)
   - Both notification → RabbitMQ + Azure Service Bus (via consumer)
3. Check Zipkin UI at `http://localhost:9411`
4. Search traces by service name or tags
5. Verify spans show correct tags and destinations

### Implementation Files

- **MessagingTelemetryTags.cs**: Constants for all telemetry tags
- **NotificationActivitySource.cs**: Activity source creation helper
- **NotificationPublisher.cs**: Creates "publish" activities with RabbitMQ tags
- **ExternalNotificationRoutingConsumer.cs**: Creates "route" activities with Azure Bus tags
- **AzureServiceBusNotificationSender.cs**: Creates "send" activities with Azure Bus tags
- **MessagingTracing.cs**: Configures RabbitMQ instrumentation and activity sources

### OpenTelemetry Semantic Conventions

This implementation follows the official OpenTelemetry Semantic Conventions:
- [Messaging Spans](https://opentelemetry.io/docs/specs/semconv/messaging/messaging-spans/)
- [Messaging Events](https://opentelemetry.io/docs/specs/semconv/messaging/messaging-events/)

The tags use standard attribute names like `messaging.system`, `messaging.destination`, `messaging.message_type`, etc., ensuring compatibility with OTEL-aware tools.
