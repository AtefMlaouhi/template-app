# MassTransit → RabbitMQ Observability

## Overview

The application now distinguishes MassTransit messages sent to RabbitMQ at the observability level. All messages published, sent, or consumed through MassTransit are tagged with RabbitMQ-specific metadata in OpenTelemetry traces.

## How It Works

### Three-Layer Observability

```
Application (Egma.Template.Api)
       ↓ traces
MassTransit (service.name=Masstransit)
       ↓ distinguished with peer.service=RabbitMq
RabbitMQ (service.name=RabbitMq)
```

### Tags Added

Each MassTransit message operation (publish, send, consume) adds these OpenTelemetry tags:

| Tag | Value | Purpose |
|-----|-------|---------|
| `peer.service` | `RabbitMq` | Marks the peer service |
| `messaging.system` | `RabbitMq` | Identifies the messaging system |
| `messaging.message_type` | `{MessageTypeName}` | The type being sent/consumed |
| `messaging.operation` | `publish` / `send` / `consume` | The operation type |
| `messaging.transport` | `RabbitMQ` | Transport protocol |

### Failure Tags

When a message operation fails:

- `messaging.publish.failed` = `true` (for publish failures)
- `messaging.send.failed` = `true` (for send failures)
- `messaging.consume.failed` = `true` (for consume failures)

## Viewing in Zipkin

### Trace Structure

In Zipkin, a typical message flow looks like:

```
Trace: SendNotificationAsync
├─ Span: MassTransit.Send (service=Masstransit)
│  ├─ peer.service=RabbitMq
│  ├─ messaging.system=RabbitMq
│  ├─ messaging.message_type=NotificationMessage
│  ├─ messaging.operation=send
│  └─ messaging.transport=RabbitMQ
└─ Span: RabbitMQ.BasicPublish (service=RabbitMq)
   ├─ messaging.system=amqp
   └─ [RabbitMQ client spans]
```

### Filter by RabbitMQ Interactions

In Zipkin UI:

1. **Search** → Find traces
2. **Service Name** → Select `Masstransit`
3. **Tags** → Add filter: `peer.service=RabbitMq`
4. **Search** → View all MassTransit messages to RabbitMQ

### Filter by Message Type

To trace a specific message type (e.g., `OrderCreatedEvent`):

1. **Search** → Find traces
2. **Service Name** → Select `Masstransit`
3. **Tags** → Add filter: `messaging.message_type=OrderCreatedEvent`

### Filter by Operation

To view only published messages:

1. **Search** → Find traces
2. **Service Name** → Select `Masstransit`
3. **Tags** → Add filter: `messaging.operation=publish`

## Implementation Details

### Message Observers

The `MassTransitRabbitMqObservability` class implements three MassTransit message observers:

- **`RabbitMqPublishObserver`** - Tags `Publish<T>()` calls
- **`RabbitMqSendObserver`** - Tags `Send<T>()` calls
- **`RabbitMqConsumeObserver`** - Tags consumer message handling

Each observer:
1. Intercepts before the operation (`PrePublish`, `PreSend`, `PreConsume`)
2. Retrieves the current OpenTelemetry `Activity`
3. Adds RabbitMQ-specific tags
4. Logs failures on exception

### Configuration

Registered in `ServiceCollectionExtensions.AddMessaging()`:

```csharp
configurator.ConfigureRabbitMqObservability();
```

This line ensures all publish/send/consume operations automatically get RabbitMQ tags.

## Troubleshooting

### Tags not appearing in Zipkin

1. **Verify MassTransit observers are registered**
   ```bash
   # Check application logs for observer initialization
   grep "RabbitMqPublishObserver" logs/app.log
   ```

2. **Verify OpenTelemetry is exporting**
   - Confirm Zipkin collector is running: `http://localhost:9411`
   - Check logs for OTLP export errors

3. **Verify MassTransit spans are being created**
   - Publish a test message
   - Check Zipkin for `Masstransit` service traces

### Message type showing as "Object"

If `messaging.message_type` appears as `Object`:

1. Ensure your message classes are properly named
2. Verify consumer registration with `AddConsumer<T>()`
3. Check for generic message wrappers that might obscure the actual type

## Best Practices

1. **Monitor RabbitMQ Health**
   - Create Zipkin dashboard: Filter for `peer.service=RabbitMq` and failed operations
   - Alert on `messaging.*.failed=true` tags

2. **Performance Analysis**
   - Group by `messaging.message_type` to identify slow message types
   - Compare `messaging.operation=publish` vs `messaging.operation=consume` latencies

3. **Debugging Message Flows**
   - Use correlation IDs to follow messages through the system
   - Filter by message type to see the complete lifecycle

## Future Enhancements

Potential additions:

- Queue/exchange names in tags: `messaging.destination.name`
- Payload size estimation: `messaging.message.payload_size_bytes`
- Consumer concurrency: `messaging.consumer.concurrent_limit`
- Outbox operation tracking: `messaging.outbox.operation`
- Message retry count: `messaging.retry.count`

## See Also

- [ObservabilityConstants.cs](/src/Egma.Technical/Observability/ObservabilityConstants.cs) - Constant definitions
- [MessagingTracing.cs](/src/Egma.Technical/Observability/MessagingTracing.cs) - RabbitMQ instrumentation setup
- [MassTransitRabbitMqObservability.cs](/src/Egma.Technical/Observability/MassTransitRabbitMqObservability.cs) - Message observer implementation
