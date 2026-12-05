# 📚 Documentation Index

Bienvenue dans la documentation complète du projet **Egma.Technical**. Cette section vous guide à travers toutes les fonctionnalités disponibles.

## 🗂️ Structure de la Documentation

```
Documentation/
├── INDEX.md (ce fichier)
├── Authorization.md        🔐 Authentification & Autorisation
├── HealthChecks.md         ❤️ Vérification de santé
├── Redis.md                🔴 Cache Redis
├── Database.md             🗄️ Base de données & Intercepteurs
├── Messaging.md            📨 Messagerie distribuée
├── BackgroundJobs.md       ⏰ Tâches planifiées
├── Observability.md        📊 Logging & Tracing
├── Correlation.md          🔗 Traçabilité distribuée
└── ExceptionHandling.md    ⚠️ Gestion des exceptions
```

## 🚀 Guide de Démarrage Rapide

Nouveau dans Egma.Technical? Commencez ici:

1. **[Lire le README](../README.md)** - Vue d'ensemble générale
2. **[Configurer le projet](#configuration-de-base)** - Setup initial
3. **[Consulter les guides fonctionnalités](#guides-par-fonctionnalité)** - Approfondir
4. **[Exécuter les tests](#testing)** - Valider votre setup

## 📖 Guides par Fonctionnalité

### 🔐 Sécurité & Authentification
- **[Authorization.md](./Authorization.md)**
  - Authentification OAuth2/OIDC
  - Authorization policies
  - Gestion des rôles et permissions
  - Tracing des accès
  
  **Cas d'usage**: Protéger vos endpoints, vérifier les permissions, gérer les rôles.

### ❤️ Monitoring & Résilience
- **[HealthChecks.md](./HealthChecks.md)**
  - Vérification de santé de l'application
  - Endpoints: `/q/healthy`, `/q/ready`, `/q/live`
  - Intégration Kubernetes
  - Health checks personnalisés
  
  **Cas d'usage**: Monitorer vos services, détecter les pannes, liveness probes.

- **[Redis.md](./Redis.md)**
  - Cache distribué
  - Patterns de mise en cache
  - Stratégies d'invalidation
  
  **Cas d'usage**: Accélérer vos requêtes, réduire la charge DB.

### 🗄️ Persistance
- **[Database.md](./Database.md)**
  - Entity Framework Core
  - Intercepteurs de performance
  - Transactions
  - Optimisation des requêtes
  
  **Cas d'usage**: Accéder à la DB, monitorer les performances, auditer.

### 📨 Communication
- **[Messaging.md](./Messaging.md)**
  - MassTransit
  - Outbox pattern
  - Saga pattern
  - Replay de messages
  
  **Cas d'usage**: Découpler les services, événements distribuées, workflows.

- **[Correlation.md](./Correlation.md)**
  - Traçabilité distribuée
  - Propagation de contexte
  - W3C Trace Context
  
  **Cas d'usage**: Tracer une requête à travers tous les services.

### ⏰ Tâches Asynchrones
- **[BackgroundJobs.md](./BackgroundJobs.md)**
  - Hangfire
  - Jobs planifiés
  - Retry & failover
  - Dashboard web
  
  **Cas d'usage**: Envoyer des emails, générer rapports, cleanup asynchrone.

### 📊 Observabilité
- **[Observability.md](./Observability.md)**
  - Serilog & Elasticsearch
  - OpenTelemetry
  - Jaeger tracing
  - Métriques Prometheus
  
  **Cas d'usage**: Logger, tracer, monitorer les performances.

### ⚠️ Gestion d'Erreurs
- **[ExceptionHandling.md](./ExceptionHandling.md)**
  - Global exception handler
  - Problem details
  - Exceptions personnalisées
  - HTTP status codes
  
  **Cas d'usage**: Gérer les erreurs, retourner des réponses cohérentes.

## ⚙️ Configuration de Base

### 1. Créer un Nouveau Projet

```bash
# Créer une API ASP.NET Core
dotnet new webapi -n MyApp

# Ajouter Egma.Technical
dotnet add package Egma.Technical
```

### 2. Configurer Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);

// ✅ Ajouter tous les services Egma.Technical
builder.Services.AddEgmaTechnical(builder.Configuration);

// ✅ Ou ajouter individuellement
builder.Services.AddLogging();                              // Logging
builder.Services.AddAuthorization();                        // Authorization
builder.Services.AddRedis(builder.Configuration);           // Redis
builder.Services.AddHealthChecks();                         // Health Checks
builder.Services.AddMassTransit(x => { /* ... */ });       // Messaging
builder.Services.AddHangfireServices(builder.Configuration); // Background Jobs

var app = builder.Build();

// ✅ Configurer les middlewares
app.UseEgmaTechnical();

// ✅ Ou configurer individuellement
app.UseAuthentication();
app.UseAuthorization();
app.UseHealthChecks("/q/healthy");

app.Run();
```

### 3. Configurer appsettings.json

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

### Exécuter les Tests

```bash
# Tous les tests
dotnet test

# Tests spécifiques
dotnet test --filter "CategoryName"

# Tests Redis
dotnet test --filter "RedisHealthCheckTests"

# Mode verbose
dotnet test -v normal

# Avec coverage
dotnet test /p:CollectCoverage=true
```

### Tests par Fonctionnalité

| Fonctionnalité | Commande |
|---|---|
| Authorization | `dotnet test --filter "AuthorizationTests"` |
| Health Checks | `dotnet test --filter "HealthCheckTests"` |
| Redis | `dotnet test --filter "RedisTests"` |
| Database | `dotnet test --filter "DatabaseTests"` |
| Messaging | `dotnet test --filter "MessagingTests"` |
| Background Jobs | `dotnet test --filter "JobTests"` |

## 🔥 Cas d'Usage Courants

### Protéger une Endpoint

```csharp
// Voir: Authorization.md
[Authorize(Policy = "AdminOnly")]
public IActionResult AdminAction() { }
```

### Mettre en Cache une Valeur

```csharp
// Voir: Redis.md
var cached = await _redisService.GetAsync<User>("user:123");
if (cached == null)
{
    cached = await _db.Users.FindAsync(123);
    await _redisService.SetAsync("user:123", cached, TimeSpan.FromHours(1));
}
```

### Vérifier la Santé de l'App

```bash
# Voir: HealthChecks.md
curl http://localhost:5000/q/healthy
```

### Publier un Événement

```csharp
// Voir: Messaging.md
await _eventPublisher.PublishAsync(new OrderCreatedEvent { /* ... */ });
```

### Enqueuer une Tâche de Fond

```csharp
// Voir: BackgroundJobs.md
_backgroundJobClient.Enqueue<EmailSender>(x => 
    x.SendAsync("user@example.com", "Subject", "Body", CancellationToken.None));
```

### Tracer une Requête

```bash
# Voir: Correlation.md et Observability.md
curl -H "X-Correlation-ID: my-trace-id" http://localhost:5000/api/users
```

## 📊 Architecture Générale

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

## 🎓 Niveaux d'Apprentissage

### Débutant
1. Lire le [README](../README.md)
2. Configuration de base
3. Health Checks simples
4. Logging basique

### Intermédiaire
1. Authorization & Roles
2. Redis caching
3. Background jobs simples
4. Exception handling

### Avancé
1. Messaging & Saga pattern
2. Tracing distribué
3. Performance tuning
4. Architecture microservices

## 🤔 FAQ

### Q: Où stocker les secrets?
**A**: Dans `appsettings.{Environment}.secrets.json` (git-ignoré)

### Q: Comment monitorer les performances?
**A**: Elasticsearch + Kibana pour les logs, Jaeger pour le tracing

### Q: Dois-je utiliser Redis?
**A**: Optionnel, mais recommandé pour les performances. Peut être désactivé.

### Q: Comment scaling l'application?
**A**: Health checks pour le load balancing, messaging pour découpler.

### Q: Comment tester?
**A**: XUnit + NSubstitute, tests unitaires avec mocks

## 📞 Support & Ressources

### Documentation
- [Documentation Officielle](../README.md)
- [Test Coverage Report](../../docs/REDIS_HEALTH_CHECK_TESTS.md)

### Dépendances
- [StackExchange.Redis](https://stackexchange.github.io/StackExchange.Redis/)
- [MassTransit](https://masstransit.io/)
- [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/)
- [Serilog](https://serilog.net/)
- [OpenTelemetry](https://opentelemetry.io/)
- [Hangfire](https://www.hangfire.io/)

### Communauté
- GitHub Issues
- GitHub Discussions
- Stack Overflow tag: `egma-technical`

## 🚀 Prochaines Étapes

1. ✅ Lire cette documentation
2. ✅ Cloner le projet de démarrage
3. ✅ Configurer votre environnement
4. ✅ Exécuter les tests
5. ✅ Démarrer votre première API
6. ✅ Implémenter vos fonctionnalités

## 📋 Checklist de Production

Avant de déployer en production:

- [ ] Authentification configurée (OAuth2/OIDC)
- [ ] Health checks implémentés
- [ ] Logging centralisé (Elasticsearch)
- [ ] Monitoring en place (Prometheus/Grafana)
- [ ] Tracing distribué activé (Jaeger)
- [ ] Gestion d'exceptions cohérente
- [ ] Rate limiting configuré
- [ ] CORS configuré
- [ ] Secrets gérés correctement
- [ ] Tests > 80% coverage
- [ ] Documentation à jour
- [ ] Load testing validé

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0  
**Statut**: ✅ Production Ready

**[◀ Retour au README](../README.md)**
