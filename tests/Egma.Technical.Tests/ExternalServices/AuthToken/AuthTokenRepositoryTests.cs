using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.ExternalServices;
using ErrorOr;
using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Tests.ExternalServices;

public class AuthTokenRepositoryTests
{
    [Theory]
    [InlineData(null, "client_credentials", "https://identity.example/token")]
    [InlineData("client_credentials", "client_credentials", "https://identity.example/token")]
    [InlineData(" \t", "client_credentials", "http://localhost/token")]
    public async Task GetAccessTokenAsync_PostsConfiguredForm(string? grantType, string expectedGrant, string tokenUrl)
    {
        Dictionary<string, string>? form = null;
        using var provider = CreateProvider(new StubHandler(async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(tokenUrl, request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("application/x-www-form-urlencoded", request.Content!.Headers.ContentType!.MediaType);
            form = (await request.Content.ReadAsStringAsync(ct)).Split('&')
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1]));
            return TokenResponse("access-token");
        }));
        var configuration = Configuration(new()
        {
            ["tokenUrl"] = tokenUrl,
            ["grant_type"] = grantType,
            ["clientId"] = "client & id",
            ["clientSecret"] = "secret+value",
            ["username"] = "user@example.test",
            ["password"] = "password & value",
            ["scope"] = "read write"
        });

        var token = await Repository(provider).GetAccessTokenAsync(configuration);

        Assert.False(token.IsError);
        Assert.Equal("access-token", token.Value);
        Assert.NotNull(form);
        Assert.Equal(expectedGrant, form["grant_type"]);
        Assert.Equal("client & id", form["client_id"]);
        Assert.Equal("secret+value", form["client_secret"]);
        Assert.Equal("read write", form["scope"]);
        Assert.False(form.ContainsKey("username"));
        Assert.False(form.ContainsKey("password"));
    }

    [Fact]
    public async Task GetAccessTokenAsync_UsesBasicAuthorizationWithoutCredentialsInForm()
    {
        using var provider = CreateProvider(new StubHandler(async (request, ct) =>
        {
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes("client+%C3%A9:secret%2Bvalue")),
                request.Headers.Authorization?.Parameter);
            var form = (await request.Content!.ReadAsStringAsync(ct)).Split('&')
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1]));
            Assert.Equal("client_credentials", form["grant_type"]);
            Assert.Equal("read write", form["scope"]);
            Assert.False(form.ContainsKey("client_id"));
            Assert.False(form.ContainsKey("client_secret"));
            return TokenResponse("access-token");
        }));
        var configuration = Configuration(new()
        {
            ["clientId"] = "client \u00e9",
            ["clientSecret"] = "secret+value",
            ["scope"] = "read write",
            ["useBasicAuthentication"] = "true"
        });

        var result = await Repository(provider).GetAccessTokenAsync(configuration);

        Assert.False(result.IsError);
        Assert.Equal("access-token", result.Value);
    }

    [Theory]
    [InlineData(49999, 1)]
    [InlineData(50000, 2)]
    [InlineData(60000, 2)]
    public async Task GetAccessTokenAsync_RenewsExactlyTenSecondsBeforeExpiration(int elapsedMilliseconds, int expectedRequests)
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(TokenResponse($"token-{++requests}"))), clock);
        var repository = Repository(provider);
        var configuration = Configuration();
        Assert.Equal("token-1", (await repository.GetAccessTokenAsync(configuration)).Value);

        clock.Advance(TimeSpan.FromMilliseconds(elapsedMilliseconds));

        Assert.Equal($"token-{expectedRequests}", (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal(expectedRequests, requests);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task GetAccessTokenAsync_ConcurrentCallsAcrossScopesAcquireOnlyOneNewToken(bool renew, bool namedClient)
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        var block = !renew;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var provider = CreateProvider(new StubHandler(async (_, ct) =>
        {
            var number = Interlocked.Increment(ref requests);
            if (block)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(ct);
            }
            return TokenResponse($"token-{number}");
        }), clock, namedClient ? "Partner.OAuth2" : null);
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var firstRepository = Repository(firstScope.ServiceProvider);
        var secondRepository = Repository(secondScope.ServiceProvider);
        var configuration = Configuration(new()
        {
            ["httpClientName"] = namedClient ? "Partner.OAuth2" : null
        });
        if (renew)
        {
            await firstRepository.GetAccessTokenAsync(configuration);
            clock.Advance(TimeSpan.FromSeconds(50));
            block = true;
        }

        var first = firstRepository.GetAccessTokenAsync(configuration);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var waiting = Enumerable.Range(0, 20)
            .Select(_ => secondRepository.GetAccessTokenAsync(configuration)).ToArray();
        var expectedRequests = renew ? 2 : 1;
        Assert.Equal(expectedRequests, requests);
        release.SetResult();

        var tokens = await Task.WhenAll(waiting.Prepend(first)).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.All(tokens, token =>
        {
            Assert.False(token.IsError);
            Assert.Equal($"token-{expectedRequests}", token.Value);
        });
        Assert.Equal(expectedRequests, requests);
    }

    [Theory]
    [InlineData("tokenUrl", "https://other.example/token")]
    [InlineData("clientId", "other-client")]
    [InlineData("clientSecret", "rotated-secret")]
    [InlineData("scope", "other-scope")]
    [InlineData("useBasicAuthentication", "true")]
    public async Task GetAccessTokenAsync_IsolatesCacheByAuthenticationConfiguration(string key, string value)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(TokenResponse($"token-{++requests}"))));
        var repository = Repository(provider);
        var settings = new Dictionary<string, string?>
        {
            ["grant_type"] = "client_credentials"
        };
        Assert.Equal("token-1", (await repository.GetAccessTokenAsync(Configuration(settings))).Value);
        settings[key] = value;

        Assert.Equal("token-2", (await repository.GetAccessTokenAsync(Configuration(settings))).Value);
        Assert.Equal("token-2", (await repository.GetAccessTokenAsync(Configuration(settings))).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetAccessTokenAsync_ReturnsFailureInsteadOfStaleTokenAndAllowsRetry(HttpStatusCode statusCode)
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(++requests == 2
                ? new HttpResponseMessage(statusCode)
                : TokenResponse($"token-{requests}"))), clock);
        var repository = Repository(provider);
        var configuration = Configuration();
        await repository.GetAccessTokenAsync(configuration);
        clock.Advance(TimeSpan.FromSeconds(50));

        var result = await repository.GetAccessTokenAsync(configuration);

        AssertError(result, ErrorType.Failure, "OAuth2.TokenRequestFailed");
        Assert.Contains(((int)statusCode).ToString(), result.FirstError.Description);
        Assert.Equal("token-3", (await repository.GetAccessTokenAsync(configuration)).Value);
    }

    [Fact]
    public async Task GetAccessTokenAsync_CancellationDuringRequestReleasesRenewalLock()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        using var provider = CreateProvider(new StubHandler(async (_, ct) =>
        {
            if (++requests == 1)
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            return TokenResponse("recovered-token");
        }));
        using var cancellation = new CancellationTokenSource();
        var repository = Repository(provider);
        var request = repository.GetAccessTokenAsync(Configuration(), cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);

        Assert.Equal("recovered-token",
            (await repository.GetAccessTokenAsync(Configuration()).WaitAsync(TimeSpan.FromSeconds(5))).Value);
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_CancellationWhileWaitingDoesNotStartAnotherRequest()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        using var provider = CreateProvider(new StubHandler(async (_, ct) =>
        {
            Interlocked.Increment(ref requests);
            entered.SetResult();
            await release.Task.WaitAsync(ct);
            return TokenResponse("access-token");
        }));
        var repository = Repository(provider);
        var first = repository.GetAccessTokenAsync(Configuration());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource();
        var waiting = repository.GetAccessTokenAsync(Configuration(), cancellation.Token);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        release.SetResult();

        Assert.Equal("access-token", (await first.WaitAsync(TimeSpan.FromSeconds(5))).Value);
        Assert.Equal("access-token", (await repository.GetAccessTokenAsync(Configuration())).Value);
        Assert.Equal(1, requests);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"access_token\":\" \"}")]
    [InlineData("{\"access_token\":\"opaque-token\"}")]
    [InlineData("{\"access_token\":\"opaque-token\",\"expires_in\":0}")]
    [InlineData("{\"access_token\":\"opaque-token\",\"expires_in\":-1}")]
    [InlineData("{\"access_token\":\"opaque-token\",\"expires_in\":9223372036854775807}")]
    public async Task GetAccessTokenAsync_RejectsUnusableResponsesAndDoesNotCacheThem(string json)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) => Task.FromResult(
            ++requests == 1
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : TokenResponse("recovered-token"))));
        var repository = Repository(provider);

        var result = await repository.GetAccessTokenAsync(Configuration());

        AssertError(result, ErrorType.Failure, "OAuth2.InvalidTokenResponse");
        Assert.Equal("recovered-token", (await repository.GetAccessTokenAsync(Configuration())).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData("tokenUrl", null, "OAuth2.InvalidTokenUrl")]
    [InlineData("tokenUrl", "not-a-url", "OAuth2.InvalidTokenUrl")]
    [InlineData("tokenUrl", "ftp://identity.example/token", "OAuth2.InvalidTokenUrl")]
    [InlineData("clientId", " ", "OAuth2.InvalidClientId")]
    [InlineData("clientSecret", null, "OAuth2.InvalidClientSecret")]
    [InlineData("grant_type", "unsupported", "OAuth2.InvalidGrantType")]
    [InlineData("grant_type", "password", "OAuth2.InvalidGrantType")]
    [InlineData("useBasicAuthentication", "invalid", "OAuth2.InvalidBasicAuthentication")]
    public async Task GetAccessTokenAsync_RejectsInvalidConfigurationBeforeSending(string key, string? value, string errorCode)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
        {
            requests++;
            return Task.FromResult(TokenResponse("unexpected"));
        }));
        var configuration = Configuration(new()
        {
            ["grant_type"] = "client_credentials",
            [key] = value
        });

        var result = await Repository(provider).GetAccessTokenAsync(configuration);

        AssertError(result, ErrorType.Validation, errorCode);
        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_UsesJwtExpirationWhenExpiresInIsMissing()
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
        {
            requests++;
            var jwt = new JwtSecurityTokenHandler().WriteToken(
                new JwtSecurityToken(expires: clock.GetUtcNow().AddSeconds(60).UtcDateTime));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = jwt })
            });
        }), clock);
        var repository = Repository(provider);
        var configuration = Configuration();
        var first = (await repository.GetAccessTokenAsync(configuration)).Value;
        clock.Advance(TimeSpan.FromMilliseconds(49999));
        Assert.Equal(first, (await repository.GetAccessTokenAsync(configuration)).Value);
        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.NotEqual(first, (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    public async Task GetAccessTokenAsync_DoesNotCacheTokensWithAtMostTenSecondsRemaining(int seconds)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(TokenResponse($"token-{++requests}", seconds))));
        var repository = Repository(provider);
        var configuration = Configuration();

        Assert.Equal("token-1", (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal("token-2", (await repository.GetAccessTokenAsync(configuration)).Value);
    }

    [Fact]
    public async Task GetAccessTokenAsync_DeductsRequestDurationFromCacheLifetime()
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
        {
            requests++;
            clock.Advance(TimeSpan.FromSeconds(15));
            return Task.FromResult(TokenResponse($"token-{requests}"));
        }), clock);
        var repository = Repository(provider);
        var configuration = Configuration();
        await repository.GetAccessTokenAsync(configuration);
        clock.Advance(TimeSpan.FromSeconds(35));

        Assert.Equal("token-2", (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetAccessTokenAsync_RejectsExpiredOrNonExpiringJwt(bool expired)
    {
        var clock = new TestTimeProvider();
        var jwt = new JwtSecurityTokenHandler().WriteToken(expired
            ? new JwtSecurityToken(expires: clock.GetUtcNow().AddSeconds(-1).UtcDateTime)
            : new JwtSecurityToken());
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = jwt })
            })), clock);

        var result = await Repository(provider).GetAccessTokenAsync(Configuration());

        AssertError(result, ErrorType.Failure, expired ? "OAuth2.ExpiredToken" : "OAuth2.InvalidTokenResponse");
    }

    [Fact]
    public async Task GetAccessTokenAsync_RejectsTokenThatExpiresDuringRequest()
    {
        var clock = new TestTimeProvider();
        using var provider = CreateProvider(new StubHandler((_, _) =>
        {
            clock.Advance(TimeSpan.FromSeconds(60));
            return Task.FromResult(TokenResponse("expired-token"));
        }), clock);

        var result = await Repository(provider).GetAccessTokenAsync(Configuration());

        AssertError(result, ErrorType.Failure, "OAuth2.ExpiredToken");
    }

    [Fact]
    public async Task GetAccessTokenAsync_RejectsNullConfiguration()
    {
        using var provider = CreateProvider(new StubHandler((_, _) =>
            throw new InvalidOperationException("No HTTP request should be sent.")));

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => Repository(provider).GetAccessTokenAsync(null!));
    }

    [Fact]
    public async Task GetAccessTokenAsync_RejectsAlreadyCancelledCallEvenWithCachedToken()
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(TokenResponse($"token-{++requests}"))));
        var repository = Repository(provider);
        var configuration = Configuration();
        await repository.GetAccessTokenAsync(configuration);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.GetAccessTokenAsync(configuration, new CancellationToken(true)));
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_AcceptsExpiresInAsString()
    {
        var clock = new TestTimeProvider();
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = $"token-{++requests}", expires_in = "60" })
            })), clock);
        var repository = Repository(provider);
        var configuration = Configuration();
        await repository.GetAccessTokenAsync(configuration);
        clock.Advance(TimeSpan.FromSeconds(49));
        Assert.Equal("token-1", (await repository.GetAccessTokenAsync(configuration)).Value);
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("token-2", (await repository.GetAccessTokenAsync(configuration)).Value);
    }

    [Fact]
    public void AddAuthTokenRepository_RejectsNullServices()
    {
        Assert.Throws<ArgumentNullException>(
            () => AuthTokenServiceCollectionExtensions.AddAuthTokenRepository(null!));
    }

    [Fact]
    public async Task GetAccessTokenAsync_UsesNamedClientSettingsAndIsolatesTokensForIdenticalOAuthConfiguration()
    {
        var firstRequests = 0;
        var secondRequests = 0;
        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddAuthTokenRepository().ConfigurePrimaryHttpMessageHandler(() =>
            new StubHandler((_, _) => throw new InvalidOperationException("The default client must not be used.")));
        services.AddAuthTokenRepository("PartnerA.OAuth2")
            .ConfigureHttpClient(client => client.DefaultRequestHeaders.Add("X-Partner", "A"))
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler((request, _) =>
            {
                Assert.Equal("A", Assert.Single(request.Headers.GetValues("X-Partner")));
                firstRequests++;
                return Task.FromResult(TokenResponse("partner-a-token"));
            }));
        services.AddAuthTokenRepository("PartnerB.OAuth2")
            .ConfigureHttpClient(client => client.DefaultRequestHeaders.Add("X-Partner", "B"))
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler((request, _) =>
            {
                Assert.Equal("B", Assert.Single(request.Headers.GetValues("X-Partner")));
                secondRequests++;
                return Task.FromResult(TokenResponse("partner-b-token"));
            }));
        using var provider = services.BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var configurationA = Configuration(new() { ["httpClientName"] = "PartnerA.OAuth2" });
        var configurationB = Configuration(new() { ["httpClientName"] = "PartnerB.OAuth2" });

        Assert.Equal("partner-a-token",
            (await Repository(firstScope.ServiceProvider).GetAccessTokenAsync(configurationA)).Value);
        Assert.Equal("partner-b-token",
            (await Repository(secondScope.ServiceProvider).GetAccessTokenAsync(configurationB)).Value);
        Assert.Equal("partner-a-token",
            (await Repository(secondScope.ServiceProvider).GetAccessTokenAsync(configurationA)).Value);
        Assert.Equal("partner-b-token",
            (await Repository(firstScope.ServiceProvider).GetAccessTokenAsync(configurationB)).Value);
        Assert.Equal(1, firstRequests);
        Assert.Equal(1, secondRequests);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t")]
    public async Task GetAccessTokenAsync_RejectsInvalidConfiguredHttpClientName(string name)
    {
        using var provider = CreateProvider(new StubHandler((_, _) =>
            throw new InvalidOperationException("No HTTP request should be sent.")));

        var result = await Repository(provider).GetAccessTokenAsync(Configuration(new() { ["httpClientName"] = name }));

        AssertError(result, ErrorType.Validation, "OAuth2.InvalidHttpClientName");
    }

    [Theory]
    [InlineData(false, "OAuth2.Unavailable")]
    [InlineData(true, "OAuth2.Timeout")]
    public async Task GetAccessTokenAsync_ReturnsTransportErrorWithoutLeakingDetailsAndAllowsRetry(bool timeout, string errorCode)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) =>
        {
            if (++requests == 1)
            {
                if (timeout)
                    throw new TaskCanceledException("sensitive-transport-details");
                throw new HttpRequestException("sensitive-transport-details");
            }
            return Task.FromResult(TokenResponse("recovered-token"));
        }));
        var repository = Repository(provider);
        var configuration = Configuration();

        var result = await repository.GetAccessTokenAsync(configuration);

        AssertError(result, ErrorType.Failure, errorCode);
        Assert.DoesNotContain("sensitive-transport-details", result.FirstError.Description);
        Assert.Equal("recovered-token", (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal("recovered-token", (await repository.GetAccessTokenAsync(configuration)).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData("invalid-json-sensitive-details")]
    [InlineData("{\"access_token\":\"token\",\"expires_in\":\"sensitive-details\"}")]
    public async Task GetAccessTokenAsync_ReturnsInvalidResponseForMalformedJsonAndAllowsRetry(string json)
    {
        var requests = 0;
        using var provider = CreateProvider(new StubHandler((_, _) => Task.FromResult(
            ++requests == 1
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : TokenResponse("recovered-token"))));
        var repository = Repository(provider);

        var result = await repository.GetAccessTokenAsync(Configuration());

        AssertError(result, ErrorType.Failure, "OAuth2.InvalidTokenResponse");
        Assert.DoesNotContain("sensitive-details", result.FirstError.Description);
        Assert.Equal("recovered-token", (await repository.GetAccessTokenAsync(Configuration())).Value);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAccessTokenAsync_ReturnsInvalidResponseForMalformedJwtOrExpiration(bool invalidExpiration)
    {
        var jwt = new JwtSecurityToken();
        jwt.Payload["exp"] = "sensitive-details";
        var token = invalidExpiration
            ? new JwtSecurityTokenHandler().WriteToken(jwt)
            : "eyJhbGciOiJub25lIn0.bm90LWpzb24.";
        using var provider = CreateProvider(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = token })
            })));

        var result = await Repository(provider).GetAccessTokenAsync(Configuration());

        AssertError(result, ErrorType.Failure, "OAuth2.InvalidTokenResponse");
        Assert.DoesNotContain("sensitive-details", result.FirstError.Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void AddAuthTokenRepository_RejectsInvalidHttpClientName(string? name)
    {
        var services = new ServiceCollection();

        var exception = Assert.ThrowsAny<ArgumentException>(() => services.AddAuthTokenRepository(name!));

        Assert.Equal("httpClientName", exception.ParamName);
        Assert.Empty(services);
    }

    private static void AssertError(ErrorOr<string> result, ErrorType type, string code)
    {
        Assert.True(result.IsError);
        var error = Assert.Single(result.Errors);
        Assert.Equal(type, error.Type);
        Assert.Equal(code, error.Code);
    }

    private static IAuthTokenRepository Repository(IServiceProvider provider)
        => provider.GetRequiredService<IAuthTokenRepository>();

    private static ServiceProvider CreateProvider(
        HttpMessageHandler handler,
        TimeProvider? clock = null,
        string? httpClientName = null)
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddSingleton(clock ?? new TestTimeProvider());
        var client = httpClientName is null
            ? services.AddAuthTokenRepository()
            : services.AddAuthTokenRepository(httpClientName);
        client.ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private static IConfigurationSection Configuration(Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["tokenUrl"] = "https://identity.example/token",
            ["clientId"] = "client",
            ["clientSecret"] = "test-secret"
        };
        foreach (var (key, value) in overrides ?? [])
            values[key] = value;
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(pair =>
                new KeyValuePair<string, string?>($"OAuth2:{pair.Key}", pair.Value)))
            .Build().GetSection("OAuth2");
    }

    private static HttpResponseMessage TokenResponse(string token, int expiresIn = 60) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { access_token = token, expires_in = expiresIn })
    };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 9, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
