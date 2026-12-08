# RabbitMQ Observability Distinction Summary

## Overview

You now have full OpenTelemetry observability that **distinguishes MassTransit → RabbitMQ interactions** at the tracing level. All messages published, sent, or consumed through MassTransit are automatically tagged with RabbitMQ-specific metadata in Zipkin/OpenTelemetry traces.

## What Changed

### New File: MassTransitRabbitMqObservability.cs

**Location**: `src/Egma.Technical/Observability/MassTransitRabbitMqObservability.cs`

This file implements an `ActivityListener` that:
- Intercepts all MassTransit activity sources
- Intercepts RabbitMQ client activity sources
- Enriches them with RabbitMQ-specific OpenTelemetry tags:
  - `peer.service=RabbitMq`
  - `messaging.system=RabbitMq`
  - `messaging.transport=RabbitMQ`
  - `messaging.operation` (publish/send/consume)
  - `messaging.message_type` (extracted from activity names)

### Modified Files

1. **WebApplicationObservability.cs**
   - Added initialization call: `MassTransitRabbitMqObservability.AddMassTransitRabbitMqObservability()`
   - Runs during app startup before OpenTelemetry builder is configured

2. **ServiceCollectionExtensions.cs** (cleaned up)
   - Removed unnecessary method call

## Trace Structure in Zipkin

### Before
```
Application Span
  └─ MassTransit Span (service=Masstransit)
      └─ RabbitMQ Span (service=RabbitMq)
         └─ [RabbitMQ client spans]
```

### After (Same, but with RabbitMQ Tags)
```
Application Span
  └─ MassTransit Span (service=Masstransit)
     ├─ peer.service=RabbitMq ✓ NEW
     ├─ messaging.system=RabbitMq ✓ NEW
     ├─ messaging.transport=RabbitMQ ✓ NEW
     ├─ messaging.operation=publish|send|consume ✓ NEW
     └─ messaging.message_type=NotificationMessage ✓ NEW
      └─ RabbitMQ Span (service=RabbitMq)
         └─ [RabbitMQ client spans]
```

## Viewing in Zipkin

### Filter by RabbitMQ Interactions

1. Open Zipkin: http://localhost:9411
2. **Search** → Find traces
3. **Service Name** → Select `Masstransit`
4. **Tags** → Add filter: `peer.service=RabbitMq`
5. **Search** → View all MassTransit messages to RabbitMQ

### Filter by Message Type

To trace specific messages (e.g., `OrderCreatedEvent`):

1. **Search** → Find traces
2. **Service Name** → Select `Masstransit`
3. **Tags** → Add filter: `messaging.message_type=OrderCreatedEvent`
4. **Search**

### Filter by Operation

To view only published messages:

1. **Search** → Find traces
2. **Service Name** → Select `Masstransit`
3. **Tags** → Add filter: `messaging.operation=publish`
4. **Search**

## Technical Details

### How It Works

1. **At Startup**: `AddMassTransitRabbitMqObservability()` is called in `WebApplicationObservability.AddTelemetry()`

2. **ActivityListener Registration**: 
   - Listens for activities from `MassTransit` and `RabbitMQ.Client` sources
   - For each activity, calls `ActivityStarted` callback

3. **Activity Enrichment**:
   - `EnrichMassTransitActivity()` - Adds RabbitMQ tags to MassTransit spans
   - `EnrichRabbitMqActivity()` - Marks RabbitMQ client spans with peer service info

4. **Tag Propagation**: All tags are automatically exported to Zipkin/OTLP

### Code Location

The core implementation:

```csharp
var listener = new ActivityListener
{
    ShouldListenTo = source => 
        source.Name == "MassTransit" || 
        source.Name == "RabbitMQ.Client",
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => 
        ActivitySamplingResult.AllDataAndRecorded,
};

listener.ActivityStarted = activity =>
{
    if (activity.Source.Name == "MassTransit")
        EnrichMassTransitActivity(activity);  // Adds RabbitMQ tags
    else if (activity.Source.Name == "RabbitMQ.Client")
        EnrichRabbitMqActivity(activity);     // Adds peer service tags
};

ActivitySource.AddActivityListener(listener);
```

## Tags Added to Spans

### For MassTransit Activities

| Tag | Value | Example |
|-----|-------|---------|
| `peer.service` | `RabbitMq` | Used by Zipkin for service linking |
| `messaging.system` | `RabbitMq` | Identifies the messaging system |
| `messaging.transport` | `RabbitMQ` | Transport protocol |
| `messaging.operation` | `publish` / `send` / `consume` | Operation type |
| `messaging.message_type` | Message class name | `OrderCreatedEvent` |

### For RabbitMQ Client Activities

| Tag | Value | Example |
|-----|-------|---------|
| `peer.service` | `RabbitMq` | Marks as RabbitMQ peer |
| `messaging.system` | `amqp` | AMQP protocol |
| `messaging.transport` | `RabbitMQ` | Transport protocol |

## Benefits

✅ **Clear Service Identification**: Zipkin now shows RabbitMQ as a distinct service node

✅ **Message Tracing**: Can filter by message type, operation, and status

✅ **Performance Analysis**: Can compare publish vs consume vs send latencies

✅ **Failure Tracking**: Failed operations are marked with operation-specific failure tags

✅ **No Code Changes Required**: Automatic for all MassTransit messages

## Verification

To verify the enhancement is working:

1. Start the application with Zipkin enabled
2. Send a test message via demo job or API endpoint
3. Open Zipkin UI at http://localhost:9411
4. Search for traces with:
   - Service: `Masstransit`
   - Tags: `peer.service=RabbitMq`
5. Inspect the spans - you should see all RabbitMQ-related tags present

## Documentation

- Full guide: [MASSTRANSIT_RABBITMQ_OBSERVABILITY.md](/Users/atefmlaouhi/Documents/egma/egma-template/MASSTRANSIT_RABBITMQ_OBSERVABILITY.md)
- Implementation: [MassTransitRabbitMqObservability.cs](/Users/atefmlaouhi/Documents/egma/egma-template/src/Egma.Technical/Observability/MassTransitRabbitMqObservability.cs)
