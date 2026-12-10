# External services: Refit clients and OAuth2 access tokens

## Refit external services

Define a Refit interface implementing the `IExternalService` marker. The project
declaring the interface must reference `Refit` for its source generator.

```csharp
using Egma.Technical.Abstractions.ExternalServices;
using Refit;

public interface IPartnerApi : IExternalService
{
    [Get("/status")]
    Task<string> GetStatusAsync(CancellationToken cancellationToken = default);
}
```

Register the API with its own configuration section:

```csharp
using Egma.Technical.ExternalServices;

builder.Services.AddExternalService<IPartnerApi>(
    builder.Configuration.GetSection("ExternalServices:Partner"))
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30));
```

Inject `IPartnerApi` directly. `AddExternalService<TApi>` returns an
`IHttpClientBuilder`, so callers can configure the HTTP client, primary handler
or additional delegating handlers. Pass a `RefitSettings` argument when custom
serialization or other Refit settings are needed.

By default, configuration requires an absolute HTTP/HTTPS `BaseUrl` and an
`OAuth2` section using the token configuration below. OAuth2 repository/client
registration is automatic; memory caching still comes from `AddPresentation`,
or an explicit `AddMemoryCache()` in standalone applications.

For a public API, explicitly disable OAuth2:

```csharp
builder.Services.AddExternalService<IPublicApi>(
    builder.Configuration.GetSection("ExternalServices:Public"),
    useOAuth2: false);
```

This mode only requires `BaseUrl`. It retains correlation, tracing, metrics and
logs, but does not register the OAuth2 repository/client or authorization handler.
It does not remove authorization headers explicitly declared by the Refit API.
The default remains protected: omitting `OAuth2` without this opt-out is an error.

The handlers run in this order:

1. **Observability:** an `external_service.request` logical span, duration and
   request-count metrics, and a structured completion log.
2. **Correlation:** preserve an explicit `x-correlation-id`, otherwise use
   `CorrelationContext.Current`, the current W3C trace ID, or a generated ID.
   The ID is ambient during the call and restored afterward. This also works in
   Hangfire jobs and MassTransit consumers without an HTTP request.
3. **Authorization:** acquire the service's OAuth2 token through
   `IAuthTokenRepository` and set `Authorization: Bearer <token>`, replacing any
   pre-existing authorization header.

The business API and OAuth2 HTTP clients are independent. Configure a named token
client using `AddAuthTokenRepository(name)` when it needs its own timeout or
transport settings; the authorization handler is not installed on token clients,
avoiding recursive token acquisition.

Token errors prevent the business HTTP request. The authorization handler throws
the existing `ExternalServiceException` with HTTP 502 and the OAuth2 error code,
without exposing token response details. Refit 10 wraps exceptions from the send
pipeline, including token failures and cancellation, in `ApiRequestException`;
inspect `InnerException` for the original exception. The existing
`ExternalServiceExceptionHandler` recognizes wrapped token failures and maps them
to HTTP 502 problem details. Cancellation is forwarded to token acquisition and
HTTP sending, rather than converted to an authentication error.

Business API responses and transport exceptions retain normal Refit behavior;
this abstraction does not convert them to `ErrorOr<T>`.

### Tracing and observability

The source and meter are named `Egma.Technical.ExternalServices` and are registered
in the existing `AddTelemetry` pipeline. Exporting follows the application's
existing `ExportTraces` and `ExportMetrics` settings.

- The logical span includes token acquisition and the HTTP send. Native
  HttpClient instrumentation produces the transport span and propagates W3C
  `traceparent`/`tracestate` to the remote service.
- `egma.external_services.requests` counts requests.
- `egma.external_services.duration` records duration in milliseconds through
  receipt of the HTTP response, before Refit deserialization.
- Metrics use service configuration path, HTTP method, outcome
  (`success`, `failure`, `canceled`) and HTTP status when available.
- Non-success HTTP responses, token failures and transport failures are marked
  as failed; caller cancellation is recorded as canceled.
- Custom spans and completion logs do not capture URL paths/query strings,
  authorization values, credentials, request/response bodies or raw exception
  messages. Correlation IDs are span tags and structured log fields, not metric
  labels. Outgoing IDs do not overwrite the parent span's correlation tag.

## Registration and usage

```csharp
using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.ExternalServices;

builder.Services.AddAuthTokenRepository();

// Inject IAuthTokenRepository into the external service.
var tokenResult = await authTokenRepository.GetAccessTokenAsync(
    configuration.GetSection("ExternalServices:Partner:OAuth2"),
    cancellationToken);
```

The method returns `ErrorOr<string>`. Check `tokenResult.IsError` and propagate or
handle `tokenResult.Errors`; use `tokenResult.Value` only on success.

`AddPresentation` registers memory caching globally. When using the repository
without `AddPresentation` (for example, in a worker), call `services.AddMemoryCache()`
once in the application's service configuration.

`AddAuthTokenRepository` registers a singleton repository and a factory-managed
HTTP client. It returns an `IHttpClientBuilder` for client configuration:

```csharp
builder.Services.AddAuthTokenRepository()
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15));
```

### Different OAuth2 HTTP clients per service

Register a named client for each service that needs its own timeout, handlers,
proxy or client certificate. All registrations share the singleton repository.

```csharp
var partnerA = builder.Configuration.GetSection("ExternalServices:PartnerA:OAuth2");
var partnerB = builder.Configuration.GetSection("ExternalServices:PartnerB:OAuth2");

builder.Services.AddAuthTokenRepository(partnerA["httpClientName"]!)
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddAuthTokenRepository(partnerB["httpClientName"]!)
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30));

var tokenAResult = await authTokenRepository.GetAccessTokenAsync(
    partnerA, cancellationToken);

var tokenBResult = await authTokenRepository.GetAccessTokenAsync(
    partnerB, cancellationToken);
```

Set each service's `httpClientName` alongside its OAuth2 credentials, for example
`PartnerA.OAuth2` and `PartnerB.OAuth2`. Acquisition reads the name directly from
the configuration section; it is not passed separately. These clients contact
token endpoints; the services' business API clients remain independent.

## Configuration

```json
{
  "ExternalServices": {
    "Partner": {
      "BaseUrl": "https://partner.example",
      "OAuth2": {
        "httpClientName": "Egma.Technical.OAuth2",
        "tokenUrl": "https://identity.example/token",
        "grant_type": "client_credentials",
        "clientId": "partner-client",
        "clientSecret": "",
        "scope": "partner.read"
      }
    }
  }
}
```

Supply `clientSecret` through a secret store or environment variable, not source
control. Use HTTPS for token endpoints outside local development.

- `tokenUrl`, `clientId` and `clientSecret` are required.
- `httpClientName` selects the named HTTP client. If absent or null, it defaults to
  `Egma.Technical.OAuth2`. Empty or whitespace-only names are rejected.
- `grant_type` defaults to `client_credentials`. An explicit `client_credentials`
  value is also supported.
- The legacy `password` grant requires `username` and `password`. Prefer
  `client_credentials` for service-to-service authentication.
- `scope` is optional.

## Cache and renewal

- Tokens are cached in process until their expiration **minus 10 seconds**.
- Expiration comes from `expires_in` (seconds, numeric or string). If absent, the
  repository reads the JWT `exp` claim. Opaque tokens require `expires_in`.
  Reading JWT expiration does not validate its signature.
- HTTP request duration is deducted from the `expires_in` cache lifetime.
- Tokens with at most 10 seconds remaining are returned but not cached.
- Cache entries are isolated by HTTP client name, token endpoint, grant, client
  credentials, scope and, for the password grant, user credentials. Authentication
  configuration is hashed in cache keys.
- A `SemaphoreSlim` serializes acquisition and renewal. The cache is checked again
  after acquiring the lock, so waiting callers reuse the newly acquired token.
- Renewal happens on demand, using the configured grant, not through a background
  task or a `refresh_token` grant.
- Cancellation is supported while waiting for the lock and during HTTP requests.
- Invalid configuration returns `Error.Validation`; HTTP failures, timeouts and
  unusable token responses return `Error.Failure`. Failed requests are not cached
  and stale tokens are not returned. Error descriptions never include response
  bodies, tokens, credentials or raw transport exception messages.
- Caller-requested cancellation still throws `OperationCanceledException`.
  A null configuration argument or invalid registration arguments remain
  programming errors and throw argument exceptions.

The cache and lock are local to the application service provider, not distributed
across application instances.

## Error codes

| Code | Type | Meaning |
|---|---|---|
| `OAuth2.InvalidHttpClientName`, `OAuth2.InvalidTokenUrl`, `OAuth2.InvalidGrantType` | Validation | Invalid client selection, URL or grant |
| `OAuth2.InvalidClientId`, `OAuth2.InvalidClientSecret` | Validation | Missing client credentials |
| `OAuth2.InvalidUsername`, `OAuth2.InvalidPassword` | Validation | Missing password-grant credentials |
| `OAuth2.TokenRequestFailed` | Failure | The token endpoint returned a non-success HTTP status |
| `OAuth2.Unavailable` | Failure | The token endpoint could not be reached |
| `OAuth2.Timeout` | Failure | The HTTP request timed out without caller cancellation |
| `OAuth2.InvalidTokenResponse` | Failure | Missing token, malformed JSON/JWT or invalid expiration |
| `OAuth2.ExpiredToken` | Failure | The returned token has already expired |

## Tests and coverage

The focused tests cover Refit injection, handler ordering, OAuth2/client isolation,
concurrent correlation scopes, safe traces/metrics/logs and W3C propagation over
loopback HTTP (the listener is disposed after the test). Token tests cover the
exact 10-second renewal boundary, concurrent requests, cancellation and recovery.

```bash
dotnet test tests/Egma.Technical.Tests/Egma.Technical.Tests.csproj \
    --filter FullyQualifiedName~Egma.Technical.Tests.ExternalServices \
    --collect:"Code Coverage" \
    -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=cobertura
```
