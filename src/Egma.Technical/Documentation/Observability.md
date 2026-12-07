# 📊 Observability & Logging

## 📌 Overview

The Observability module provides complete integration with OpenTelemetry, Serilog, and Elasticsearch. This includes distributed tracing, structured logging, and metrics.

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

## 🔑 Key Components

### 1. **WebApplicationLogging**
Serilog logging configuration.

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
OpenTelemetry configuration.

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
Enriches logs with request context.

```csharp
public class LogEnricherMiddleware
{
    // Adds correlation ID, user ID, path, etc.
}
```

## 🚀 Configuration

### In Program.cs

```csharp
// Add logging
builder.AddWebApplicationLogging(builder.Configuration);

// Add observability
builder.AddWebApplicationObservability(builder.Configuration);

var app = builder.Build();

// Configure middleware
app.UseWebApplicationLogging();
app.UseWebApplicationObservability();

// Enrichment middleware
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

## 💡 Usage Examples

### 1. Structured Logging

```csharp
public class UserService
{
    private readonly ILogger<UserService> _logger;
    
    public async Task<User> GetUserAsync(string userId, CancellationToken ct)
    {
        // Log at startup
        _logger.LogInformation("Retrieving user {UserId}", userId);
        
        try
        {
            var user = await _repository.GetAsync(userId, ct);
            
            if (user == null)
            {
                // Log warning
                _logger.LogWarning("User {UserId} not found", userId);
                return null;
            }
            
            _logger.LogDebug("User {UserId} found with {PropertyCount} properties", 
                userId, 
                typeof(User).GetProperties().Length);
            
            return user;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Operation canceled for user {UserId}", userId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving user {UserId}", userId);
            throw;
        }
    }
}
```

### 2. Distributed Tracing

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
            // Add tags for tracing
            activity?.SetTag("order.customerId", dto.CustomerId);
            activity?.SetTag("order.total", dto.Total);
            
            _logger.LogInformation("Creating order for {CustomerId}", dto.CustomerId);
            
            var order = new Order { /* ... */ };
            
            // Sub-operation
            using var saveActivity = _activitySource.StartActivity("SaveOrder");
            await _repository.SaveAsync(order, ct);
            
            activity?.SetTag("order.id", order.Id);
            
            return order;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogError(ex, "Error creating order");
            throw;
        }
    }
}
```

### 3. Custom Metrics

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
            description: "Total number of orders created");
        
        _orderTotalHistogram = meter.CreateHistogram<double>(
            "orders.total.histogram",
            unit: "$",
            description: "Distribution of order amounts");
        
        _activeOrdersCounter = meter.CreateUpDownCounter<int>(
            "orders.active.count",
            description: "Number of active orders");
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

### 4. Structured Logs with Context

```csharp
public class OrderProcessingService
{
    private readonly ILogger<OrderProcessingService> _logger;
    
    public async Task ProcessOrderAsync(string orderId, CancellationToken ct)
    {
        // Enrich log context
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            { "OrderId", orderId },
            { "ProcessedAt", DateTime.UtcNow },
            { "OperationId", Guid.NewGuid() }
        }))
        {
            // These properties will be included in all logs from this scope
            _logger.LogInformation("Processing started");
            
            try
            {
                await _repository.UpdateAsync(orderId, ct);
                
                _logger.LogInformation("Processing completed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing");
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
                    "Slow query detected: {QueryName} in {Duration}ms",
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
            
            _logger.LogError(ex, "Error running query {QueryName} after {Duration}ms",
                queryName,
                sw.ElapsedMilliseconds);
            
            throw;
        }
    }
}
```

## 📊 Logging Levels

| Level | Usage | Example |
|---|---|---|
| **Fatal** | Critical error | No database |
| **Error** | Error | Validation failed |
| **Warning** | Warning | Cache miss, retry |
| **Information** | Normal event | User created |
| **Debug** | Diagnostic | Variable values |
| **Verbose** | Very detailed | Each step |

## 🎯 Logging Strategies

### Not Too Much, Not Too Little

```csharp
// ❌ Too many logs
_logger.LogDebug("Method entry");
_logger.LogDebug($"user = {user}");
_logger.LogDebug($"result = {result}");
_logger.LogDebug("Method exit");

// ✅ Relevant logs
_logger.LogInformation("User {UserId} created", user.Id);
_logger.LogWarning("Validation failed for {UserId}: {Reason}", user.Id, reason);
```

### Context-Aware Logging

```csharp
// Use scopes to enrich context
using (_logger.BeginScope(new[] { 
    new KeyValuePair<string, object>("RequestId", httpContext.TraceIdentifier),
    new KeyValuePair<string, object>("UserId", currentUser.Id)
}))
{
    // Logs from this scope will include RequestId and UserId
}
```

## 📈 Kibana Queries

Some useful queries for Kibana/Elasticsearch:

```json
// Errors from last 24h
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

// Slow queries
{
  "query": {
    "range": {
      "duration_ms": { "gte": 500 }
    }
  }
}

// Logs of a specific user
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
        It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Creating order")),
        It.IsAny<Exception>(),
        It.IsAny<Func<It.IsAnyType, Exception, string>>()),
        Times.Once);
}
```

## 🔗 Associated Resources

- [WebApplicationLogging.cs](../Logging/WebApplicationLogging.cs)
- [WebApplicationObservability.cs](../Observability/WebApplicationObservability.cs)
- [LogEnricherMiddleware.cs](../Middlewares/LogEnricherMiddleware.cs)

## 📚 References

- [Serilog Documentation](https://serilog.net/)
- [OpenTelemetry Documentation](https://opentelemetry.io/)
- [Jaeger Tracing](https://www.jaegertracing.io/)
- [Elasticsearch Documentation](https://www.elastic.co/guide/index.html)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
