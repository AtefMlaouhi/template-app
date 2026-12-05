# 📨 Messaging & Events

## 📌 Vue d'ensemble

Le module Messaging fournit une solution complète de messagerie distribuée avec MassTransit, outbox pattern, et archivage. Cela garantit la livraison fiable des messages et la traçabilité complète.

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
    RabbitMQ["RabbitMQ"]
    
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
    RabbitMQ --> Consumer
    Consumer --> Handler
    
    style Producer fill:#4A90E2
    style MassTransit fill:#7ED321
    style RabbitMQ fill:#F5A623
    style Consumer fill:#50E3C2
```

## 🔑 Composants Clés

### 1. **MassTransitIntegrationEventPublisher**
Publie les événements d'intégration via MassTransit.

```csharp
public interface IIntegrationEventPublisher
{
    Task PublishAsync<T>(T integrationEvent, CancellationToken ct) where T : IntegrationEvent;
    Task PublishAsync<T>(IEnumerable<T> integrationEvents, CancellationToken ct) where T : IntegrationEvent;
}
```

### 2. **OutboxArchive**
Archive les messages du outbox après traitement.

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

### 3. **OutboxArchiveGuard**
Protège l'intégrité des archives.

```csharp
public class OutboxArchiveGuard
{
    public Task VerifyArchiveIntegrityAsync(CancellationToken ct);
}
```

### 4. **OutboxReplayService**
Rejeu des messages en cas d'erreur.

```csharp
public class OutboxReplayService
{
    public Task ReplayFailedMessagesAsync(CancellationToken ct);
    public Task ReplayMessageAsync(long messageId, CancellationToken ct);
}
```

## 🚀 Configuration

### Dans Program.cs

```csharp
// Configurer MassTransit
builder.Services.AddMassTransit(x =>
{
    // Enregistrer les consumers
    x.AddConsumersFromNamespaceContaining<OrderCreatedEventHandler>();
    
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(configuration["RabbitMQ:Host"], "/", h =>
        {
            h.Username(configuration["RabbitMQ:Username"]);
            h.Password(configuration["RabbitMQ:Password"]);
        });
        
        // Configurer les endpoints
        cfg.ReceiveEndpoint("order-service", e =>
        {
            e.ConfigureConsumers(context);
            e.PrefetchCount = 10;
        });
    });
});

// Enregistrer les services d'outbox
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

## 💡 Exemples d'Utilisation

### 1. Publier un Événement

```csharp
public class OrderService
{
    private readonly IIntegrationEventPublisher _eventPublisher;
    private readonly IOrderRepository _orderRepository;
    
    public async Task CreateOrderAsync(CreateOrderDto dto, CancellationToken ct)
    {
        // Créer la commande
        var order = new Order
        {
            CustomerId = dto.CustomerId,
            Items = dto.Items,
            Total = dto.Items.Sum(i => i.Price * i.Quantity)
        };
        
        // Sauvegarder en base de données
        await _orderRepository.AddAsync(order, ct);
        
        // Publier l'événement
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

### 2. Consommer un Événement

```csharp
public class OrderCreatedEventHandler : IConsumer<OrderCreatedEvent>
{
    private readonly INotificationService _notificationService;
    private readonly ILogger<OrderCreatedEventHandler> _logger;
    
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var @event = context.Message;
        
        _logger.LogInformation("Traitement de OrderCreatedEvent pour la commande {OrderId}", @event.OrderId);
        
        try
        {
            // Envoyer une notification au client
            await _notificationService.SendOrderConfirmationAsync(
                @event.CustomerId,
                @event.OrderId,
                context.CancellationToken);
            
            // Optionnel: Publier un événement de suivi
            await context.Publish(new OrderConfirmedEvent
            {
                OrderId = @event.OrderId,
                ConfirmedAt = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors du traitement de OrderCreatedEvent");
            throw;
        }
    }
}
```

### 3. Outbox Pattern (Transactionnel)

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
            // 1. Créer la commande
            var order = new Order { /* ... */ };
            _dbContext.Orders.Add(order);
            
            // 2. Ajouter l'événement au outbox (même transaction)
            var @event = new OrderCreatedEvent { OrderId = order.Id, /* ... */ };
            _dbContext.OutboxMessages.Add(new OutboxMessage
            {
                EventType = @event.GetType().Name,
                Payload = JsonConvert.SerializeObject(@event),
                CreatedAt = DateTime.UtcNow
            });
            
            // 3. Valider la transaction
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            
            // 4. Publier l'événement (en arrière-plan)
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

### 4. Replay de Messages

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
                    
                    // Rejuer les messages échoués
                    await replayService.ReplayFailedMessagesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du replay des messages");
            }
            
            // Attendre 5 minutes avant la prochaine tentative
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

## 🎯 Stratégies de Résilience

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

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ Pas de transaction DB-Outbox | ✅ Utiliser le Outbox Pattern |
| ❌ Perte de messages | ✅ Implémenter le replay des messages |
| ❌ Dupliquation des traitements | ✅ Implémenter l'idempotence |
| ❌ Pas de tracing | ✅ Utiliser CorrelationId dans tous les événements |

## 🧪 Tests

```bash
# Tests de messaging
dotnet test --filter "MessagingTests"

# Tests Saga
dotnet test --filter "SagaTests"
```

## 🔗 Ressources Associées

- [MassTransitIntegrationEventPublisher.cs](../Messaging/MassTransitIntegrationEventPublisher.cs)
- [OutboxArchive.cs](../Messaging/OutboxArchive.cs)
- [OutboxReplayService.cs](../Messaging/OutboxReplayService.cs)

## 📚 Références

- [MassTransit Documentation](https://masstransit.io/)
- [RabbitMQ Documentation](https://www.rabbitmq.com/documentation.html)
- [Event Sourcing & CQRS](https://martinfowler.com/bliki/CQRS.html)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
