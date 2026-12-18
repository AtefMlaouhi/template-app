using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;

namespace Egma.Technical.ExternalServices;

using Abstractions.ExternalServices;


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

            return await RequestAndCacheTokenAsync(
                httpClientName, request, cacheKey, cancellationToken);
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

    private async Task<ErrorOr<string>> RequestAndCacheTokenAsync(
        string httpClientName,
        TokenRequest request,
        object cacheKey,
        CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, string>
        {
            ["grant_type"] = request.GrantType
        };
        if (!request.UseBasicAuthentication)
        {
            body["client_id"] = request.ClientId;
            body["client_secret"] = request.ClientSecret;
        }
        if (!string.IsNullOrWhiteSpace(request.Scope))
            body["scope"] = request.Scope;

        using var client = httpClientFactory.CreateClient(httpClientName);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, request.TokenUrl)
        {
            Content = new FormUrlEncodedContent(body)
        };
        if (request.UseBasicAuthentication)
            httpRequest.Headers.Authorization = CreateBasicAuthorizationHeader(request);

        var requestedAt = timeProvider.GetUtcNow();
        using var response = await client.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return Error.Failure("OAuth2.TokenRequestFailed", $"The OAuth2 server answered {(int)response.StatusCode}.");
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
            return Error.Failure("OAuth2.InvalidTokenResponse", "The OAuth2 token response does not contain an access_token.");

        return GetExpiration(token, requestedAt)
            .Then<string>(expiresAt => CacheToken(token, expiresAt, cacheKey));
    }

    private static AuthenticationHeaderValue CreateBasicAuthorizationHeader(TokenRequest request)
    {
        var password = new NetworkCredential(string.Empty, request.ClientSecret).Password;
        var encodedId = WebUtility.UrlEncode(request.ClientId);
        var encodedPassword = WebUtility.UrlEncode(password);
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{encodedId}:{encodedPassword}"));
        return new AuthenticationHeaderValue("Basic", basic);
    }

    private ErrorOr<string> CacheToken(TokenResponse token, DateTimeOffset expiresAt, object cacheKey)
    {
        var now = timeProvider.GetUtcNow();
        if (expiresAt <= now)
            return Error.Failure("OAuth2.ExpiredToken", "The OAuth2 server returned an expired access token.");

        var refreshAt = expiresAt - RefreshMargin;
        if (refreshAt > now)
            cache.Set(cacheKey, new CachedToken(token.AccessToken, refreshAt), refreshAt - now);

        return token.AccessToken;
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
        if (grantType != "client_credentials")
            return Error.Validation("OAuth2.InvalidGrantType", "OAuth2 grant_type must be client_credentials.");

        var clientId = configuration["clientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return Error.Validation("OAuth2.InvalidClientId", "OAuth2 clientId is required.");
        var clientSecret = configuration["clientSecret"];
        if (string.IsNullOrWhiteSpace(clientSecret))
            return Error.Validation("OAuth2.InvalidClientSecret", "OAuth2 clientSecret is required.");

        var useBasicAuthenticationValue = configuration["useBasicAuthentication"];
        var useBasicAuthentication = false;
        if (useBasicAuthenticationValue is not null
            && !bool.TryParse(useBasicAuthenticationValue, out useBasicAuthentication))
            return Error.Validation("OAuth2.InvalidBasicAuthentication", "OAuth2 useBasicAuthentication must be true or false.");

        return new TokenRequest(
            uri,
            grantType,
            clientId,
            clientSecret,
            configuration["scope"],
            useBasicAuthentication);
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
