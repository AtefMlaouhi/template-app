# 📊 Observability & Logging

## 📌 Vue d'ensemble

Le module Observability fournit une intégration complète avec OpenTelemetry, Serilog et Elasticsearch. Cela inclut le tracing distribué, le logging structuré, et les métriques.

## 🏗️ Architecture

```mermaid
graph TB
    Request["HTTP Request"]
    
    Logging["Serilog Logger"]
    Tracing["OpenTelemetry Tracing"]
    Metrics["Prometheus Metrics"]
    
    Elasticsearch["Elasticsearch"]
    Jaeger["Jaeger Tracing"]
    Prometheus["Prometheus"]
    
    Grafana["Grafana Dashboard"]
    
    Request --> Logging
    Request --> Tracing
    Request --> Metrics
    
    Logging --> Elasticsearch
    Tracing --> Jaeger
    Metrics --> Prometheus
    
    Elasticsearch --> Grafana
    Jaeger --> Grafana
    Prometheus --> Grafana
    
    style Request fill:#4A90E2
    style Logging fill:#7ED321
    style Tracing fill:#F5A623
    style Metrics fill:#50E3C2
    style Grafana fill:#BD10E0
```

## 🔑 Composants Clés

### 1. **WebApplicationLogging**
Configuration du logging Serilog.

```csharp
public static class WebApplicationLogging
{
    public static WebApplicationBuilder AddWebApplicationLogging(
        this WebApplicationBuilder builder,
        IConfiguration configuration);
        
    public static WebApplication UseWebApplicationLogging(
        this WebApplication app);
}
```

### 2. **WebApplicationObservability**
Configuration OpenTelemetry.

```csharp
public static class WebApplicationObservability
{
    public static WebApplicationBuilder AddWebApplicationObservability(
        this WebApplicationBuilder builder,
        IConfiguration configuration);
        
    public static WebApplication UseWebApplicationObservability(
        this WebApplication app);
}
```

### 3. **LogEnricherMiddleware**
Enrichit les logs avec le contexte de requête.

```csharp
public class LogEnricherMiddleware
{
    // Ajoute la correlation ID, user ID, path, etc.
}
```

## 🚀 Configuration

### Dans Program.cs

```csharp
// Ajouter le logging
builder.AddWebApplicationLogging(builder.Configuration);

// Ajouter l'observabilité
builder.AddWebApplicationObservability(builder.Configuration);

var app = builder.Build();

// Configurer le middleware
app.UseWebApplicationLogging();
app.UseWebApplicationObservability();

// Middleware d'enrichissement
app.UseLogEnricherMiddleware();

app.Run();
```

### appsettings.json

```json
{
  "Serilog": {
    "MinimumLevel": "Information",
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "theme": "Ansi"
        }
      },
      {
        "Name": "Elasticsearch",
        "Args": {
          "nodeUris": "http://localhost:9200",
          "indexFormat": "logs-{0:yyyy.MM.dd}",
          "autoRegisterTemplate": true
        }
      }
    ],
    "Enrich": ["FromLogContext", "WithMachineName", "WithThreadId"],
    "Properties": {
      "Application": "MyApp",
      "Environment": "Development"
    }
  },
  "OpenTelemetry": {
    "Enabled": true,
    "ServiceName": "myapp-api",
    "Jaeger": {
      "Endpoint": "http://localhost:14268/api/traces",
      "MaxPacketSize": 4096
    },
    "Prometheus": {
      "Enabled": true,
      "Port": 9090
    }
  }
}
```

## 💡 Exemples d'Utilisation

### 1. Logging Structuré

```csharp
public class UserService
{
    private readonly ILogger<UserService> _logger;
    
    public async Task<User> GetUserAsync(string userId, CancellationToken ct)
    {
        // Log au démarrage
        _logger.LogInformation("Récupération de l'utilisateur {UserId}", userId);
        
        try
        {
            var user = await _repository.GetAsync(userId, ct);
            
            if (user == null)
            {
                // Log d'avertissement
                _logger.LogWarning("Utilisateur {UserId} non trouvé", userId);
                return null;
            }
            
            _logger.LogDebug("Utilisateur {UserId} trouvé avec {PropertyCount} propriétés", 
                userId, 
                typeof(User).GetProperties().Length);
            
            return user;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Opération annulée pour l'utilisateur {UserId}", userId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors de la récupération de l'utilisateur {UserId}", userId);
            throw;
        }
    }
}
```

### 2. Tracing Distribué

```csharp
public class OrderService
{
    private readonly ILogger<OrderService> _logger;
    private readonly ActivitySource _activitySource;
    
    public async Task<Order> CreateOrderAsync(CreateOrderDto dto, CancellationToken ct)
    {
        using var activity = _activitySource.StartActivity("CreateOrder");
        
        try
        {
            // Ajouter des tags pour le tracing
            activity?.SetTag("order.customerId", dto.CustomerId);
            activity?.SetTag("order.total", dto.Total);
            
            _logger.LogInformation("Création de commande pour {CustomerId}", dto.CustomerId);
            
            var order = new Order { /* ... */ };
            
            // Sous-opération
            using var saveActivity = _activitySource.StartActivity("SaveOrder");
            await _repository.SaveAsync(order, ct);
            
            activity?.SetTag("order.id", order.Id);
            
            return order;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogError(ex, "Erreur lors de la création de la commande");
            throw;
        }
    }
}
```

### 3. Métriques Personnalisées

```csharp
public class OrderMetricsService
{
    private readonly Counter<int> _orderCreatedCounter;
    private readonly Histogram<double> _orderTotalHistogram;
    private readonly UpDownCounter<int> _activeOrdersCounter;
    
    public OrderMetricsService(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create("MyApp.Orders");
        
        _orderCreatedCounter = meter.CreateCounter<int>(
            "orders.created.total",
            description: "Nombre total de commandes créées");
        
        _orderTotalHistogram = meter.CreateHistogram<double>(
            "orders.total.histogram",
            unit: "$",
            description: "Distribution des montants de commandes");
        
        _activeOrdersCounter = meter.CreateUpDownCounter<int>(
            "orders.active.count",
            description: "Nombre de commandes actives");
    }
    
    public void RecordOrderCreated(Order order)
    {
        _orderCreatedCounter.Add(1, new KeyValuePair<string, object?>("category", order.Category));
        _orderTotalHistogram.Record(order.Total);
        _activeOrdersCounter.Add(1);
    }
    
    public void RecordOrderCompleted()
    {
        _activeOrdersCounter.Add(-1);
    }
}
```

### 4. Logs Structurés avec Contexte

```csharp
public class OrderProcessingService
{
    private readonly ILogger<OrderProcessingService> _logger;
    
    public async Task ProcessOrderAsync(string orderId, CancellationToken ct)
    {
        // Enrichir le contexte de log
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            { "OrderId", orderId },
            { "ProcessedAt", DateTime.UtcNow },
            { "OperationId", Guid.NewGuid() }
        }))
        {
            // Ces propriétés seront incluses dans tous les logs de ce scope
            _logger.LogInformation("Début du traitement");
            
            try
            {
                await _repository.UpdateAsync(orderId, ct);
                
                _logger.LogInformation("Traitement complété avec succès");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du traitement");
                throw;
            }
        }
    }
}
```

### 5. Performance Monitoring

```csharp
public class DatabaseQueryMonitor
{
    private readonly ILogger<DatabaseQueryMonitor> _logger;
    private readonly ActivitySource _activitySource;
    
    public async Task<T> MonitoredQueryAsync<T>(
        Func<CancellationToken, Task<T>> queryFunc,
        string queryName,
        CancellationToken ct)
    {
        using var activity = _activitySource.StartActivity($"Query: {queryName}");
        
        var sw = Stopwatch.StartNew();
        
        try
        {
            var result = await queryFunc(ct);
            
            sw.Stop();
            
            if (sw.ElapsedMilliseconds > 500)
            {
                _logger.LogWarning(
                    "Requête lente détectée: {QueryName} en {Duration}ms",
                    queryName,
                    sw.ElapsedMilliseconds);
                
                activity?.SetStatus(ActivityStatusCode.Ok);
                activity?.SetTag("db.slow_query", true);
            }
            
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            
            _logger.LogError(ex, "Erreur lors de la requête {QueryName} après {Duration}ms",
                queryName,
                sw.ElapsedMilliseconds);
            
            throw;
        }
    }
}
```

## 📊 Niveaux de Logging

| Niveau | Utilisation | Exemple |
|---|---|---|
| **Fatal** | Erreur critique | Pas de base de données |
| **Error** | Erreur | Validation échouée |
| **Warning** | Avertissement | Cache miss, retry |
| **Information** | Événement normal | Utilisateur créé |
| **Debug** | Diagnostic | Valeurs des variables |
| **Verbose** | Très détaillé | Chaque étape |

## 🎯 Stratégies de Logging

### Pas Trop, Pas Trop Peu

```csharp
// ❌ Trop de logs
_logger.LogDebug("Entrée de la méthode");
_logger.LogDebug($"user = {user}");
_logger.LogDebug($"result = {result}");
_logger.LogDebug("Sortie de la méthode");

// ✅ Logs pertinents
_logger.LogInformation("Utilisateur {UserId} créé", user.Id);
_logger.LogWarning("Validation échouée pour {UserId}: {Reason}", user.Id, reason);
```

### Context-Aware Logging

```csharp
// Utiliser des scopes pour enrichir le contexte
using (_logger.BeginScope(new[] { 
    new KeyValuePair<string, object>("RequestId", httpContext.TraceIdentifier),
    new KeyValuePair<string, object>("UserId", currentUser.Id)
}))
{
    // Les logs de ce scope incluront RequestId et UserId
}
```

## 📈 Kibana Queries

Quelques requêtes utiles pour Kibana/Elasticsearch:

```json
// Erreurs des dernières 24h
{
  "query": {
    "bool": {
      "must": [
        { "range": { "timestamp": { "gte": "now-24h" } } },
        { "term": { "level": "Error" } }
      ]
    }
  }
}

// Requêtes lentes
{
  "query": {
    "range": {
      "duration_ms": { "gte": 500 }
    }
  }
}

// Logs d'un utilisateur spécifique
{
  "query": {
    "term": { "userId.keyword": "user-123" }
  }
}
```

## 🧪 Tests

```csharp
[Fact]
public async Task CreateOrder_LogsCorrectly()
{
    // Arrange
    var loggerMock = new Mock<ILogger<OrderService>>();
    var service = new OrderService(loggerMock.Object);
    
    // Act
    await service.CreateOrderAsync(new CreateOrderDto { /* ... */ }, CancellationToken.None);
    
    // Assert
    loggerMock.Verify(x => x.Log(
        LogLevel.Information,
        It.IsAny<EventId>(),
        It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Création de commande")),
        It.IsAny<Exception>(),
        It.IsAny<Func<It.IsAnyType, Exception, string>>()),
        Times.Once);
}
```

## 🔗 Ressources Associées

- [WebApplicationLogging.cs](../Logging/WebApplicationLogging.cs)
- [WebApplicationObservability.cs](../Observability/WebApplicationObservability.cs)
- [LogEnricherMiddleware.cs](../Middlewares/LogEnricherMiddleware.cs)

## 📚 Références

- [Serilog Documentation](https://serilog.net/)
- [OpenTelemetry Documentation](https://opentelemetry.io/)
- [Jaeger Tracing](https://www.jaegertracing.io/)
- [Elasticsearch Documentation](https://www.elastic.co/guide/index.html)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
