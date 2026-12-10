namespace Egma.Technical.ExternalServices;

internal sealed class TokenRequest(
    Uri tokenUrl,
    string grantType,
    string clientId,
    string clientSecret,
    string? scope,
    string? username,
    string? password)
{
    public Uri TokenUrl { get; } = tokenUrl;
    public string GrantType { get; } = grantType;
    public string ClientId { get; } = clientId;
    public string ClientSecret { get; } = clientSecret;
    public string? Scope { get; } = scope;
    public string? Username { get; } = username;
    public string? Password { get; } = password;
}
