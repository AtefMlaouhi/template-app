using StackExchange.Redis;

namespace Egma.Technical.Redis;

/// <summary>
/// Redis service implementation providing cache operations.
/// </summary>
internal sealed class RedisService : IRedisService
{
    private readonly IConnectionMultiplexer _connection;
    private readonly RedisConnectionOptions _options;

    public IConnectionMultiplexer Connection => _connection;

    public RedisService(IConnectionMultiplexer connection, RedisConnectionOptions options)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        
        var database = _connection.GetDatabase();
        var value = await database.StringGetAsync(key).WaitAsync(cancellationToken);
        return value.IsNull ? null : value.ToString();
    }

    public async Task SetAsync(string key, string value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);

        var database = _connection.GetDatabase();
        var ttl = expiration ?? TimeSpan.FromSeconds(_options.DefaultExpirationSeconds);
        await database.StringSetAsync(key, value, ttl).WaitAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var database = _connection.GetDatabase();
        return await database.KeyDeleteAsync(key).WaitAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var database = _connection.GetDatabase();
        return await database.KeyExistsAsync(key).WaitAsync(cancellationToken);
    }

    public async Task<long> IncrementAsync(string key, long value = 1, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var database = _connection.GetDatabase();
        return await database.StringIncrementAsync(key, value).WaitAsync(cancellationToken);
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var database = _connection.GetDatabase();
        var ttl = await database.KeyTimeToLiveAsync(key).WaitAsync(cancellationToken);
        return ttl.HasValue && ttl != TimeSpan.FromMilliseconds(-1) ? ttl : null;
    }
}
