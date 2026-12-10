namespace Egma.Technical.ExternalServices;

internal sealed class CachedToken(string token, DateTimeOffset refreshAt)
{
    public string Token { get; } = token;
    public DateTimeOffset RefreshAt { get; } = refreshAt;
}
