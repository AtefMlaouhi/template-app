# 🔗 Correlation & Tracing

## 📌 Overview

The Correlation module provides complete request traceability across distributed systems. Each request is assigned a unique Correlation ID that is propagated across all services, databases, and message queues.

## 🏗️ Architecture

```mermaid
graph TB
    Request1["Client Request 1"]
    Request2["Client Request 2"]
    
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

## 🔑 Key Components

### 1. **CorrelationContext**
Contains correlation information.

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
Hangfire filter to propagate correlation in background jobs.

```csharp
public class CorrelationJobFilter : IClientFilter, IServerFilter
{
    // Captures and restores the correlation context
}
```

### 3. **CorrelationMessageFilters**
MassTransit filters for messaging.

```csharp
public class CorrelationMessageFilters : IConsumeFilter, IPublishFilter
{
    // Propagates correlation in messages
}
```

## 🚀 Configuration

### In Program.cs

```csharp
// Register correlation
builder.Services.AddScoped<CorrelationContext>();
builder.Services.AddScoped<CorrelationJobFilter>();

// Configure MassTransit with filters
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

// Configure Hangfire with filters
builder.Services.AddHangfireServer(options =>
{
    options.ServerName = $"server-{Environment.MachineName}";
});
```

## 💡 Usage Examples

### 1. Access Correlation Context

```csharp
public class UserService
{
    private readonly CorrelationContext _correlationContext;
    private readonly ILogger<UserService> _logger;
    
    public async Task<User> GetUserAsync(string userId, CancellationToken ct)
    {
        // Access TraceId
        var traceId = _correlationContext.TraceId;
        
        _logger.LogInformation(
            "Retrieving user {UserId} [TraceId: {TraceId}]",
            userId,
            traceId);
        
        var user = await _repository.GetAsync(userId, ct);
        
        _logger.LogInformation(
            "User {UserId} found [TraceId: {TraceId}]",
            userId,
            traceId);
        
        return user;
    }
}
```

### 2. Propagate in HTTP Calls

```csharp
public class ExternalApiClient
{
    private readonly HttpClient _httpClient;
    private readonly CorrelationContext _correlationContext;
    
    public async Task<ExternalData> GetDataAsync(string id, CancellationToken ct)
    {
        // Add correlation headers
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

### 3. Propagate in Background Jobs

```csharp
public class OrderProcessingService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly CorrelationContext _correlationContext;
    
    public void EnqueueOrderProcessing(string orderId)
    {
        // Pass TraceId to job
        _backgroundJobClient.Enqueue<OrderProcessingJob>(x =>
            x.ProcessAsync(orderId, _correlationContext.TraceId, CancellationToken.None));
    }
}

public class OrderProcessingJob
{
    private readonly ILogger<OrderProcessingJob> _logger;
    
    public async Task ProcessAsync(string orderId, string traceId, CancellationToken ct)
    {
        // Restore context with received TraceId
        _logger.LogInformation(
            "Processing order {OrderId} [TraceId: {TraceId}]",
            orderId,
            traceId);
        
        // Processing
    }
}
```

### 4. Propagate in Messaging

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
            // Include TraceId in event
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
        // TraceId is automatically restored by the filter
        _logger.LogInformation(
            "Event received: Order {OrderId} created [TraceId: {TraceId}]",
            context.Message.OrderId,
            _correlationContext.TraceId);
        
        // Processing
    }
}
```

### 5. Tracing in Elasticsearch

```csharp
public class CorrelationLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationLoggingMiddleware> _logger;
    
    public async Task InvokeAsync(HttpContext context, CorrelationContext correlationContext)
    {
        // Generate unique TraceId if absent
        var traceId = context.Request.Headers.TryGetValue("X-Correlation-ID", out var value)
            ? value.ToString()
            : Activity.Current?.Id ?? context.TraceIdentifier;
        
        correlationContext.TraceId = traceId;
        correlationContext.UserId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Anonymous";
        correlationContext.CreatedAt = DateTime.UtcNow;
        
        // Enrich logs with TraceId
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            { "TraceId", traceId },
            { "UserId", correlationContext.UserId },
            { "Path", context.Request.Path },
            { "Method", context.Request.Method }
        }))
        {
            _logger.LogInformation("Request received");
            
            try
            {
                await _next(context);
            }
            finally
            {
                _logger.LogInformation(
                    "Response: {StatusCode} in {ElapsedMs}ms",
                    context.Response.StatusCode,
                    context.Items.TryGetValue("ElapsedMs", out var elapsed) ? elapsed : 0);
            }
        }
    }
}
```

## 📊 Jaeger Visualization

With the TraceId, you can visualize the complete trace in Jaeger:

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

## 🎯 Standard Correlation Header

| Header | Description |
|---|---|
| `X-Correlation-ID` | Unique request ID |
| `X-Request-ID` | HTTP request ID |
| `X-User-ID` | User ID |
| `X-Tenant-ID` | Tenant ID (multi-tenancy) |
| `X-Trace-Parent` | Parent span for W3C Trace Context |

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ TraceId not propagated | ✅ Use filters for each integration point |
| ❌ Multiple TraceIds | ✅ Use same TraceId from start to end |
| ❌ No log/trace mapping | ✅ Include TraceId in all logs |
| ❌ Degraded performance | ✅ Don't pass large objects, just IDs |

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
    // Verify that TraceId is used in logs
}
```

## 🔗 Related Resources

- [CorrelationContext.cs](../Correlation/CorrelationContext.cs)
- [CorrelationJobFilter.cs](../Correlation/CorrelationJobFilter.cs)
- [CorrelationMessageFilters.cs](../Correlation/CorrelationMessageFilters.cs)
- [Observability.md](./Observability.md)

## 📚 References

- [W3C Trace Context](https://www.w3.org/TR/trace-context/)
- [OpenTelemetry Correlation](https://opentelemetry.io/docs/concepts/signals/traces/)
- [Distributed Tracing Best Practices](https://www.aspnetcore.info/distributed-tracing)

---

**Last updated**: December 2024  
**Version**: 1.0.0
