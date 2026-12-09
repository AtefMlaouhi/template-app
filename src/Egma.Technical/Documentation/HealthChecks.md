# ❤️ Health Checks

## 📌 Overview

The Health Checks system provides complete monitoring of the application's health and its dependencies (Database, Redis, External Services, etc.). Checks are exposed via HTTP endpoints for integration with Kubernetes orchestrators and monitoring systems.

## 🏗️ Architecture

```mermaid
graph TB
    Request["GET /q/healthy"]
    Service["HealthCheckService"]
    
    Redis["Redis Check"]
    Database["Database Check"]
    External["External Services"]
    
    ResponseWriter["DetailedHealthCheckResponseWriter"]
    Response["JSON Response"]
    
    Request --> Service
    Service --> Redis
    Service --> Database
    Service --> External
    
    Redis --> ResponseWriter
    Database --> ResponseWriter
    External --> ResponseWriter
    
    ResponseWriter --> Response
    
    style Request fill:#4A90E2
    style Service fill:#7ED321
    style ResponseWriter fill:#F5A623
    style Response fill:#50E3C2
```

## 🔑 Key Components

### 1. **HealthCheckService**
Main service that orchestrates all checks.

```csharp
public interface IHealthCheckService
{
    Task<HealthReport> CheckHealthAsync(CancellationToken ct = default);
}
```

### 2. **Available Health Checks**

#### DatabaseHealthCheck

Verifies the database connection.

```csharp
public class DatabaseHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct)
    {
        // Tests DB connection and executes a simple query
    }
}
```

#### RedisHealthCheck
Verifies Redis connection and responsiveness.

```csharp
public class RedisHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct)
    {
        // Sends a PING and measures response time
    }
}
```

#### Azure Service Bus

The secondary MassTransit bus registers an `azure-service-bus` health check when
`Messaging:AzureServiceBus:ConnectionString` is configured. Null, empty,
whitespace-only values and the `[your-namespace]` / `[your-key]` placeholders
do not register this check.

The check reports the MassTransit bus and receive endpoint status without opening
a separate connection. It is included in the existing health and readiness endpoints.

The Azure Service Bus emulator is only allowed when the host environment is
`Localhost`. In that environment, append `UseDevelopmentEmulator=true` to the
connection string. Enabling this flag in any other environment, including
`Development`, causes an explicit configuration error; use a real Azure Service Bus
namespace there. The application uses the connection string endpoint for AMQP
(normally `sb://localhost`, port 5672) and a separate HTTP administration client on
port 5300. Set `Messaging:AzureServiceBus:EmulatorManagementPort` if that port is
mapped differently. These settings do not change production Azure connections.
In emulator mode, the bus queue and `queue.1` use a one-hour message TTL and
auto-delete-on-idle interval to respect emulator limits.

### 3. **DetailedHealthCheckResponseWriter**
Response formatter with enriched details.

```csharp
public class DetailedHealthCheckResponseWriter
{
    public Task WriteAsync(HttpContext context, HealthReport report);
}
```

### 4. **Endpoints**

| Endpoint | Description | Status |
|---|---|---|
| `GET /q/healthy` | Full verification | ✅ 200 OK / ⚠️ 503 Service Unavailable |
| `GET /q/ready` | Readiness verification | ✅ 200 OK / ⚠️ 503 Service Unavailable |
| `GET /q/live` | Kubernetes liveness probe | ✅ 200 OK / ❌ 500 Internal Server Error |

## 🚀 Configuration

### In Program.cs

```csharp
// Register health checks
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database")
    .AddCheck<RedisHealthCheck>("redis")
    .AddCheck<ReadinessCheck>("readiness");

// Map endpoints
app.MapHealthChecks("/q/healthy", new HealthCheckOptions
{
    ResponseWriter = WriteDetailedResponse,
    Predicate = _ => true,
    ResultStatusCodes = new Dictionary<HealthStatus, int>
    {
        { HealthStatus.Healthy, 200 },
        { HealthStatus.Degraded, 200 },
        { HealthStatus.Unhealthy, 503 }
    }
});
```

### appsettings.json

```json
{
  "HealthChecks": {
    "Enabled": true,
    "Database": {
      "Enabled": true,
      "Timeout": "5s"
    },
    "Redis": {
      "Enabled": true,
      "Timeout": "5s"
    },
    "Response": {
      "IncludeDetails": true,
      "IncludeExceptionDetails": false
    }
  }
}
```

## 💡 Usage Examples

### 1. Simple Verification

```bash
curl -i http://localhost:5000/q/healthy
```

Response:
```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "status": "Healthy",
  "totalDuration": "00:00:00.5000000",
  "entries": {
    "redis": {
      "status": "Healthy",
      "description": "Redis responded in 15.50ms",
      "durationMilliseconds": 15.5
    },
    "database": {
      "status": "Healthy",
      "description": "Database connection successful",
      "durationMilliseconds": 45.2
    }
  }
}
```

### 2. Kubernetes Probes

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: api
spec:
  template:
    spec:
      containers:
      - name: api
        image: api:latest
        livenessProbe:
          httpGet:
            path: /q/live
            port: 5000
          initialDelaySeconds: 10
          periodSeconds: 30
        readinessProbe:
          httpGet:
            path: /q/ready
            port: 5000
          initialDelaySeconds: 5
          periodSeconds: 10
```

### 3. Custom Health Check

```csharp
public class ExternalApiHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.GetAsync(
                "https://api.external.com/health",
                ct);
            
            if (response.IsSuccessStatusCode)
            {
                return HealthCheckResult.Healthy(
                    "External API is responding");
            }
            
            return HealthCheckResult.Unhealthy(
                $"External API returned {response.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                "Failed to connect to external API",
                ex);
        }
    }
}

// Register the custom health check
builder.Services.AddHealthChecks()
    .AddCheck<ExternalApiHealthCheck>("external-api");
```

### 4. Conditional Health Check

```csharp
var healthCheckBuilder = builder.Services.AddHealthChecks();

if (configuration.GetValue<bool>("Redis:Enabled"))
{
    healthCheckBuilder.AddCheck<RedisHealthCheck>("redis");
}

if (configuration.GetValue<bool>("Database:Enabled"))
{
    healthCheckBuilder.AddCheck<DatabaseHealthCheck>("database");
}
```

## 🎯 Possible Statuses

| Status | HTTP Code | Description |
|---|---|---|
| **Healthy** | 200 | All checks pass ✅ |
| **Degraded** | 200 | Some services degraded ⚠️ |
| **Unhealthy** | 503 | At least one critical service down ❌ |

## 📊 Telemetry

### Exposed Metrics

```
health_checks_total{name="redis",status="healthy"} 100
health_checks_total{name="redis",status="unhealthy"} 2
health_checks_duration_ms{name="redis"} 15.5
```

### Associated Logs

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Health check executed",
  "properties": {
    "checkName": "redis",
    "status": "Healthy",
    "duration_ms": 15.5,
    "details": {
      "responseTime": "15.50ms"
    }
  }
}
```

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ Timeout too short | ✅ Configure 5-10s by default, 500ms for Redis (internal PING timeout) |
| ❌ Blocking health checks | ✅ Use async/await consistently |
| ❌ Slow verifications | ✅ Implement timeouts and circuit breakers |
| ❌ No distinction between liveness/readiness | ✅ Use `/q/live` for liveness, `/q/ready` for readiness |

## 🧪 Tests

See: [Redis Health Check Tests](../../docs/REDIS_HEALTH_CHECK_TESTS.md)

```bash
# Run Redis tests
dotnet test --filter "RedisHealthCheckTests"
```

## 🔧 Advanced Configuration

### Custom Response Writer

```csharp
public static async Task WriteDetailedResponse(
    HttpContext context,
    HealthReport report)
{
    context.Response.ContentType = "application/json";
    context.Response.StatusCode = report.Status == HealthStatus.Healthy ? 200 : 503;
    
    var response = new
    {
        status = report.Status.ToString(),
        timestamp = DateTime.UtcNow,
        duration = report.TotalDuration,
        checks = report.Entries.Select(e => new
        {
            name = e.Key,
            status = e.Value.Status.ToString(),
            duration_ms = e.Value.Duration.TotalMilliseconds,
            description = e.Value.Description,
            exception = e.Value.Exception?.Message
        })
    };
    
    await context.Response.WriteAsJsonAsync(response);
}
```

### Filtering

```csharp
app.MapHealthChecks("/q/healthy", new HealthCheckOptions
{
    // Include all checks
    Predicate = _ => true
});

app.MapHealthChecks("/q/critical", new HealthCheckOptions
{
    // Include only critical checks
    Predicate = check => check.Tags.Contains("critical")
});
```

## 🔗 Associated Resources

- [RedisHealthCheck.cs](../Health/RedisHealthCheck.cs)
- [DatabaseHealthCheck.cs](../Health/DatabaseHealthCheck.cs)
- [HealthCheckEndpointExtensions.cs](../Health/HealthCheckEndpointExtensions.cs)
- [Redis.md](./Redis.md)
- [Database.md](./Database.md)

## 📚 References

- [ASP.NET Core Health Checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks)
- [Kubernetes Probes](https://kubernetes.io/docs/tasks/configure-pod-container/configure-liveness-readiness-startup-probes/)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
