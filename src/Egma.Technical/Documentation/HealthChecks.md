# ❤️ Health Checks

## 📌 Vue d'ensemble

Le système de Health Checks fournit une surveillance complète de la santé de l'application et de ses dépendances (Base de données, Redis, External Services, etc.). Les vérifications sont exposées via des endpoints HTTP pour l'intégration avec les orchestrateurs Kubernetes et systèmes de monitoring.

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

## 🔑 Composants Clés

### 1. **HealthCheckService**
Service principal qui orchestre toutes les vérifications.

```csharp
public interface IHealthCheckService
{
    Task<HealthReport> CheckHealthAsync(CancellationToken ct = default);
}
```

### 2. **Health Checks Disponibles**

#### DatabaseHealthCheck
Vérifie la connexion à la base de données.

```csharp
public class DatabaseHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct)
    {
        // Teste la connexion DB et exécute une requête simple
    }
}
```

#### RedisHealthCheck
Vérifie la connexion et la réactivité de Redis.

```csharp
public class RedisHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct)
    {
        // Envoie un PING et mesure le temps de réponse
    }
}
```

### 3. **DetailedHealthCheckResponseWriter**
Formateur des réponses avec détails enrichis.

```csharp
public class DetailedHealthCheckResponseWriter
{
    public Task WriteAsync(HttpContext context, HealthReport report);
}
```

### 4. **Endpoints**

| Endpoint | Description | Statut |
|---|---|---|
| `GET /q/healthy` | Vérification complète | ✅ 200 OK / ⚠️ 503 Service Unavailable |
| `GET /q/ready` | Vérification de readiness | ✅ 200 OK / ⚠️ 503 Service Unavailable |
| `GET /q/live` | Liveness probe Kubernetes | ✅ 200 OK / ❌ 500 Internal Server Error |

## 🚀 Configuration

### Dans Program.cs

```csharp
// Enregistrer les health checks
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database")
    .AddCheck<RedisHealthCheck>("redis")
    .AddCheck<ReadinessCheck>("readiness");

// Mapper les endpoints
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

## 💡 Exemples d'Utilisation

### 1. Vérification Simple

```bash
curl -i http://localhost:5000/q/healthy
```

Réponse:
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

### 3. Health Check Personnalisé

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

// Enregistrer le health check personnalisé
builder.Services.AddHealthChecks()
    .AddCheck<ExternalApiHealthCheck>("external-api");
```

### 4. Health Check Conditionnel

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

## 🎯 Statuts Possibles

| Statut | Code HTTP | Description |
|---|---|---|
| **Healthy** | 200 | Tous les checks passent ✅ |
| **Degraded** | 200 | Quelques services dégradés ⚠️ |
| **Unhealthy** | 503 | Au moins un service critique down ❌ |

## 📊 Telemetry

### Métriques Exposées

```
health_checks_total{name="redis",status="healthy"} 100
health_checks_total{name="redis",status="unhealthy"} 2
health_checks_duration_ms{name="redis"} 15.5
```

### Logs Associés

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

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ Timeout trop court | ✅ Configurer 5-10s par défaut, 500ms pour Redis (timeout interne PING) |
| ❌ Health checks bloquants | ✅ Utiliser async/await systématiquement |
| ❌ Vérifications lentes | ✅ Implémenter des timeouts et circuit breakers |
| ❌ Pas de distinction entre liveness/readiness | ✅ Utiliser `/q/live` pour liveness, `/q/ready` pour readiness |

## 🧪 Tests

Voir: [Redis Health Check Tests](../../docs/REDIS_HEALTH_CHECK_TESTS.md)

```bash
# Exécuter les tests Redis
dotnet test --filter "RedisHealthCheckTests"
```

## 🔧 Configuration Avancée

### Response Writer Personnalisé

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
    // Inclure tous les checks
    Predicate = _ => true
});

app.MapHealthChecks("/q/critical", new HealthCheckOptions
{
    // Inclure seulement les checks critiques
    Predicate = check => check.Tags.Contains("critical")
});
```

## 🔗 Ressources Associées

- [RedisHealthCheck.cs](../Health/RedisHealthCheck.cs)
- [DatabaseHealthCheck.cs](../Health/DatabaseHealthCheck.cs)
- [HealthCheckEndpointExtensions.cs](../Health/HealthCheckEndpointExtensions.cs)
- [Redis.md](./Redis.md)
- [Database.md](./Database.md)

## 📚 Références

- [ASP.NET Core Health Checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks)
- [Kubernetes Probes](https://kubernetes.io/docs/tasks/configure-pod-container/configure-liveness-readiness-startup-probes/)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
