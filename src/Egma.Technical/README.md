# 📚 Egma.Technical

**Egma.Technical** is an ASP.NET Core library providing a comprehensive suite of technical components to build robust, secure, and observable enterprise applications.

## 🎯 Objective

Provide a solid and reusable foundation with:
- ✅ Authentication & Authorization
- ✅ Application Health Management (Health Checks)
- ✅ Logging & Observability
- ✅ Redis Cache
- ✅ Distributed Messaging (MassTransit)
- ✅ Exception Management
- ✅ Database with Interception
- ✅ Scheduled Tasks (Hangfire)
- ✅ Request Traceability (Correlation)

## 📊 General Architecture

```mermaid
graph TB
    API["API Layer"]
    HTTP["HTTP Extensions"]
    HEALTH["Health Checks"]
    AUTH["Authorization"]
    LOG["Logging & Observability"]
    CACHE["Redis Cache"]
    DB["Database"]
    MSG["Messaging"]
    JOBS["Background Jobs"]
    
    API --> HTTP
    HTTP --> HEALTH
    HTTP --> AUTH
    HTTP --> LOG
    HTTP --> CACHE
    HTTP --> DB
    HTTP --> MSG
    HTTP --> JOBS
    
    LOG --> OBSERVE["OpenTelemetry"]
    MSG --> MASSTRANSIT["MassTransit"]
    JOBS --> HANGFIRE["Hangfire"]
    DB --> EF["Entity Framework Core"]
    
    style API fill:#4A90E2
    style OBSERVE fill:#F5A623
    style MASSTRANSIT fill:#7ED321
    style HANGFIRE fill:#BD10E0
    style EF fill:#50E3C2
```

## 🗂️ Project Structure

```
Egma.Technical/
├── Abstractions/          # Interfaces and contracts
│   ├── Behaviors/         # MediatR behaviors
│   ├── BusinessRules/     # Business validations
│   ├── ExternalServices/  # External services
│   ├── Messaging/         # Messaging contracts
│   ├── Repositories/      # Repository interfaces
│   └── Tenants/           # Multi-tenancy
├── Authorizations/        # Authentication & Authorization
├── Configurations/        # Configuration options
├── Correlation/           # Context correlation for traceability
├── Database/              # Entity Framework interceptors
├── Domain/                # Domain Core
├── Exceptions/            # Global exception handling
├── Extensions/            # Extension methods
├── Health/                # Health Checks
├── Http/                  # HTTP Extensions & Endpoints
├── Jobs/                  # Hangfire for scheduled tasks
├── Logging/               # Serilog & Elasticsearch
├── Messaging/             # MassTransit & Outbox
├── Middlewares/           # ASP.NET Core middlewares
├── Observability/         # OpenTelemetry
├── Redis/                 # Redis Cache
├── Swagger/               # Swagger/OpenAPI
└── Documentation/         # 📄 Complete documentation
```

## 🚀 Quick Start

### Installation

```bash
dotnet add package Egma.Technical
```

### Basic Configuration

```csharp
var builder = WebApplication.CreateBuilder(args);

// Add Egma.Technical services
builder.Services.AddEgmaTechnical(builder.Configuration);

var app = builder.Build();

// Configure pipelines
app.UseEgmaTechnical();

app.Run();
```

## 📖 Feature Documentation

### 📚 Access Complete Documentation

👉 **[Complete Documentation Index](./Documentation/INDEX.md)** - Start here!

### Core Features

| Feature | Description | Documentation |
|---|---|---|
| 🔐 **Authorization** | OAuth2, OIDC authentication and role/permission-based authorization | [Authorization.md](./Documentation/Authorization.md) |
| ❤️ **Health Checks** | Application health monitoring and dependency checks | [HealthChecks.md](./Documentation/HealthChecks.md) |
| 🔴 **Redis Cache** | Distributed caching with Redis | [Redis.md](./Documentation/Redis.md) |
| 🗄️ **Database** | Entity Framework Core with interception and performance | [Database.md](./Documentation/Database.md) |
| 📨 **Messaging** | MassTransit for distributed messaging | [Messaging.md](./Documentation/Messaging.md) |
| ⏰ **Background Jobs** | Hangfire for scheduled and asynchronous tasks | [BackgroundJobs.md](./Documentation/BackgroundJobs.md) |
| 📊 **Observability** | OpenTelemetry, Logging, Tracing | [Observability.md](./Documentation/Observability.md) |
| 🔗 **Correlation** | Distributed request traceability | [Correlation.md](./Documentation/Correlation.md) |
| ⚠️ **Exception Handling** | Centralized exception handling | [ExceptionHandling.md](./Documentation/ExceptionHandling.md) |
| 🧪 **Testing** | Redis Health Checks test coverage | [RedisHealthCheckTests.md](../../docs/REDIS_HEALTH_CHECK_TESTS.md) |

## 📋 Requirements

### Minimum
- .NET 10.0+
- SQL Server / PostgreSQL
- (Optional) Redis 6.0+

### Recommended
- .NET 10.0+
- PostgreSQL 14+
- Redis 7.0+
- RabbitMQ 3.12+

## 🔧 Configuration appsettings.json

```json
{
  "App": {
    "Name": "MyApp",
    "Version": "1.0.0"
  },
  "Auth": {
    "Enabled": true,
    "Authority": "https://auth.example.com",
    "Audience": "myapp-api"
  },
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379,password=secret,abortConnect=false"
  },
  "OpenTelemetry": {
    "Enabled": true,
    "Jaeger": "http://localhost:14268/api/traces"
  },
  "Elasticsearch": {
    "Enabled": true,
    "Url": "http://localhost:9200"
  }
}
```

## 🎓 Usage Examples

### Use Redis Cache

```csharp
public class UserService
{
    private readonly IRedisService _redisService;
    
    public UserService(IRedisService redisService)
    {
        _redisService = redisService;
    }
    
    public async Task<User> GetUserAsync(string userId)
    {
        var cachedUser = await _redisService.GetAsync<User>($"user:{userId}");
        if (cachedUser != null)
            return cachedUser;
            
        var user = await _dbContext.Users.FindAsync(userId);
        await _redisService.SetAsync($"user:{userId}", user, TimeSpan.FromHours(1));
        
        return user;
    }
}
```

### Check Application Health

```bash
curl http://localhost:5000/q/healthy
```

Response:
```json
{
  "status": "Healthy",
  "totalDuration": "00:00:00.5000000",
  "entries": {
    "redis": {"status": "Healthy", "durationMilliseconds": 15.5},
    "database": {"status": "Healthy", "durationMilliseconds": 45.2}
  }
}
```

### Use MassTransit Messaging

```csharp
public class OrderCreatedEventHandler : IConsumer<OrderCreatedEvent>
{
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        // Process event
        await context.Publish(new OrderConfirmedEvent { OrderId = context.Message.OrderId });
    }
}
```

## 🧪 Tests

All components are tested with:
- **XUnit** for unit tests
- **NSubstitute** for mocks
- **100% code coverage** of critical paths

```bash
# Run all tests
dotnet test

# Redis Health Checks only
dotnet test --filter "RedisHealthCheckTests"
```

## 📈 Performance & Optimization

### Health Checks
- ⚡ Optimized timeout: 500ms per service
- 🎯 Endpoint validation before PING
- 🔄 Proper cancellation handling

### Redis
- 💾 Distributed caching from 1KB to several MB
- 🔑 Keys with automatic TTL
- 🛡️ Memory management

### Database
- 📊 Performance interception and logging
- 🎯 Slow query detection
- 🔍 Detailed diagnostics

## 🔐 Security

- ✅ OAuth2 / OIDC by default
- ✅ Decoupled authorization policies
- ✅ Input validation
- ✅ Configurable CORS
- ✅ Secrets managed via configuration

## 🤝 Contribution

Contributions are welcome! See [CONTRIBUTING.md](../../CONTRIBUTING.md)

## 📄 License

MIT License - See [LICENSE](../../LICENSE)

## 📞 Support

- 📧 Email: support@egma.local
- 🐛 Issues: GitHub Issues
- 💬 Discussions: GitHub Discussions

---

**Last Updated**: December 2024  
**Version**: 1.0.0  
**Status**: ✅ Production Ready
