namespace Egma.Technical.Redis;

public class RedisConnectionOptions
{
    public required string ConnectionString { get; set; }

    public bool Enabled { get; set; } = true;

    public string HealthCheckName { get; set; } = "redis";

    public int DefaultExpirationSeconds { get; set; } = 3600;
}
