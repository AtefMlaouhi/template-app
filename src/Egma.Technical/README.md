# 📚 Egma.Technical

**Egma.Technical** est une bibliothèque ASP.NET Core fournie une suite complète de composants techniques pour construire des applications d'entreprise robustes, sécurisées et observable.

## 🎯 Objectif

Fournir une base solide et réutilisable avec :
- ✅ Authentification & Autorisation
- ✅ Gestion de la Santé de l'Application (Health Checks)
- ✅ Logging & Observabilité
- ✅ Cache Redis
- ✅ Messagerie distribuée (MassTransit)
- ✅ Gestion des Exceptions
- ✅ Base de Données avec Interception
- ✅ Tâches planifiées (Hangfire)
- ✅ Traçabilité des requêtes (Correlation)

## 📊 Architecture Générale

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

## 🗂️ Structure du Projet

```
Egma.Technical/
├── Abstractions/          # Interfaces et contrats
│   ├── Behaviors/         # MediatR behaviors
│   ├── BusinessRules/     # Validations métier
│   ├── ExternalServices/  # Services externes
│   ├── Messaging/         # Contrats de messagerie
│   ├── Repositories/      # Interfaces repository
│   └── Tenants/           # Multi-tenancy
├── Authorizations/        # Authentification & Autorisation
├── Configurations/        # Options de configuration
├── Correlation/           # Context correlation pour traçabilité
├── Database/              # Intercepteurs Entity Framework
├── Domain/                # Domain Core
├── Exceptions/            # Gestion des exceptions globales
├── Extensions/            # Méthodes d'extension
├── Health/                # Health Checks
├── Http/                  # Extensions HTTP & Endpoints
├── Jobs/                  # Hangfire pour tâches planifiées
├── Logging/               # Serilog & Elasticsearch
├── Messaging/             # MassTransit & Outbox
├── Middlewares/           # Middlewares ASP.NET Core
├── Observability/         # OpenTelemetry
├── Redis/                 # Cache Redis
├── Swagger/               # Swagger/OpenAPI
└── Documentation/         # 📄 Documentation complète
```

## 🚀 Démarrage Rapide

### Installation

```bash
dotnet add package Egma.Technical
```

### Configuration de Base

```csharp
var builder = WebApplication.CreateBuilder(args);

// Ajouter les services Egma.Technical
builder.Services.AddEgmaTechnical(builder.Configuration);

var app = builder.Build();

// Configurer les pipelines
app.UseEgmaTechnical();

app.Run();
```

## 📖 Documentation des Fonctionnalités

### 📚 Accès à la Documentation Complète

👉 **[Index de Documentation Complet](./Documentation/INDEX.md)** - Commencez ici!

### Core Features

| Fonctionnalité | Description | Documentation |
|---|---|---|
| 🔐 **Authorization** | Authentification OAuth2, OIDC et autorisation basée sur les rôles/permissions | [Authorization.md](./Documentation/Authorization.md) |
| ❤️ **Health Checks** | Surveillance de la santé de l'application et de ses dépendances | [HealthChecks.md](./Documentation/HealthChecks.md) |
| 🔴 **Redis Cache** | Mise en cache distribuée avec Redis | [Redis.md](./Documentation/Redis.md) |
| 🗄️ **Database** | Entity Framework Core avec interception et performance | [Database.md](./Documentation/Database.md) |
| 📨 **Messaging** | MassTransit pour la messagerie distribuée | [Messaging.md](./Documentation/Messaging.md) |
| ⏰ **Background Jobs** | Hangfire pour les tâches planifiées et asynchrones | [BackgroundJobs.md](./Documentation/BackgroundJobs.md) |
| 📊 **Observability** | OpenTelemetry, Logging, Tracing | [Observability.md](./Documentation/Observability.md) |
| 🔗 **Correlation** | Traçabilité distribuée des requêtes | [Correlation.md](./Documentation/Correlation.md) |
| ⚠️ **Exception Handling** | Gestion centralisée des exceptions | [ExceptionHandling.md](./Documentation/ExceptionHandling.md) |
| 🧪 **Testing** | Redis Health Checks test coverage | [RedisHealthCheckTests.md](../../docs/REDIS_HEALTH_CHECK_TESTS.md) |

## 📋 Configuration Requise

### Minimum
- .NET 10.0+
- SQL Server / PostgreSQL
- (Optionnel) Redis 6.0+

### Recommandé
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

## 🎓 Exemples d'Utilisation

### Utiliser le Cache Redis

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

### Vérifier la Santé de l'Application

```bash
curl http://localhost:5000/q/healthy
```

Réponse:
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

### Utiliser la Messagerie MassTransit

```csharp
public class OrderCreatedEventHandler : IConsumer<OrderCreatedEvent>
{
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        // Traiter l'événement
        await context.Publish(new OrderConfirmedEvent { OrderId = context.Message.OrderId });
    }
}
```

## 🧪 Tests

Tous les composants sont testés avec :
- **XUnit** pour les tests unitaires
- **NSubstitute** pour les mocks
- **100% code coverage** des chemins critiques

```bash
# Exécuter tous les tests
dotnet test

# Tests Redis Health Checks seulement
dotnet test --filter "RedisHealthCheckTests"
```

## 📈 Performance & Optimisation

### Health Checks
- ⚡ Timeout optimisé: 500ms par service
- 🎯 Validation d'endpoints avant PING
- 🔄 Gestion correcte des cancellations

### Redis
- 💾 Mise en cache distribuée de 1KB à plusieurs MB
- 🔑 Clés avec TTL automatique
- 🛡️ Gestion de la mémoire

### Database
- 📊 Interception et logging des performances
- 🎯 Détection des requêtes lentes
- 🔍 Diagnostic détaillé

## 🔐 Sécurité

- ✅ OAuth2 / OIDC par défaut
- ✅ Authorization policies découplées
- ✅ Validation des entrées
- ✅ CORS configurable
- ✅ Secrets gérés via configuration

## 🤝 Contribution

Les contributions sont bienvenues ! Consulter [CONTRIBUTING.md](../../CONTRIBUTING.md)

## 📄 Licence

MIT License - Voir [LICENSE](../../LICENSE)

## 📞 Support

- 📧 Email: support@egma.local
- 🐛 Issues: GitHub Issues
- 💬 Discussions: GitHub Discussions

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0  
**Statut**: ✅ Production Ready
