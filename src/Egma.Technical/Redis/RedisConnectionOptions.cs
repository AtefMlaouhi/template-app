namespace Egma.Technical.Redis;

/// <summary>
/// Redis connection options configured from appsettings.
/// </summary>
public class RedisConnectionOptions
{
    /// <summary>
    /// Gets or sets the connection string for Redis.
    /// Format: "host:port[,host:port]" or "host:port[,host:port],password=pwd"
    /// </summary>
    public required string ConnectionString { get; set; }

    /// <summary>
    /// Gets or sets whether to enable Redis connection.
    /// Default: true
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the name for the health check.
    /// Default: "redis"
    /// </summary>
    public string HealthCheckName { get; set; } = "redis";

    /// <summary>
    /// Gets or sets the default cache expiration in seconds.
    /// Default: 3600 (1 hour)
    /// </summary>
    public int DefaultExpirationSeconds { get; set; } = 3600;
}
