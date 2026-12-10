# 📚 Documentation Index

Welcome to the complete documentation for the **Egma.Technical** project. This section guides you through all available features.

## 🗂️ Documentation Structure

```
Documentation/
├── INDEX.md (this file)
├── Authorization.md        🔐 Authentication & Authorization
├── HealthChecks.md         ❤️ Health Checks
├── Redis.md                🔴 Redis Cache
├── Database.md             🗄️ Database & Interceptors
├── Messaging.md            📨 Distributed Messaging
├── ExternalServices.md     Refit Clients & OAuth2 Access Tokens
├── BackgroundJobs.md       ⏰ Scheduled Jobs
├── Observability.md        📊 Logging & Tracing
├── Correlation.md          🔗 Distributed Tracing
└── ExceptionHandling.md    ⚠️ Exception Handling
```

## 🚀 Quick Start Guide

New to Egma.Technical? Start here:

1. **[Read the README](../README.md)** - General overview
2. **[Configure the project](#basic-configuration)** - Initial setup
3. **[Explore the feature guides](#feature-guides)** - Learn more
4. **[Run the tests](#testing)** - Validate your setup

## 📖 Feature Guides

### 🔐 Security & Authentication
- **[Authorization.md](./Authorization.md)**
  - OAuth2/OIDC authentication
  - Authorization policies
  - Role and permission management
  - Access tracing
  
  **Use cases**: Protect your endpoints, verify permissions, and manage roles.

### ❤️ Monitoring & Resilience
- **[HealthChecks.md](./HealthChecks.md)**
  - Application health checks
  - Endpoints: `/q/healthy`, `/q/ready`, `/q/live`
  - Kubernetes integration
  - Custom health checks
  
  **Use cases**: Monitor your services, detect failures, and configure liveness probes.

- **[Redis.md](./Redis.md)**
  - Distributed caching
  - Caching patterns
  - Invalidation strategies
  
  **Use cases**: Speed up your requests and reduce database load.

### 🗄️ Persistence
- **[Database.md](./Database.md)**
  - Entity Framework Core
  - Performance interceptors
  - Transactions
  - Query optimization
  
  **Use cases**: Access the database, monitor performance, and audit activity.

### 📨 Communication
- **[ExternalServices.md](./ExternalServices.md)**
  - Refit external service registration
  - Correlation, authorization, tracing and metrics handlers
  - OAuth2 access token acquisition
  - In-memory caching and serialized renewal

- **[Messaging.md](./Messaging.md)**
  - MassTransit
  - Outbox pattern
  - Saga pattern
  - Message replay
  
  **Use cases**: Decouple services, distribute events, and coordinate workflows.

- **[Correlation.md](./Correlation.md)**
  - Distributed tracing
  - Context propagation
  - W3C Trace Context
  
  **Use cases**: Trace a request across all services.

### ⏰ Asynchronous Tasks
- **[BackgroundJobs.md](./BackgroundJobs.md)**
  - Hangfire
  - Scheduled jobs
  - Retries and failover
  - Web dashboard
  
  **Use cases**: Send emails, generate reports, and perform asynchronous cleanup.

### 📊 Observability
- **[Observability.md](./Observability.md)**
  - Serilog & Elasticsearch
  - OpenTelemetry
  - Jaeger tracing
  - Prometheus metrics
  
  **Use cases**: Log, trace, and monitor performance.

### ⚠️ Error Handling
- **[ExceptionHandling.md](./ExceptionHandling.md)**
  - Global exception handler
  - Problem details
  - Custom exceptions
  - HTTP status codes
  
  **Use cases**: Handle errors and return consistent responses.

## ⚙️ Basic Configuration

### 1. Create a New Project

```bash
# Create an ASP.NET Core API
dotnet new webapi -n MyApp

# Add Egma.Technical
dotnet add package Egma.Technical
```

### 2. Configure Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);

// ✅ Add all Egma.Technical services
builder.Services.AddEgmaTechnical(builder.Configuration);

// ✅ Or add them individually
builder.Services.AddLogging();                              // Logging
builder.Services.AddAuthorization();                        // Authorization
builder.Services.AddRedis(builder.Configuration);           // Redis
builder.Services.AddHealthChecks();                         // Health Checks
builder.Services.AddMassTransit(x => { /* ... */ });       // Messaging
builder.Services.AddHangfireServices(builder.Configuration); // Background Jobs

var app = builder.Build();

// ✅ Configure the middleware
app.UseEgmaTechnical();

// ✅ Or configure them individually
app.UseAuthentication();
app.UseAuthorization();
app.UseHealthChecks("/q/healthy");

app.Run();
```

### 3. Configure appsettings.json

```json
{
  "App": {
    "Name": "MyApp",
    "Version": "1.0.0"
  },
  "Auth": {
    "Enabled": true,
    "Authority": "https://auth.example.com",
    "Audience": "api"
  },
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379"
  },
  "RabbitMQ": {
    "Host": "localhost",
    "Username": "guest",
    "Password": "guest"
  },
  "Hangfire": {
    "Enabled": true,
    "StorageType": "SqlServer"
  },
  "Elasticsearch": {
    "Enabled": true,
    "Url": "http://localhost:9200"
  }
}
```

## 🧪 Testing

### Run the Tests

```bash
# All tests
dotnet test

# Specific tests
dotnet test --filter "CategoryName"

# Redis tests
dotnet test --filter "RedisHealthCheckTests"

# Verbose mode
dotnet test -v normal

# With coverage
dotnet test /p:CollectCoverage=true
```

### Tests by Feature

| Feature | Command |
|---|---|
| Authorization | `dotnet test --filter "AuthorizationTests"` |
| Health Checks | `dotnet test --filter "HealthCheckTests"` |
| Redis | `dotnet test --filter "RedisTests"` |
| Database | `dotnet test --filter "DatabaseTests"` |
| Messaging | `dotnet test --filter "MessagingTests"` |
| Background Jobs | `dotnet test --filter "JobTests"` |

## 🔥 Common Use Cases

### Protect an Endpoint

```csharp
// See: Authorization.md
[Authorize(Policy = "AdminOnly")]
public IActionResult AdminAction() { }
```

### Cache a Value

```csharp
// See: Redis.md
var cached = await _redisService.GetAsync<User>("user:123");
if (cached == null)
{
    cached = await _db.Users.FindAsync(123);
    await _redisService.SetAsync("user:123", cached, TimeSpan.FromHours(1));
}
```

### Check the App's Health

```bash
# See: HealthChecks.md
curl http://localhost:5000/q/healthy
```

### Publish an Event

```csharp
// See: Messaging.md
await _eventPublisher.PublishAsync(new OrderCreatedEvent { /* ... */ });
```

### Enqueue a Background Job

```csharp
// See: BackgroundJobs.md
_backgroundJobClient.Enqueue<EmailSender>(x => 
    x.SendAsync("user@example.com", "Subject", "Body", CancellationToken.None));
```

### Trace a Request

```bash
# See: Correlation.md and Observability.md
curl -H "X-Correlation-ID: my-trace-id" http://localhost:5000/api/users
```

## 📊 Overall Architecture

```mermaid
graph TB
    API["API Layer"]
    
    AUTH["Authorization"]
    HEALTH["Health Checks"]
    LOG["Logging & Observability"]
    CACHE["Redis Cache"]
    DB["Database"]
    MSG["Messaging"]
    JOBS["Background Jobs"]
    CORR["Correlation"]
    EXC["Exception Handling"]
    
    API --> AUTH
    API --> HEALTH
    API --> LOG
    API --> CACHE
    API --> DB
    API --> MSG
    API --> JOBS
    API --> CORR
    API --> EXC
    
    LOG --> Elasticsearch["Elasticsearch"]
    LOG --> Jaeger["Jaeger"]
    LOG --> Prometheus["Prometheus"]
    
    MSG --> RabbitMQ["RabbitMQ"]
    JOBS --> Hangfire["Hangfire"]
    DB --> SQL["SQL Server/PostgreSQL"]
    CACHE --> Redis["Redis"]
    
    style API fill:#4A90E2
    style Elasticsearch fill:#F5A623
    style Jaeger fill:#F5A623
    style Prometheus fill:#F5A623
    style RabbitMQ fill:#50E3C2
    style Hangfire fill:#50E3C2
```

## 🎓 Learning Paths

### Beginner
1. Read the [README](../README.md)
2. Basic configuration
3. Simple health checks
4. Basic logging

### Intermediate
1. Authorization & roles
2. Redis caching
3. Simple background jobs
4. Exception handling

### Advanced
1. Messaging & Saga pattern
2. Distributed tracing
3. Performance tuning
4. Microservices architecture

## 🤔 FAQ

### Q: Where should I store secrets?
**A**: In `appsettings.{Environment}.secrets.json` (ignored by Git)

### Q: How can I monitor performance?
**A**: Use Elasticsearch + Kibana for logs and Jaeger for tracing.

### Q: Do I need to use Redis?
**A**: It is optional, but recommended for performance. It can be disabled.

### Q: How do I scale the application?
**A**: Use health checks for load balancing and messaging to decouple services.

### Q: How do I test?
**A**: Use xUnit + NSubstitute for unit tests with mocks.

## 📞 Support & Resources

### Documentation
- [Official Documentation](../README.md)
- [Test Coverage Report](../../docs/REDIS_HEALTH_CHECK_TESTS.md)

### Dependencies
- [StackExchange.Redis](https://stackexchange.github.io/StackExchange.Redis/)
- [MassTransit](https://masstransit.io/)
- [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/)
- [Serilog](https://serilog.net/)
- [OpenTelemetry](https://opentelemetry.io/)
- [Hangfire](https://www.hangfire.io/)

### Community
- GitHub Issues
- GitHub Discussions
- Stack Overflow tag: `egma-technical`

## 🚀 Next Steps

1. ✅ Read this documentation
2. ✅ Clone the starter project
3. ✅ Configure your environment
4. ✅ Run the tests
5. ✅ Start your first API
6. ✅ Implement your features

## 📋 Production Checklist

Before deploying to production:

- [ ] Authentication configured (OAuth2/OIDC)
- [ ] Health checks implemented
- [ ] Centralized logging (Elasticsearch)
- [ ] Monitoring in place (Prometheus/Grafana)
- [ ] Distributed tracing enabled (Jaeger)
- [ ] Consistent exception handling
- [ ] Rate limiting configured
- [ ] CORS configured
- [ ] Secrets managed correctly
- [ ] Test coverage > 80%
- [ ] Documentation up to date
- [ ] Load testing validated

---

**Last updated**: December 2024  
**Version**: 1.0.0  
**Status**: ✅ Production Ready

**[◀ Back to README](../README.md)**
