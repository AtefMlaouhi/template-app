# 📨 Messaging & Events

## 📌 Overview

The Messaging module provides a complete distributed messaging solution with MassTransit, outbox pattern, and archiving. This ensures reliable message delivery and complete traceability.

## 🏗️ Architecture

```mermaid
graph TB
    Producer["Producer"]
    OutboxArchive["OutboxArchive"]
    OutboxGuard["OutboxArchiveGuard"]
    OutboxReplay["OutboxReplayService"]
    
    Event["Integration Event"]
    Outbox["Outbox Table"]
    Archive["Archive Table"]
    
    MassTransit["MassTransit"]
    RabbitMQ["RabbitMQ<br/>(Internal)"]
    AzureSB["Azure Service Bus<br/>(External)"]
    
    Consumer["Consumer"]
    Handler["Event Handler"]
    
    Producer --> Event
    Event --> Outbox
    Outbox --> OutboxArchive
    OutboxArchive --> Archive
    
    OutboxGuard --> Archive
    OutboxReplay --> Archive
    
    Outbox --> MassTransit
    MassTransit --> RabbitMQ
    MassTransit --> AzureSB
    RabbitMQ --> Consumer
    AzureSB --> Consumer
    Consumer --> Handler
    
    style Producer fill:#4A90E2
    style MassTransit fill:#7ED321
    style RabbitMQ fill:#F5A623
    style AzureSB fill:#9B59B6
    style Consumer fill:#50E3C2
```

## 🔑 Key Components

### 1. **MassTransitIntegrationEventPublisher**
Publishes integration events via MassTransit.

```csharp
public interface IIntegrationEventPublisher
{
    Task PublishAsync<T>(T integrationEvent, CancellationToken ct) 
        where T : class, IIntegrationEventMarker;
    
    Task PublishAsync<T>(T integrationEvent, EventDestination destination, CancellationToken ct) 
        where T : class, IIntegrationEventMarker;
}
```

### 2. **EventDestination Enum**
Specifies where events should be published:

```csharp
public enum EventDestination
{
    /// <summary>Internal events on RabbitMQ for intra-application communication.</summary>
    Internal = 0,

    /// <summary>External events on Azure Service Bus for inter-application integration.</summary>
    External = 1,

    /// <summary>Publish to both RabbitMQ and Azure Service Bus.</summary>
    Both = 2
}
```

### 3. **MassTransitIntegrationEventPublisher**
Routes events based on destination. Every message is written to the outbox, so
every message is archived, whatever its destination:

```csharp
public sealed class MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<T>(T integrationEvent, EventDestination destination, CancellationToken ct)
        where T : class, IIntegrationEventMarker
        => destination switch
        {
            EventDestination.Internal => publishEndpoint.Publish(integrationEvent, ct),
            EventDestination.External => publishEndpoint.Publish(ExternalBusMessage.From(integrationEvent), ct),
            EventDestination.Both => Task.WhenAll(
                publishEndpoint.Publish(integrationEvent, ct),
                publishEndpoint.Publish(ExternalBusMessage.From(integrationEvent), ct)),
            _ => throw new ArgumentOutOfRangeException(nameof(destination))
        };
}
```

External messages are wrapped in an `ExternalBusMessage` envelope. The envelope
is delivered through RabbitMQ to a relay consumer of the application, which
publishes the original message on the external bus (the template's
`AzureServiceBusRelayConsumer` targets Azure Service Bus). `NotificationPublisher`
applies the same routing to notifications.

- Only `IIntegrationEventMarker` and `INotification` types are relayed, and they
  must round-trip through `System.Text.Json`.
- Delivery to the external bus is **at least once**: a retry after a failure can
  publish a message again, so external consumers must be idempotent.
- No other class may publish on a bus: the architecture tests enforce it.

### 4. **OutboxArchive**
Archives outbox messages after processing.

```csharp
public class OutboxArchive
{
    public long Id { get; set; }
    public string EventType { get; set; }
    public string Payload { get; set; }
    public string Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
```

### 5. **OutboxArchiveGuard**
Protects archive integrity.

```csharp
public class OutboxArchiveGuard
{
    public Task VerifyArchiveIntegrityAsync(CancellationToken ct);
}
```

### 6. **OutboxReplayService**
Replays messages in case of error.

```csharp
public class OutboxReplayService
{
    public Task ReplayFailedMessagesAsync(CancellationToken ct);
    public Task ReplayMessageAsync(long messageId, CancellationToken ct);
}
```

## 🚀 Configuration

### In Program.cs

```csharp
// Configure MassTransit
builder.Services.AddMassTransit(x =>
{
    // Register consumers
    x.AddConsumersFromNamespaceContaining<OrderCreatedEventHandler>();
    
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(configuration["RabbitMQ:Host"], "/", h =>
        {
            h.Username(configuration["RabbitMQ:Username"]);
            h.Password(configuration["RabbitMQ:Password"]);
        });
        
        // Configure endpoints
        cfg.ReceiveEndpoint("order-service", e =>
        {
            e.ConfigureConsumers(context);
            e.PrefetchCount = 10;
        });
    });
});

// Register outbox services
builder.Services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
builder.Services.AddScoped<OutboxArchive>();
builder.Services.AddScoped<OutboxArchiveGuard>();
builder.Services.AddScoped<OutboxReplayService>();
```

### appsettings.json

```json
{
  "RabbitMQ": {
    "Host": "localhost",
    "Port": 5672,
    "Username": "guest",
    "Password": "guest",
    "VirtualHost": "/"
  },
  "Outbox": {
    "Enabled": true,
    "RetentionDays": 30,
    "ReplayInterval": "00:05:00"
  }
}
```

## 💡 Usage Examples

### 1. Publish to Different Destinations

```csharp
public class OrderService
{
    private readonly IIntegrationEventPublisher _eventPublisher;
    
    public async Task CreateOrderAsync(CreateOrderDto dto, CancellationToken ct)
    {
        var order = new Order { /* ... */ };
        
        // Internal event - only RabbitMQ (intra-application)
        var internalEvent = new OrderCreatedInternalEvent 
        { 
            OrderId = order.Id, 
            /* ... */ 
        };
        await _eventPublisher.PublishAsync(internalEvent, EventDestination.Internal, ct);
        
        // External event - only Azure Service Bus (external integration)
        var externalEvent = new OrderCreatedIntegrationEvent 
        { 
            OrderId = order.Id, 
            /* ... */ 
        };
        await _eventPublisher.PublishAsync(externalEvent, EventDestination.External, ct);
        
        // Both - publish to both RabbitMQ and Azure Service Bus
        var broadcastEvent = new OrderBroadcastEvent 
        { 
            OrderId = order.Id, 
            /* ... */ 
        };
        await _eventPublisher.PublishAsync(broadcastEvent, EventDestination.Both, ct);
    }
}
```

### 2. Publish an Event

```csharp
public class OrderService
{
    private readonly IIntegrationEventPublisher _eventPublisher;
    private readonly IOrderRepository _orderRepository;
    
    public async Task CreateOrderAsync(CreateOrderDto dto, CancellationToken ct)
    {
        // Create the order
        var order = new Order
        {
            CustomerId = dto.CustomerId,
            Items = dto.Items,
            Total = dto.Items.Sum(i => i.Price * i.Quantity)
        };
        
        // Save to database
        await _orderRepository.AddAsync(order, ct);
        
        // Publish the event
        var @event = new OrderCreatedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            Total = order.Total,
            CreatedAt = DateTime.UtcNow
        };
        
        await _eventPublisher.PublishAsync(@event, ct);
    }
}
```

### 3. Consume an Event

```csharp
public class OrderCreatedEventHandler : IConsumer<OrderCreatedEvent>
{
    private readonly INotificationService _notificationService;
    private readonly ILogger<OrderCreatedEventHandler> _logger;
    
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var @event = context.Message;
        
        _logger.LogInformation("Processing OrderCreatedEvent for order {OrderId}", @event.OrderId);
        
        try
        {
            // Send notification to customer
            await _notificationService.SendOrderConfirmationAsync(
                @event.CustomerId,
                @event.OrderId,
                context.CancellationToken);
            
            // Optional: Publish a follow-up event
            await context.Publish(new OrderConfirmedEvent
            {
                OrderId = @event.OrderId,
                ConfirmedAt = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing OrderCreatedEvent");
            throw;
        }
    }
}
```

### 3. Outbox Pattern (Transactional)

```csharp
public class OrderWithOutboxService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IIntegrationEventPublisher _eventPublisher;
    
    public async Task CreateOrderAsync(CreateOrderDto dto, CancellationToken ct)
    {
        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
        
        try
        {
            // 1. Create the order
            var order = new Order { /* ... */ };
            _dbContext.Orders.Add(order);
            
            // 2. Add the event to outbox (same transaction)
            var @event = new OrderCreatedEvent { OrderId = order.Id, /* ... */ };
            _dbContext.OutboxMessages.Add(new OutboxMessage
            {
                EventType = @event.GetType().Name,
                Payload = JsonConvert.SerializeObject(@event),
                CreatedAt = DateTime.UtcNow
            });
            
            // 3. Validate the transaction
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            
            // 4. Publish the event (in background)
            await _eventPublisher.PublishAsync(@event, ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
```

### 4. Message Replay

```csharp
public class OutboxMaintenanceService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxMaintenanceService> _logger;
    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var replayService = scope.ServiceProvider.GetRequiredService<OutboxReplayService>();
                    
                    // Replay failed messages
                    await replayService.ReplayFailedMessagesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replaying messages");
            }
            
            // Wait 5 minutes before next attempt
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
```

### 5. Saga Pattern (Orchestration)

```csharp
public class OrderFulfillmentSagaState
{
    public Guid CorrelationId { get; set; }
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public OrderFulfillmentStatus Status { get; set; }
}

public class OrderFulfillmentSaga : 
    StateMachine<OrderFulfillmentSagaState>,
    IConsumer<OrderCreatedEvent>,
    IConsumer<OrderReservedEvent>,
    IConsumer<OrderShippedEvent>
{
    public State OrderCreated { get; set; }
    public State OrderReserved { get; set; }
    public State OrderShipped { get; set; }
    
    public OrderFulfillmentSaga()
    {
        InstanceState(x => x.Status);
        
        Event(() => OrderCreatedEvent, x => 
            x.CorrelateById(m => m.Message.OrderId));
        
        Initially(
            When(OrderCreatedEvent)
                .Then(x => x.Instance.OrderId = x.Data.OrderId)
                .TransitionTo(OrderCreated)
                .Publish(x => new ReserveOrderCommand { OrderId = x.Data.OrderId })
        );
        
        During(OrderCreated,
            When(OrderReservedEvent)
                .TransitionTo(OrderReserved)
                .Publish(x => new ShipOrderCommand { OrderId = x.Instance.OrderId })
        );
        
        During(OrderReserved,
            When(OrderShippedEvent)
                .TransitionTo(OrderShipped)
                .Finalize()
        );
    }
}
```

## 📊 Telemetry

### Message Flow Tracing

```mermaid
sequenceDiagram
    Producer->>Outbox: 1. Store Event
    Outbox->>MassTransit: 2. Send Event
    MassTransit->>RabbitMQ: 3. Publish
    RabbitMQ->>Consumer: 4. Deliver
    Consumer->>Handler: 5. Handle Event
    Handler->>Archive: 6. Archive Message
```

### Logs

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Event published",
  "properties": {
    "eventType": "OrderCreatedEvent",
    "orderId": "order-123",
    "customerId": "customer-456",
    "duration_ms": 125,
    "traceId": "0af7651916cd43dd8448eb211c80319c"
  }
}
```

## 🎯 Resilience Strategies

### 1. Circuit Breaker

```csharp
var circuitBreakerPolicy = Policy
    .Handle<BrokerUnreachableException>()
    .CircuitBreakerAsync(
        handledEventsAllowedBeforeBreaking: 3,
        durationOfBreak: TimeSpan.FromSeconds(30));

services.AddPolicyRegistry(new Dictionary<string, IAsyncPolicy>
{
    { "RabbitMQ", circuitBreakerPolicy }
});
```

### 2. Retry Policy

```csharp
var retryPolicy = Policy
    .Handle<Exception>()
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: attempt => 
            TimeSpan.FromSeconds(Math.Pow(2, attempt)));
```

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ No DB-Outbox transaction | ✅ Use Outbox Pattern |
| ❌ Message loss | ✅ Implement message replay |
| ❌ Duplicate processing | ✅ Implement idempotence |
| ❌ No tracing | ✅ Use CorrelationId in all events |

## 🧪 Tests

```bash
# Messaging tests
dotnet test --filter "MessagingTests"

# Saga tests
dotnet test --filter "SagaTests"
```

## 🔗 Associated Resources

- [MassTransitIntegrationEventPublisher.cs](../Messaging/MassTransitIntegrationEventPublisher.cs)
- [OutboxArchive.cs](../Messaging/OutboxArchive.cs)
- [OutboxReplayService.cs](../Messaging/OutboxReplayService.cs)

## 📚 References

- [MassTransit Documentation](https://masstransit.io/)
- [RabbitMQ Documentation](https://www.rabbitmq.com/documentation.html)
- [Event Sourcing & CQRS](https://martinfowler.com/bliki/CQRS.html)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
