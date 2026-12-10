# 🔴 Redis Cache

## 📌 Overview

The Redis module provides a distributed cache solution to improve application performance. It includes automatic connection management, failover mechanisms, and integration with health checks.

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

## 🔑 Key Components

### 1. **RedisService**
Main service for interacting with Redis.

```csharp
public interface IRedisService
{
    // Retrieve a value from cache
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    
    // Store a value in cache
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, 
                     CancellationToken ct = default);
    
    // Delete a key
    Task RemoveAsync(string key, CancellationToken ct = default);
    
    // Check key existence
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    
    // Get all keys
    Task<IEnumerable<string>> GetKeysAsync(string pattern, 
                                           CancellationToken ct = default);
    
    // Get expiration duration
    Task<TimeSpan?> GetExpirationAsync(string key, CancellationToken ct = default);
}
```

### 2. **RedisConnectionOptions**
Redis connection configuration.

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
Verifies Redis connection health (see [HealthChecks.md](./HealthChecks.md)).

## 🚀 Configuration

### HybridCache

The technical package provides opt-in HybridCache registration. It does not
replace `IRedisService` or register a distributed cache unless requested.

```csharp
using Egma.Technical.Redis;

builder.Services.AddTechnicalHybridCache(builder.Configuration);
```

For example:

```json
{
  "HybridCache": {
    "UseRedis": true,
    "RedisInstanceName": "my-service:",
    "MaximumKeyLength": 512,
    "MaximumPayloadBytes": 1048576,
    "Expiration": "00:30:00",
    "LocalCacheExpiration": "00:05:00"
  },
  "Redis": {
    "ConnectionString": "localhost:6379"
  }
}
```

`UseRedis` defaults to `false`. When enabled, the existing
`Redis:ConnectionString` is required; credentials should come from a secret
store. This creates a separate Redis cache connection and does not depend on
`Redis:Enabled` or `AddRedis`. `RedisInstanceName` is an optional prefix; use
the same prefix across instances sharing data and distinct prefixes between
applications. Configuring `UseRedis` when an `IDistributedCache` is already
registered is an error. When `UseRedis` is false, any separately registered
`IDistributedCache` is used as L2; without one, only local memory is used.

The other settings are optional and use HybridCache defaults when omitted.
Durations use .NET `TimeSpan` format. Configured limits and durations must be
positive. The returned builder also supports HybridCache serializer registration.

Inject `Microsoft.Extensions.Caching.Hybrid.HybridCache` and use
`GetOrCreateAsync`, `SetAsync`, `RemoveAsync` and `RemoveByTagAsync` directly:

```csharp
var value = await cache.GetOrCreateAsync(
    $"item:{itemId}",
    async token => await repository.GetAsync(itemId, token),
    tags: ["items"],
    cancellationToken: cancellationToken);

await cache.RemoveByTagAsync("items", cancellationToken);
```

Use unambiguous keys that include tenant and authorization boundaries where
appropriate. Concurrent factory calls for a key are coalesced within one
HybridCache instance, not across servers. Tag invalidation is logical; data
remains in storage until expiration. Invalidating a key or tag does not
immediately clear local caches on other servers, so choose local expiration
according to the application's consistency requirements.

### Decorating a repository

`HybridCachedRepository<TRepository>` is an optional base class for explicit
decorators. Each application chooses which reads are cached, their keys, tags
and lifetimes, and when committed writes invalidate them. Register the cache and
decorate the repository interface with Scrutor:

```csharp
services.AddTechnicalHybridCache(configuration);
services.AddScoped<ItemReadRepository>();
services.AddScoped<IItemReadRepository>(sp => sp.GetRequiredService<ItemReadRepository>());
services.Decorate<IItemReadRepository, CachedItemReadRepository>();
```

The template's `CachedItemReadRepository` derives from
`HybridCachedRepository<IItemReadRepository>`. Its `GetAllAsync` uses
`GetOrCreateAsync` with a stable key, an item tag and the supplied cancellation
token. The factory creates its own DI scope and resolves the undecorated
`ItemReadRepository`. The cached array contains immutable serializable models;
the returned collection is read-only.

For decorators that also handle writes, forward write operations to `Inner`;
invalidate the relevant keys or tags only after the transaction commits
successfully. Failed cache invalidation after commit must be surfaced as a
post-commit failure: the database transaction has already committed.

Cache factories may outlive the requesting scope when concurrent callers share
the operation. Use an independently owned DI scope for scoped dependencies and
do not capture request-scoped state. Include tenant and authorization boundaries
in cache keys when applicable. Data written outside the decorated unit of work
is not automatically invalidated; external writers need their own invalidation
or a suitably short expiration. Concurrent reads and writes and other instances'
local caches can temporarily serve stale data.

The template's opt-in example caches the item list as read models. Set
`HybridCache:Items:Enabled` to `true` to enable it. `HybridCache:UseRedis`
separately selects Redis L2. Its unit-of-work decorator invalidates the item tag
after every successful commit; failed commits leave the cache untouched. The
template defaults to a five-minute cache expiration and a 30-second local
expiration. Other services retain HybridCache's defaults unless configured.

### In Program.cs

```csharp
// Register Redis
builder.Services.AddRedis(builder.Configuration);

// Or with custom configuration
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

### appsettings.Localhost.secrets.json (Development)

```json
{
  "Redis": {
    "ConnectionString": "localhost:6382,password=admin,abortConnect=false"
  }
}
```

## 💡 Usage Examples

### 1. Simple Caching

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
        // Try to get from cache
        var cachedUser = await _redisService.GetAsync<User>($"user:{userId}", ct);
        if (cachedUser != null)
            return cachedUser;
        
        // Get from database
        var user = await _userRepository.GetByIdAsync(userId, ct);
        
        // Store in cache (1 hour)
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

### 2. Cache with Invalidation

```csharp
public class UserUpdateService
{
    private readonly IRedisService _redisService;
    private readonly IUserRepository _userRepository;
    
    public async Task UpdateUserAsync(string userId, UserUpdateDto dto, CancellationToken ct)
    {
        // Update database
        var user = await _userRepository.UpdateAsync(userId, dto, ct);
        
        // Invalidate cache
        await _redisService.RemoveAsync($"user:{userId}", ct);
        
        // Optional: Pre-fill cache with new value
        await _redisService.SetAsync(
            $"user:{userId}",
            user,
            TimeSpan.FromHours(1),
            ct);
        
        return user;
    }
}
```

### 3. List Caching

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
        
        // Check cache
        var cached = await _redisService.GetAsync<List<Product>>(cacheKey, ct);
        if (cached != null)
            return cached;
        
        // Get from database
        var products = await _productRepository
            .GetByCategoryAsync(category, ct);
        
        var productList = products.ToList();
        
        // Store in cache
        await _redisService.SetAsync(
            cacheKey,
            productList,
            TimeSpan.FromMinutes(30),
            ct);
        
        return productList;
    }
}
```

### 4. Pattern-based Cleanup

```csharp
public class CacheInvalidationService
{
    private readonly IRedisService _redisService;
    
    public async Task InvalidateCategoryAsync(string category, CancellationToken ct)
    {
        // Get all keys matching the pattern
        var keys = await _redisService.GetKeysAsync($"products:category:{category}:*", ct);
        
        // Delete all keys
        foreach (var key in keys)
        {
            await _redisService.RemoveAsync(key, ct);
        }
    }
}
```

### 5. User Session Caching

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

## 🎯 Caching Strategies

### Cache-Aside Pattern (Lazy Loading)

```csharp
public async Task<Data> GetDataAsync(string id, CancellationToken ct)
{
    // 1. Check cache
    var cached = await _redisService.GetAsync<Data>($"data:{id}", ct);
    if (cached != null)
        return cached;
    
    // 2. Check DB
    var data = await _db.GetAsync(id, ct);
    
    // 3. Fill cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
    
    return data;
}
```

### Write-Through Pattern

```csharp
public async Task SaveDataAsync(string id, Data data, CancellationToken ct)
{
    // 1. Write to DB
    await _db.SaveAsync(id, data, ct);
    
    // 2. Update cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
}
```

### Write-Behind Pattern

```csharp
public async Task SaveDataAsync(string id, Data data, CancellationToken ct)
{
    // 1. Write to cache
    await _redisService.SetAsync($"data:{id}", data, TimeSpan.FromHours(1), ct);
    
    // 2. Queue DB save (asynchronous)
    await _backgroundJobClient.EnqueueAsync<SaveDataJob>(
        x => x.ExecuteAsync(id, data, CancellationToken.None));
}
```

## 📊 Telemetry

### Available Metrics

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

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ Storing large objects | ✅ Limit to 1-5 MB, compress if needed |
| ❌ No expiration (TTL) | ✅ Always set a default TTL |
| ❌ Cache/DB inconsistency | ✅ Implement clear invalidation strategy |
| ❌ No Redis error handling | ✅ Use abortConnect=false and graceful degradation |
| ❌ Overloading Redis | ✅ Monitor memory with health check |

## 🧪 Tests

```bash
# Redis Health Check tests
dotnet test --filter "RedisHealthCheckTests"

# All tests
dotnet test
```

## 🔧 Troubleshooting

### Connection Refused

```
Error connecting right now. To allow this multiplexer to continue retrying 
until it's able to connect, use abortConnect=false in your connection string
```

**Solution**: Verify that Redis is running and accessible.

```bash
# Check connection
redis-cli -h localhost -p 6382 -a admin PING
# Result: PONG
```

### Health Check Timeout

```
Redis health check timed out after 500ms
```

**Solution**: Redis is probably overloaded or slow. Check:
- Health status: `redis-cli INFO`
- Memory used: `redis-cli INFO memory`
- Connected clients: `redis-cli INFO clients`

### Performance Degradation

**Solution**: 
1. Monitor cache miss rate
2. Increase TTL if appropriate
3. Check size of cached values
4. Use compression for large objects

## 🔗 Associated Resources

- [RedisService.cs](../Redis/RedisService.cs)
- [RedisConnectionOptions.cs](../Redis/RedisConnectionOptions.cs)
- [RedisHealthCheck.cs](../Health/RedisHealthCheck.cs)
- [HealthChecks.md](./HealthChecks.md)

## 📚 References

- [StackExchange.Redis Documentation](https://stackexchange.github.io/StackExchange.Redis/)
- [Redis Documentation](https://redis.io/documentation)
- [Redis Caching Patterns](https://redis.io/topics/caching)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
