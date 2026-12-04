using StackExchange.Redis;

namespace Egma.Technical.Redis;

/// <summary>
/// Service for interacting with Redis cache and data store.
/// Provides high-level operations on top of IConnectionMultiplexer.
/// </summary>
public interface IRedisService
{
    /// <summary>
    /// Gets the underlying Redis connection multiplexer.
    /// Use for advanced operations not covered by this service.
    /// </summary>
    IConnectionMultiplexer Connection { get; }

    /// <summary>
    /// Gets a value from Redis by key.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The value or null if key doesn't exist</returns>
    Task<string?> GetAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a value in Redis with optional expiration.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="value">The value to cache</param>
    /// <param name="expiration">Time to live; uses DefaultExpirationSeconds if null</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task SetAsync(string key, string value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a key from Redis.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if key was deleted; false if it didn't exist</returns>
    Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a key exists in Redis.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if key exists; false otherwise</returns>
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Increments an integer value in Redis.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="value">The amount to increment by (default: 1)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The new value after increment</returns>
    Task<long> IncrementAsync(string key, long value = 1, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the time to live (TTL) for a key in Redis.
    /// </summary>
    /// <param name="key">The cache key</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>TimeSpan remaining until expiration, or null if key doesn't exist or has no expiration</returns>
    Task<TimeSpan?> GetTimeToLiveAsync(string key, CancellationToken cancellationToken = default);
}
