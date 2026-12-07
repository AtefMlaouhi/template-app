# 🎯 Quick Start Guide - Egma.Technical

Welcome! Here's how to quickly get started with **Egma.Technical**.

## ⚡ 5 Minutes to Get Started

### 1️⃣ Installation
```bash
dotnet add package Egma.Technical
```

### 2️⃣ Configure Program.cs
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEgmaTechnical(builder.Configuration);
var app = builder.Build();
app.UseEgmaTechnical();
app.Run();
```

### 3️⃣ Configure appsettings.json
```json
{
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379"
  },
  "Auth": {
    "Enabled": true,
    "Authority": "https://auth.example.com"
  }
}
```

### 4️⃣ Use a Service
```csharp
public class UserService
{
    public UserService(IRedisService redis) { }
}
```

### 5️⃣ Run Tests
```bash
dotnet test
```

## 📚 Complete Documentation

| Need | Link |
|---|---|
| **Overview** | [README.md](./README.md) |
| **Full guide** | [Documentation/INDEX.md](./Documentation/INDEX.md) |
| **Authentication** | [Documentation/Authorization.md](./Documentation/Authorization.md) |
| **Health Checks** | [Documentation/HealthChecks.md](./Documentation/HealthChecks.md) |
| **Redis Cache** | [Documentation/Redis.md](./Documentation/Redis.md) |
| **Database** | [Documentation/Database.md](./Documentation/Database.md) |
| **Messaging** | [Documentation/Messaging.md](./Documentation/Messaging.md) |
| **Background Jobs** | [Documentation/BackgroundJobs.md](./Documentation/BackgroundJobs.md) |
| **Logging & Tracing** | [Documentation/Observability.md](./Documentation/Observability.md) |
| **Traceability** | [Documentation/Correlation.md](./Documentation/Correlation.md) |
| **Error Management** | [Documentation/ExceptionHandling.md](./Documentation/ExceptionHandling.md) |
| **Tests** | [/docs/REDIS_HEALTH_CHECK_TESTS.md](../../docs/REDIS_HEALTH_CHECK_TESTS.md) |

## 🔥 Quick Use Cases

### Check Health
```bash
curl http://localhost:5000/q/healthy
```

### Cache Data
```csharp
await redisService.SetAsync("key", value, TimeSpan.FromHours(1));
```

### Protect an Endpoint
```csharp
[Authorize(Policy = "AdminOnly")]
public IActionResult Admin() { }
```

### Publish an Event
```csharp
await eventPublisher.PublishAsync(new MyEvent { });
```

### Enqueue a Task
```csharp
backgroundJobClient.Enqueue<MyJob>(x => x.ExecuteAsync(CancellationToken.None));
```

## 🎓 Learning Path

### For Beginners
1. Read [README.md](./README.md)
2. Basic configuration
3. Simple health checks
4. Basic logging

**Duration**: 2-3 hours

### For Intermediate Users
1. Authorization & Roles
2. Redis caching
3. Background jobs
4. Exception handling

**Duration**: 1 day

### For Advanced Users
1. Messaging & Saga
2. Distributed tracing
3. Performance tuning
4. Microservices architecture

**Duration**: 2-3 days

## ✅ Configuration Checklist

- [ ] NuGet dependencies installed
- [ ] Program.cs configured
- [ ] appsettings.json created
- [ ] Redis in place (optional)
- [ ] Database configured
- [ ] RabbitMQ in place (optional)
- [ ] Tests run successfully
- [ ] Health checks functional

## 🐛 Troubleshooting

**Q: Redis not accessible?**
```
A: Check:
- Redis running
- Correct port (6379)
- Connection string formatted correctly
```

**Q: Tests failing?**
```
A: Check:
- Compatible .NET SDK
- Dependencies up to date
- No port conflicts
```

**Q: Degraded performance?**
```
A: Check:
- Health checks not too slow
- Logging level appropriate
- Redis not overloaded
```

## 📞 Support

- **Issues**: GitHub Issues
- **Discussions**: GitHub Discussions
- **Docs**: [Complete Documentation](./Documentation/INDEX.md)

## 🚀 Next Steps

1. ✅ Read this page
2. ✅ Read [README.md](./README.md)
3. ✅ Consult [Documentation/INDEX.md](./Documentation/INDEX.md)
4. ✅ Run tests
5. ✅ Implement your first feature

---

**Need help?** See [Documentation/INDEX.md](./Documentation/INDEX.md) for complete navigation.
