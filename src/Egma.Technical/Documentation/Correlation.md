# 🔗 Correlation & Tracing

## 📌 Vue d'ensemble

Le module Correlation fournit une traçabilité complète des requêtes à travers les systèmes distribués. Chaque requête se voit attribuer un Correlation ID unique qui est propagé à travers tous les services, bases de données et files de messages.

## 🏗️ Architecture

```mermaid
graph TB
    Request1["Requête Client 1"]
    Request2["Requête Client 2"]
    
    API["API Gateway"]
    
    Service1["Service 1"]
    Service2["Service 2"]
    Service3["Service 3"]
    
    DB1["Database 1"]
    DB2["Database 2"]
    
    Queue["Message Queue"]
    Consumer["Consumer"]
    
    Request1 -->|Correlation-ID: UUID-1| API
    Request2 -->|Correlation-ID: UUID-2| API
    
    API -->|UUID-1| Service1
    API -->|UUID-2| Service2
    
    Service1 -->|UUID-1| Service3
    Service1 -->|UUID-1| DB1
    Service2 -->|UUID-2| DB2
    
    Service1 -->|UUID-1| Queue
    Queue -->|UUID-1| Consumer
    Consumer -->|UUID-1| DB1
    
    style API fill:#4A90E2
    style Service1 fill:#7ED321
    style Service2 fill:#7ED321
    style Service3 fill:#7ED321
    style Queue fill:#F5A623
```

## 🔑 Composants Clés

### 1. **CorrelationContext**
Contient les informations de correlation.

```csharp
public class CorrelationContext
{
    public string TraceId { get; set; }
    public string ParentId { get; set; }
    public string UserId { get; set; }
    public string TenantId { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

### 2. **CorrelationJobFilter**
Filtre Hangfire pour propager la corrélation dans les background jobs.

```csharp
public class CorrelationJobFilter : IClientFilter, IServerFilter
{
    // Capture et restaure le contexte de correlation
}
```

### 3. **CorrelationMessageFilters**
Filtres MassTransit pour la messagerie.

```csharp
public class CorrelationMessageFilters : IConsumeFilter, IPublishFilter
{
    // Propage la corrélation dans les messages
}
```

## 🚀 Configuration

### Dans Program.cs

```csharp
// Enregistrer la correlation
builder.Services.AddScoped<CorrelationContext>();
builder.Services.AddScoped<CorrelationJobFilter>();

// Configurer MassTransit avec les filtres
builder.Services.AddMassTransit(x =>
{
    x.AddConsumers(typeof(Program).Assembly);
    
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.UsePublishFilter(typeof(CorrelationMessageFilters), context);
        cfg.UseConsumeFilter(typeof(CorrelationMessageFilters), context);
        
        cfg.Host("localhost");
        cfg.ConfigureEndpoints(context);
    });
});

// Configurer Hangfire avec les filtres
builder.Services.AddHangfireServer(options =>
{
    options.ServerName = $"server-{Environment.MachineName}";
});
```

## 💡 Exemples d'Utilisation

### 1. Accéder au Correlation Context

```csharp
public class UserService
{
    private readonly CorrelationContext _correlationContext;
    private readonly ILogger<UserService> _logger;
    
    public async Task<User> GetUserAsync(string userId, CancellationToken ct)
    {
        // Accéder au TraceId
        var traceId = _correlationContext.TraceId;
        
        _logger.LogInformation(
            "Récupération utilisateur {UserId} [TraceId: {TraceId}]",
            userId,
            traceId);
        
        var user = await _repository.GetAsync(userId, ct);
        
        _logger.LogInformation(
            "Utilisateur {UserId} trouvé [TraceId: {TraceId}]",
            userId,
            traceId);
        
        return user;
    }
}
```

### 2. Propager dans les Appels HTTP

```csharp
public class ExternalApiClient
{
    private readonly HttpClient _httpClient;
    private readonly CorrelationContext _correlationContext;
    
    public async Task<ExternalData> GetDataAsync(string id, CancellationToken ct)
    {
        // Ajouter les headers de correlation
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/data/{id}");
        request.Headers.Add("X-Correlation-ID", _correlationContext.TraceId);
        request.Headers.Add("X-User-ID", _correlationContext.UserId);
        request.Headers.Add("X-Tenant-ID", _correlationContext.TenantId);
        
        var response = await _httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadAsAsync<ExternalData>(cancellationToken: ct);
    }
}
```

### 3. Propager dans les Background Jobs

```csharp
public class OrderProcessingService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly CorrelationContext _correlationContext;
    
    public void EnqueueOrderProcessing(string orderId)
    {
        // Passer le TraceId au job
        _backgroundJobClient.Enqueue<OrderProcessingJob>(x =>
            x.ProcessAsync(orderId, _correlationContext.TraceId, CancellationToken.None));
    }
}

public class OrderProcessingJob
{
    private readonly ILogger<OrderProcessingJob> _logger;
    
    public async Task ProcessAsync(string orderId, string traceId, CancellationToken ct)
    {
        // Restaurer le contexte avec le TraceId reçu
        _logger.LogInformation(
            "Traitement de la commande {OrderId} [TraceId: {TraceId}]",
            orderId,
            traceId);
        
        // Traitement
    }
}
```

### 4. Propager dans la Messagerie

```csharp
public class OrderCreatedEventPublisher
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly CorrelationContext _correlationContext;
    
    public async Task PublishOrderCreatedAsync(Order order, CancellationToken ct)
    {
        var @event = new OrderCreatedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            Total = order.Total,
            // Inclure le TraceId dans l'événement
            TraceId = _correlationContext.TraceId,
            UserId = _correlationContext.UserId
        };
        
        await _publishEndpoint.Publish(@event, ct);
    }
}

public class OrderCreatedEventHandler : IConsumer<OrderCreatedEvent>
{
    private readonly ILogger<OrderCreatedEventHandler> _logger;
    private readonly CorrelationContext _correlationContext;
    
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        // Le TraceId est restauré automatiquement par le filtre
        _logger.LogInformation(
            "Événement reçu: Commande {OrderId} créée [TraceId: {TraceId}]",
            context.Message.OrderId,
            _correlationContext.TraceId);
        
        // Traitement
    }
}
```

### 5. Tracing dans Elasticsearch

```csharp
public class CorrelationLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationLoggingMiddleware> _logger;
    
    public async Task InvokeAsync(HttpContext context, CorrelationContext correlationContext)
    {
        // Générer un TraceId unique si absent
        var traceId = context.Request.Headers.TryGetValue("X-Correlation-ID", out var value)
            ? value.ToString()
            : Activity.Current?.Id ?? context.TraceIdentifier;
        
        correlationContext.TraceId = traceId;
        correlationContext.UserId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Anonymous";
        correlationContext.CreatedAt = DateTime.UtcNow;
        
        // Enrichir les logs avec le TraceId
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            { "TraceId", traceId },
            { "UserId", correlationContext.UserId },
            { "Path", context.Request.Path },
            { "Method", context.Request.Method }
        }))
        {
            _logger.LogInformation("Requête reçue");
            
            try
            {
                await _next(context);
            }
            finally
            {
                _logger.LogInformation(
                    "Réponse: {StatusCode} en {ElapsedMs}ms",
                    context.Response.StatusCode,
                    context.Items.TryGetValue("ElapsedMs", out var elapsed) ? elapsed : 0);
            }
        }
    }
}
```

## 📊 Jaeger Visualization

Avec le TraceId, vous pouvez visualiser la trace complète dans Jaeger:

```
OrderCreatedEvent (UUID-1)
├── API: POST /orders (100ms)
├── Service 1: Validate Order (50ms)
│   └── Database: INSERT Order (25ms)
├── Service 2: Send Notification (30ms)
│   └── External API: SendEmail (20ms)
└── Message Queue: Publish Event (5ms)
    └── Consumer: Process Event (40ms)
        └── Database: UPDATE Inventory (20ms)
```

## 🎯 Header de Correlation Standard

| Header | Description |
|---|---|
| `X-Correlation-ID` | ID unique de la requête |
| `X-Request-ID` | ID de la requête HTTP |
| `X-User-ID` | ID de l'utilisateur |
| `X-Tenant-ID` | ID du tenant (multi-tenancy) |
| `X-Trace-Parent` | Parent span pour W3C Trace Context |

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ TraceId non propagé | ✅ Utiliser les filtres pour chaque point d'intégration |
| ❌ Plusieurs TraceIds | ✅ Utiliser le même TraceId du début à la fin |
| ❌ Pas de mapping logs/traces | ✅ Inclure le TraceId dans tous les logs |
| ❌ Performance dégradée | ✅ Ne pas passer d'objets volumineux, juste les IDs |

## 🧪 Tests

```csharp
[Fact]
public async Task Consume_PropagatesCorrelationId()
{
    // Arrange
    var traceId = Guid.NewGuid().ToString();
    var context = new Mock<ConsumeContext<OrderCreatedEvent>>();
    context.Setup(x => x.Message).Returns(new OrderCreatedEvent { TraceId = traceId });
    
    var handler = new OrderCreatedEventHandler(loggerMock.Object);
    
    // Act
    await handler.Consume(context.Object);
    
    // Assert
    // Vérifier que le TraceId est utilisé dans les logs
}
```

## 🔗 Ressources Associées

- [CorrelationContext.cs](../Correlation/CorrelationContext.cs)
- [CorrelationJobFilter.cs](../Correlation/CorrelationJobFilter.cs)
- [CorrelationMessageFilters.cs](../Correlation/CorrelationMessageFilters.cs)
- [Observability.md](./Observability.md)

## 📚 Références

- [W3C Trace Context](https://www.w3.org/TR/trace-context/)
- [OpenTelemetry Correlation](https://opentelemetry.io/docs/concepts/signals/traces/)
- [Distributed Tracing Best Practices](https://www.aspnetcore.info/distributed-tracing)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
