# 🔴 Redis Cache

## 📌 Vue d'ensemble

Le module Redis fournit une solution de cache distribuée pour améliorer les performances de l'application. Il inclut une gestion automatique des connexions, des mécanismes de failover, et l'intégration avec les health checks.

## 🏗️ Architecture

```mermaid
graph TB
    App["Application"]
    Service["RedisService"]
    Multiplexer["ConnectionMultiplexer"]
    
    Get["Get<T>"]
    Set["Set<T>"]
    Remove["Remove"]
    Exists["Exists"]
    
    Redis["Redis Server"]
    
    App --> Service
    Service --> Get
    Service --> Set
    Service --> Remove
    Service --> Exists
    
    Get --> Multiplexer
    Set --> Multiplexer
    Remove --> Multiplexer
    Exists --> Multiplexer
    
    Multiplexer --> Redis
    
    style App fill:#4A90E2
    style Service fill:#7ED321
    style Multiplexer fill:#F5A623
    style Redis fill:#50E3C2
```

## 🔑 Composants Clés

### 1. **RedisService**
Service principal pour interagir avec Redis.

```csharp
public interface IRedisService
{
    // Récupérer une valeur en cache
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    
    // Stocker une valeur en cache
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, 
                     CancellationToken ct = default);
    
    // Supprimer une clé
    Task RemoveAsync(string key, CancellationToken ct = default);
    
    // Vérifier l'existence d'une clé
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    
    // Récupérer toutes les clés
    Task<IEnumerable<string>> GetKeysAsync(string pattern, 
                                           CancellationToken ct = default);
    
    // Obtenir la durée d'expiration
    Task<TimeSpan?> GetExpirationAsync(string key, CancellationToken ct = default);
}
```

### 2. **RedisConnectionOptions**
Configuration de la connexion Redis.

```csharp
public class RedisConnectionOptions
{
    public string ConnectionString { get; set; }
    public bool Enabled { get; set; }
    public int Database { get; set; }
    public TimeSpan ConnectTimeout { get; set; }
    public TimeSpan DefaultExpiration { get; set; }
}
```

### 3. **RedisHealthCheck**
Vérifie la santé de la connexion Redis (voir [HealthChecks.md](./HealthChecks.md)).

## 🚀 Configuration

### Dans Program.cs

```csharp
// Enregistrer Redis
builder.Services.AddRedis(builder.Configuration);

// Ou avec configuration personnalisée
builder.Services.AddRedis(options =>
{
    options.Enabled = true;
    options.ConnectionString = "localhost:6379,password=admin,abortConnect=false";
    options.Database = 0;
    options.DefaultExpiration = TimeSpan.FromHours(1);
});
```

### appsettings.json

```json
{
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379,password=admin,abortConnect=false",
    "Database": 0,
    "DefaultExpiration": "01:00:00"
  },
  "HealthChecks": {
    "Redis": {
      "Enabled": true,
      "Timeout": "5s"
    }
  }
}
```

### appsettings.Localhost.secrets.json (Développement)

```json
{
  "Redis": {
    "ConnectionString": "localhost:6382,password=admin,abortConnect=false"
  }
}
```

## 💡 Exemples d'Utilisation

### 1. Mise en Cache Simple

```csharp
public class UserService
{
    private readonly IRedisService _redisService;
    private readonly IUserRepository _userRepository;
    
    public UserService(IRedisService redisService, IUserRepository userRepository)
    {
        _redisService = redisService;
        _userRepository = userRepository;
    }
    
    public async Task<User> GetUserAsync(string userId, CancellationToken ct)
    {
        // Essayer de récupérer du cache
        var cachedUser = await _redisService.GetAsync<User>($"user:{userId}", ct);
        if (cachedUser != null)
            return cachedUser;
        
        // Récupérer de la base de données
        var user = await _userRepository.GetByIdAsync(userId, ct);
        
        // Stocker en cache (1 heure)
        if (user != null)
        {
            await _redisService.SetAsync(
                $"user:{userId}",
                user,
                TimeSpan.FromHours(1),
                ct);
        }
        
        return user;
    }
}
```

### 2. Cache avec Invalidation

```csharp
public class UserUpdateService
{
    private readonly IRedisService _redisService;
    private readonly IUserRepository _userRepository;
    
    public async Task UpdateUserAsync(string userId, UserUpdateDto dto, CancellationToken ct)
    {
        // Mettre à jour la base de données
        var user = await _userRepository.UpdateAsync(userId, dto, ct);
        
        // Invalider le cache
        await _redisService.RemoveAsync($"user:{userId}", ct);
        
        // Optionnel: Pré-remplir le cache avec la nouvelle valeur
        await _redisService.SetAsync(
            $"user:{userId}",
            user,
            TimeSpan.FromHours(1),
            ct);
        
        return user;
    }
}
```

### 3. Cache de Listes

```csharp
public class ProductService
{
    private readonly IRedisService _redisService;
    private readonly IProductRepository _productRepository;
    
    public async Task<IEnumerable<Product>> GetProductsByCategoryAsync(
        string category,
        CancellationToken ct)
    {
        var cacheKey = $"products:category:{category}";
        
        // Vérifier le cache
        var cached = await _redisService.GetAsync<List<Product>>(cacheKey, ct);
        if (cached != null)
            return cached;
        
        // Récupérer de la base de données
        var products = await _productRepository
            .GetByCategoryAsync(category, ct);
        
        var productList = products.ToList();
        
        // Mettre en cache
        await _redisService.SetAsync(
            cacheKey,
            productList,
            TimeSpan.FromMinutes(30),
            ct);
        
        return productList;
    }
}
```

### 4. Nettoyage par Pattern

```csharp
public class CacheInvalidationService
{
    private readonly IRedisService _redisService;
    
    public async Task InvalidateCategoryAsync(string category, CancellationToken ct)
    {
        // Récupérer toutes les clés correspondant au pattern
        var keys = await _redisService.GetKeysAsync($"products:category:{category}:*", ct);
        
        // Supprimer toutes les clés
        foreach (var key in keys)
        {
            await _redisService.RemoveAsync(key, ct);
        }
    }
}
```

### 5. Session Utilisateur en Cache

```csharp
public class SessionService
{
    private readonly IRedisService _redisService;
    
    public async Task CreateSessionAsync(string userId, UserSession session, CancellationToken ct)
    {
        var key = $"session:{session.Id}";
        var expiration = TimeSpan.FromDays(1);
        
        await _redisService.SetAsync(key, session, expiration, ct);
    }
    
    public async Task<UserSession?> GetSessionAsync(string sessionId, CancellationToken ct)
    {
        return await _redisService.GetAsync<UserSession>($"session:{sessionId}", ct);
    }
    
    public async Task InvalidateSessionAsync(string sessionId, CancellationToken ct)
    {
        await _redisService.RemoveAsync($"session:{sessionId}", ct);
    }
}
```

## 🎯 Stratégies de Mise en Cache

### Cache-Aside Pattern (Lazy Loading)

```csharp
public async Task<Data> GetDataAsync(string id, CancellationToken ct)
{
    // 1. Chercher en cache
    var cached = await _redisService.GetAsync<Data>($"data:{id}", ct);
    if (cached != null)
        return cached;
    
    // 2. Chercher en DB
    var data = await _db.GetAsync(id, ct);
    
    // 3. Remplir le cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
    
    return data;
}
```

### Write-Through Pattern

```csharp
public async Task SaveDataAsync(string id, Data data, CancellationToken ct)
{
    // 1. Écrire en DB
    await _db.SaveAsync(id, data, ct);
    
    // 2. Mettre à jour le cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
}
```

### Write-Behind Pattern

```csharp
public async Task SaveDataAsync(string id, Data data, CancellationToken ct)
{
    // 1. Écrire en cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
    
    // 2. Enqueuer la sauvegarde en DB (asynchrone)
    await _backgroundJobClient.EnqueueAsync<SaveDataJob>(
        x => x.ExecuteAsync(id, data, CancellationToken.None));
}
```

## 📊 Telemetry

### Métriques Disponibles

```
redis_cache_hits_total{operation="get"} 1234
redis_cache_misses_total{operation="get"} 56
redis_cache_set_total{operation="set"} 890
redis_cache_delete_total{operation="delete"} 23
redis_cache_duration_ms{operation="get"} 2.5
```

### Logs

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Redis cache hit",
  "properties": {
    "key": "user:123",
    "operation": "get",
    "duration_ms": 2.5,
    "cacheHit": true
  }
}
```

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ Stockage de gros objets | ✅ Limiter à 1-5 MB, compresser si nécessaire |
| ❌ Pas d'expiration (TTL) | ✅ Toujours définir un TTL par défaut |
| ❌ Incohérence cache/DB | ✅ Implémenter une stratégie d'invalidation claire |
| ❌ Pas de gestion d'erreur Redis | ✅ Utiliser abortConnect=false et graceful degradation |
| ❌ Surcharger Redis | ✅ Monitorer la mémoire avec le health check |

## 🧪 Tests

```bash
# Tests Redis Health Checks
dotnet test --filter "RedisHealthCheckTests"

# Tous les tests
dotnet test
```

## 🔧 Troubleshooting

### Connexion Refusée

```
Error connecting right now. To allow this multiplexer to continue retrying 
until it's able to connect, use abortConnect=false in your connection string
```

**Solution**: Vérifier que Redis est en cours d'exécution et accessible.

```bash
# Vérifier la connexion
redis-cli -h localhost -p 6382 -a admin PING
# Résultat: PONG
```

### Timeout Santé

```
Redis health check timed out after 500ms
```

**Solution**: Redis est probablement surchargé ou lent. Vérifier:
- État de santé: `redis-cli INFO`
- Mémoire utilisée: `redis-cli INFO memory`
- Clients connectés: `redis-cli INFO clients`

### Dégradation des Performances

**Solution**: 
1. Monitorer les miss rate du cache
2. Augmenter le TTL si approprié
3. Vérifier la taille des valeurs en cache
4. Utiliser la compression pour les gros objets

## 🔗 Ressources Associées

- [RedisService.cs](../Redis/RedisService.cs)
- [RedisConnectionOptions.cs](../Redis/RedisConnectionOptions.cs)
- [RedisHealthCheck.cs](../Health/RedisHealthCheck.cs)
- [HealthChecks.md](./HealthChecks.md)

## 📚 Références

- [StackExchange.Redis Documentation](https://stackexchange.github.io/StackExchange.Redis/)
- [Redis Documentation](https://redis.io/documentation)
- [Redis Caching Patterns](https://redis.io/topics/caching)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
