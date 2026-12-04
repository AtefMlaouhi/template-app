# Redis Integration

## Configuration

### appsettings.json

Add a `Redis` section to your appsettings:

```json
{
  "Redis": {
    "ConnectionString": "localhost:6379",
    "Enabled": true,
    "HealthCheckName": "redis",
    "DefaultExpirationSeconds": 3600
  }
}
```

**Configuration options:**

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `ConnectionString` | string | Required | Redis connection string (format: `host:port` or `host:port,password=pwd`) |
| `Enabled` | bool | true | Enable/disable Redis connection and service registration |
| `HealthCheckName` | string | redis | Name of the health check endpoint |
| `DefaultExpirationSeconds` | int | 3600 | Default TTL for cached values (seconds) |

## Registration

### In Program.cs

```csharp
using Egma.Technical.Redis;

var builder = WebApplication.CreateBuilder(args);

// Register Redis services from configuration
builder.Services.AddRedis(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");
app.Run();
```

### Manual Registration

Alternatively, register Redis with explicit options:

```csharp
var options = new RedisConnectionOptions
{
    ConnectionString = "localhost:6379",
    Enabled = true,
    HealthCheckName = "cache",
    DefaultExpirationSeconds = 7200
};

builder.Services.AddRedis(options);
```

## Usage

Inject `IRedisService` into your services or controllers:

```csharp
using Egma.Technical.Redis;

public class CacheService
{
    private readonly IRedisService _redis;

    public CacheService(IRedisService redis)
    {
        _redis = redis;
    }

    public async Task<string?> GetCachedValueAsync(string key)
    {
        return await _redis.GetAsync(key);
    }

    public async Task SetCacheAsync(string key, string value, TimeSpan? ttl = null)
    {
        await _redis.SetAsync(key, value, ttl);
    }

    public async Task<bool> RemoveFromCacheAsync(string key)
    {
        return await _redis.DeleteAsync(key);
    }

    public async Task<bool> ExistsAsync(string key)
    {
        return await _redis.ExistsAsync(key);
    }

    public async Task<long> IncrementCounterAsync(string key, long value = 1)
    {
        return await _redis.IncrementAsync(key, value);
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(string key)
    {
        return await _redis.GetTimeToLiveAsync(key);
    }
}
```

## API Reference

### IRedisService

#### GetAsync(key, cancellationToken)

Retrieves a string value from Redis.

```csharp
var value = await _redis.GetAsync("user:123");
// Returns: "John Doe" or null
```

#### SetAsync(key, value, expiration, cancellationToken)

Sets a string value with optional expiration.

```csharp
// Use default expiration (3600 seconds)
await _redis.SetAsync("user:123", "John Doe");

// Set custom expiration
await _redis.SetAsync("otp:123", "654321", TimeSpan.FromMinutes(5));
```

#### DeleteAsync(key, cancellationToken)

Deletes a key from Redis.

```csharp
bool deleted = await _redis.DeleteAsync("user:123");
// Returns: true if deleted, false if key didn't exist
```

#### ExistsAsync(key, cancellationToken)

Checks if a key exists.

```csharp
bool exists = await _redis.ExistsAsync("user:123");
```

#### IncrementAsync(key, value, cancellationToken)

Increments an integer value (default: 1).

```csharp
long newCount = await _redis.IncrementAsync("visits:homepage");
// newCount: 1, 2, 3, ...

long newCount = await _redis.IncrementAsync("score:player:1", 10);
// Increment by custom value
```

#### GetTimeToLiveAsync(key, cancellationToken)

Gets the time remaining until expiration.

```csharp
var ttl = await _redis.GetTimeToLiveAsync("otp:123");
if (ttl.HasValue)
{
    Console.WriteLine($"Expires in {ttl.Value.TotalSeconds} seconds");
}
else
{
    Console.WriteLine("Key doesn't exist or has no expiration");
}
```

#### Connection Property

Access the underlying `IConnectionMultiplexer` for advanced operations:

```csharp
var db = _redis.Connection.GetDatabase();
var server = _redis.Connection.GetServer(_redis.Connection.GetEndPoints().First());
```

## Health Checks

Redis health check is automatically registered when `Enabled: true`:

```bash
curl http://localhost:5000/health
```

Response includes Redis status (Healthy/Unhealthy).

## Error Handling

All methods propagate:
- `ArgumentNullException` for null keys
- `ArgumentException` for empty/whitespace keys
- `OperationCanceledException` for cancellation
- Other `Exception` types from Redis server

```csharp
try
{
    await _redis.GetAsync(null); // Throws ArgumentNullException
}
catch (ArgumentNullException ex)
{
    // Handle invalid key
}
catch (OperationCanceledException)
{
    // Handle cancellation
}
```

## Performance Tips

1. **Reuse IRedisService**: Register as singleton, don't create new instances
2. **Use Cancellation Tokens**: Pass `CancellationToken` to respect application shutdown
3. **Set Appropriate TTL**: Use `DefaultExpirationSeconds` or custom expiration based on data freshness requirements
4. **Connection String**: Use connection pooling (StackExchange.Redis defaults to pooling)
5. **Testing**: Mock `IRedisService` using NSubstitute or similar testing libraries

## Troubleshooting

### Redis not reachable

```
Egma.Technical.Health.RedisHealthCheck: Redis is unavailable.
```

**Solution:** Check connection string and ensure Redis server is running

### Commands timing out

**Solution:** Check Redis server performance, consider increasing command timeout in connection string

### High memory usage

**Solution:** Review `DefaultExpirationSeconds` and manually delete unused keys with `DeleteAsync()`
