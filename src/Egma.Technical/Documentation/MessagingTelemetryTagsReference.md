## Messaging Telemetry Tags - Quick Reference

### RabbitMQ Publishing Tags

| Tag Name | Value | Description |
|----------|-------|-------------|
| `messaging.system` | "rabbitmq" | Identifies RabbitMQ as the messaging broker |
| `notification.destination` | "Internal" / "External" / "Both" | Routing destination for the notification |
| `messaging.message_type` | "{NotificationType}" | Type name of the notification class |
| `messaging.operation` | "publish" | Indicates a publish operation |
| `server.address` | "localhost" | RabbitMQ server hostname |
| `server.port` | 5672 | RabbitMQ AMQP port |
| `messaging.rabbitmq.exchange` | "E_{NotificationType}" | Exchange name in RabbitMQ |

**Example Activity:**
```
Activity: "publish DemoNotification"
Kind: Producer
Tags:
  messaging.system = rabbitmq
  notification.destination = Both
  messaging.message_type = DemoNotification
  messaging.operation = publish
  server.address = localhost
  server.port = 5672
  messaging.rabbitmq.exchange = E_DemoNotification
```

### Azure Service Bus Routing Tags

| Tag Name | Value | Description |
|----------|-------|-------------|
| `messaging.system` | "azure-service-bus" | Identifies Azure Service Bus |
| `notification.destination` | "External" | External notifications only |
| `messaging.message_type` | "{NotificationType}" | Type name of the notification class |
| `messaging.operation` | "route" | Indicates a routing operation (consumer) |
| `messaging.azurebus.queue` | "queue.1" | Destination queue name |

**Example Activity:**
```
Activity: "route DemoNotification to azurebus"
Kind: Internal
Tags:
  messaging.system = azure-service-bus
  notification.destination = External
  messaging.message_type = DemoNotification
  messaging.operation = route
  messaging.azurebus.queue = queue.1
```

### Azure Service Bus Sending Tags

| Tag Name | Value | Description |
|----------|-------|-------------|
| `messaging.system` | "azure-service-bus" | Identifies Azure Service Bus |
| `messaging.azurebus.queue` | "queue.1" | Destination queue name |
| `messaging.message_type` | "{NotificationType}" | Type name of the notification class |
| `messaging.operation` | "send" | Indicates a send operation |
| `messaging.azurebus.endpoint` | "sb://localhost" | Service Bus endpoint URI |
| `server.address` | "localhost" | Service Bus host |

**Example Activity:**
```
Activity: "send-to-azure-servicebus"
Kind: Producer
Tags:
  messaging.system = azure-service-bus
  messaging.azurebus.queue = queue.1
  messaging.message_type = DemoNotification
  messaging.operation = send
  messaging.azurebus.endpoint = sb://localhost
  server.address = localhost
```

### Error Tags

| Tag Name | Value | Description |
|----------|-------|-------------|
| `error` | true | Indicates an error occurred |
| `error.type` | "{ExceptionType}" | Type name of the exception |

**Example:**
```
error = true
error.type = ServiceBusException
```

### Common Filters for Zipkin

**All RabbitMQ operations:**
```
tag: messaging.system = "rabbitmq"
```

**All Azure Service Bus operations:**
```
tag: messaging.system = "azure-service-bus"
```

**Publishing operations:**
```
tag: messaging.operation = "publish"
```

**Routing/Consumer operations:**
```
tag: messaging.operation = "route"
```

**Send operations:**
```
tag: messaging.operation = "send"
```

**External notifications only:**
```
tag: notification.destination = "External"
```

**Both internal and external:**
```
tag: notification.destination = "Both"
```

**Specific notification type:**
```
tag: messaging.message_type = "DemoNotification"
```

**Failed operations:**
```
tag: error = "true"
```

### Trace Flow for Each Destination

#### Internal Destination
```
publish DemoNotification [RabbitMQ]
├─ messaging.system=rabbitmq
├─ notification.destination=Internal
└─ messaging.operation=publish
↓
(Stops at RabbitMQ - no routing to Azure)
```

#### External Destination
```
publish DemoNotification [RabbitMQ]
├─ messaging.system=rabbitmq
├─ notification.destination=External
└─ messaging.operation=publish
↓
route DemoNotification to azurebus [Consumer]
├─ messaging.system=azure-service-bus
├─ messaging.operation=route
└─ messaging.azurebus.queue=queue.1
↓
send-to-azure-servicebus [Sender]
├─ messaging.system=azure-service-bus
├─ messaging.operation=send
└─ messaging.azurebus.endpoint=sb://localhost
```

#### Both Destination
```
publish DemoNotification [RabbitMQ]
├─ messaging.system=rabbitmq
├─ notification.destination=Both
└─ messaging.operation=publish
↓
(Continues in RabbitMQ)
↓
route DemoNotification to azurebus [Consumer]
├─ messaging.system=azure-service-bus
├─ messaging.operation=route
└─ messaging.azurebus.queue=queue.1
↓
send-to-azure-servicebus [Sender]
├─ messaging.system=azure-service-bus
├─ messaging.operation=send
└─ messaging.azurebus.endpoint=sb://localhost
(Sent to both brokers)
```

### OpenTelemetry Compliance

All tags follow the [OpenTelemetry Semantic Conventions for Messaging](https://opentelemetry.io/docs/specs/semconv/messaging/messaging-spans/):

- Standard attribute names (e.g., `messaging.system`, `messaging.destination`)
- Span kind classification (Producer, Consumer, Internal)
- Error handling with standard error tags
- Server/endpoint information for correlation

This ensures compatibility with any OTEL-compliant backend (Zipkin, Jaeger, Datadog, etc.).
