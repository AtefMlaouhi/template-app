# 🎯 Quick Start Guide - Egma.Technical

Bienvenue! Voici comment démarrer rapidement avec **Egma.Technical**.

## ⚡ 5 Minutes pour Commencer

### 1️⃣ Installation
```bash
dotnet add package Egma.Technical
```

### 2️⃣ Configuration Program.cs
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEgmaTechnical(builder.Configuration);
var app = builder.Build();
app.UseEgmaTechnical();
app.Run();
```

### 3️⃣ Configuration appsettings.json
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

### 4️⃣ Utiliser un Service
```csharp
public class UserService
{
    public UserService(IRedisService redis) { }
}
```

### 5️⃣ Exécuter les Tests
```bash
dotnet test
```

## 📚 Documentation Complète

| Besoin | Lien |
|---|---|
| **Vue d'ensemble** | [README.md](./README.md) |
| **Guide complet** | [Documentation/INDEX.md](./Documentation/INDEX.md) |
| **Authentification** | [Documentation/Authorization.md](./Documentation/Authorization.md) |
| **Health Checks** | [Documentation/HealthChecks.md](./Documentation/HealthChecks.md) |
| **Redis Cache** | [Documentation/Redis.md](./Documentation/Redis.md) |
| **Base de données** | [Documentation/Database.md](./Documentation/Database.md) |
| **Messagerie** | [Documentation/Messaging.md](./Documentation/Messaging.md) |
| **Background Jobs** | [Documentation/BackgroundJobs.md](./Documentation/BackgroundJobs.md) |
| **Logging & Tracing** | [Documentation/Observability.md](./Documentation/Observability.md) |
| **Traçabilité** | [Documentation/Correlation.md](./Documentation/Correlation.md) |
| **Gestion Erreurs** | [Documentation/ExceptionHandling.md](./Documentation/ExceptionHandling.md) |
| **Tests** | [/docs/REDIS_HEALTH_CHECK_TESTS.md](../../docs/REDIS_HEALTH_CHECK_TESTS.md) |

## 🔥 Cas d'Usage Rapides

### Vérifier la Santé
```bash
curl http://localhost:5000/q/healthy
```

### Mettre en Cache
```csharp
await redisService.SetAsync("key", value, TimeSpan.FromHours(1));
```

### Protéger une Endpoint
```csharp
[Authorize(Policy = "AdminOnly")]
public IActionResult Admin() { }
```

### Publier un Événement
```csharp
await eventPublisher.PublishAsync(new MyEvent { });
```

### Enqueuer une Tâche
```csharp
backgroundJobClient.Enqueue<MyJob>(x => x.ExecuteAsync(CancellationToken.None));
```

## 🎓 Parcours d'Apprentissage

### Pour les Débutants
1. Lire [README.md](./README.md)
2. Configuration basique
3. Health Checks simples
4. Logging basique

**Durée**: 2-3 heures

### Pour les Intermédiaires
1. Authorization & Roles
2. Redis caching
3. Background jobs
4. Exception handling

**Durée**: 1 jour

### Pour les Avancés
1. Messaging & Saga
2. Tracing distribué
3. Performance tuning
4. Architecture microservices

**Durée**: 2-3 jours

## ✅ Checklist de Configuration

- [ ] Dépendances NuGet installées
- [ ] Program.cs configuré
- [ ] appsettings.json créé
- [ ] Redis en place (optionnel)
- [ ] Database configurée
- [ ] RabbitMQ en place (optionnel)
- [ ] Tests exécutés avec succès
- [ ] Health checks fonctionnels

## 🐛 Troubleshooting

**Q: Redis pas accessible?**
```
A: Vérifier:
- Redis en cours d'exécution
- Port correct (6379)
- Connexion string formatée correctement
```

**Q: Tests qui échouent?**
```
A: Vérifier:
- .NET SDK compatible
- Dépendances à jour
- Pas de conflits de ports
```

**Q: Performance dégradée?**
```
A: Vérifier:
- Health checks pas trop lents
- Logging level approprié
- Redis pas surchargé
```

## 📞 Support

- **Issues**: GitHub Issues
- **Discussions**: GitHub Discussions
- **Docs**: [Documentation Complète](./Documentation/INDEX.md)

## 🚀 Prochaines Étapes

1. ✅ Lire cette page
2. ✅ Lire [README.md](./README.md)
3. ✅ Consulter [Documentation/INDEX.md](./Documentation/INDEX.md)
4. ✅ Exécuter les tests
5. ✅ Implémenter votre première feature

---

**Besoin d'aide?** Consulter le [Documentation/INDEX.md](./Documentation/INDEX.md) pour une navigation complète.
