using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Egma.Technical.Abstractions.ExternalServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;

namespace Egma.Technical.ExternalServices;

public sealed class AuthTokenRepository(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    TimeProvider timeProvider) : IAuthTokenRepository, IDisposable
{
    internal const string HttpClientName = "Egma.Technical.OAuth2";
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public async Task<ErrorOr<string>> GetAccessTokenAsync(
        IConfigurationSection configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        cancellationToken.ThrowIfCancellationRequested();
        var httpClientName = configuration["httpClientName"] ?? HttpClientName;
        if (string.IsNullOrWhiteSpace(httpClientName))
            return Error.Validation("OAuth2.InvalidHttpClientName", "OAuth2 httpClientName cannot be empty or whitespace.");
        return await ReadRequest(configuration)
            .ThenAsync(request => GetOrRefreshTokenAsync(httpClientName, request, cancellationToken));
    }

    private async Task<ErrorOr<string>> GetOrRefreshTokenAsync(
        string httpClientName,
        TokenRequest request,
        CancellationToken cancellationToken)
    {
        var cacheKey = (typeof(AuthTokenRepository), httpClientName,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request))));

        if (TryGetCachedToken(cacheKey, out var cachedToken))
            return cachedToken;

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (TryGetCachedToken(cacheKey, out cachedToken))
                return cachedToken;

            var body = new Dictionary<string, string>
            {
                ["grant_type"] = request.GrantType,
                ["client_id"] = request.ClientId,
                ["client_secret"] = request.ClientSecret
            };
            if (request.GrantType == "password")
            {
                body["username"] = request.Username!;
                body["password"] = request.Password!;
            }
            if (!string.IsNullOrWhiteSpace(request.Scope))
                body["scope"] = request.Scope;

            using var client = httpClientFactory.CreateClient(httpClientName);
            using var content = new FormUrlEncodedContent(body);
            var requestedAt = timeProvider.GetUtcNow();
            using var response = await client.PostAsync(request.TokenUrl, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return Error.Failure("OAuth2.TokenRequestFailed", $"The OAuth2 server answered {(int)response.StatusCode}.");
            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
            if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
                return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 token response does not contain an access_token.");

            return GetExpiration(token, requestedAt).Then<string>(expiresAt =>
            {
                var now = timeProvider.GetUtcNow();
                if (expiresAt <= now)
                    return Error.Failure("OAuth2.ExpiredToken", "The OAuth2 server returned an expired access token.");

                var refreshAt = expiresAt - RefreshMargin;
                if (refreshAt > now)
                    cache.Set(cacheKey, new CachedToken(token.AccessToken, refreshAt), refreshAt - now);

                return token.AccessToken;
            });
        }
        catch (HttpRequestException)
        {
            return Error.Failure("OAuth2.Unavailable", "The OAuth2 server cannot be reached.");
        }
        catch (JsonException)
        {
            return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 server returned invalid JSON.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Error.Failure("OAuth2.Timeout", "The OAuth2 token request timed out.");
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void Dispose() => _refreshLock.Dispose();

    private bool TryGetCachedToken(object key, out string token)
    {
        if (cache.TryGetValue<CachedToken>(key, out var entry)
            && entry is not null
            && timeProvider.GetUtcNow() < entry.RefreshAt)
        {
            token = entry.Token;
            return true;
        }

        token = string.Empty;
        return false;
    }

    private static ErrorOr<TokenRequest> ReadRequest(IConfigurationSection configuration)
    {
        var tokenUrl = configuration["tokenUrl"];
        if (!Uri.TryCreate(tokenUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return Error.Validation("OAuth2.InvalidTokenUrl", "OAuth2 tokenUrl must be an absolute HTTP or HTTPS URL.");

        var grantType = configuration["grant_type"]?.Trim();
        grantType = string.IsNullOrEmpty(grantType) ? "client_credentials" : grantType.ToLowerInvariant();
        if (grantType is not ("client_credentials" or "password"))
            return Error.Validation("OAuth2.InvalidGrantType", "OAuth2 grant_type must be client_credentials or password.");

        var clientId = configuration["clientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return Error.Validation("OAuth2.InvalidClientId", "OAuth2 clientId is required.");
        var clientSecret = configuration["clientSecret"];
        if (string.IsNullOrWhiteSpace(clientSecret))
            return Error.Validation("OAuth2.InvalidClientSecret", "OAuth2 clientSecret is required.");
        var username = grantType == "password" ? configuration["username"] : null;
        var password = grantType == "password" ? configuration["password"] : null;
        if (grantType == "password")
        {
            if (string.IsNullOrWhiteSpace(username))
                return Error.Validation("OAuth2.InvalidUsername", "OAuth2 username is required for the password grant.");
            if (string.IsNullOrWhiteSpace(password))
                return Error.Validation("OAuth2.InvalidPassword", "OAuth2 password is required for the password grant.");
        }

        return new TokenRequest(
            uri,
            grantType,
            clientId,
            clientSecret,
            configuration["scope"],
            username,
            password);
    }

    private static ErrorOr<DateTimeOffset> GetExpiration(TokenResponse response, DateTimeOffset requestedAt)
    {
        if (response.ExpiresIn is { } seconds)
        {
            if (seconds <= 0 || seconds > (DateTimeOffset.MaxValue - requestedAt).TotalSeconds)
                return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 token response contains an invalid expires_in.");
            return requestedAt.AddSeconds(seconds);
        }

        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(response.AccessToken))
            return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 token response must include expires_in for an opaque access token.");

        try
        {
            var jwt = handler.ReadJwtToken(response.AccessToken);
            if (jwt.ValidTo == DateTime.MinValue)
                return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 access token does not contain an expiration.");
            return new DateTimeOffset(jwt.ValidTo);
        }
        catch (Exception exception) when (exception is ArgumentException or SecurityTokenException or FormatException or OverflowException)
        {
            return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 access token contains an invalid expiration or JWT payload.");
        }
    }
}
