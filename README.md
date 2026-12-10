# Egma.Template

.NET 10 solution template from Egma.Trading. It includes all technical aspects (layers, CQRS, persistence, messaging, jobs, security, observability, testing) with a deliberately simple example domain: `Item`.

To start a new service: copy this folder, rename `Egma.Template`, then replace `Item` with your domain (see "Adding a Feature").

---

## Architecture

```text
src/
  Egma.Template.Domain          Aggregates, rules, domain events (no technical dependencies, no MediatR)
  Egma.Template.Application     CQRS (MediatR), validation, pipeline, event translation, abstractions
  Egma.Template.Infrastructure  EF Core, MassTransit/outbox, Hangfire jobs, auth, correlation, external services
  Egma.Template.Api             Versioned Minimal APIs, OpenAPI, exceptions → ProblemDetails, logs, OTel, Hangfire
  Egma.Template.Contract        DTOs, integration events, Refit API client
  Egma.Technical                Cross-cutting technical aspects (NuGet)
tests/
  Domain / Application / Infrastructure / Integration (Testcontainers) / Architecture (NetArchTest)
```

Dependency rules and conventions (naming, visibility, domain without MediatR, domain handlers without side effects, bus publishing only via outbox) are **verified by architecture tests**.

### Command flow

```text
POST /v1/api/items
  └─► LoggingBehavior ─► ValidationBehavior (FluentValidation → 400) ─► TransactionBehavior ─► CreateItemCommandHandler
        GitHub GET /repos/dotnet/runtime (public, best effort, 3-second timeout)
        Item.Create(...) raises ItemCreated
        TransactionBehavior : IUnityOfWork.CommitAsync()  (one SQL transaction: data + outbox)
          └─► SaveChanges ─► AuditableDataInterceptor (CreatedAt/By) ─► DomainEventPublisherInterceptor
                └─► PublishIntegrationEventsOnDomainEvents ─► ItemCreatedIntegrationEvent ─► MassTransit outbox
                      ├─► SQL trigger: copy to OutboxMessageArchive (same transaction)
                      └─► after commit: RabbitMQ (exchange egma-template.item-created) ─► ItemCreatedConsumer
        response rebuilt after commit (IPostCommitResponse): audit fields updated
```

## What the template includes

| Subject | Implementation |
| --- | --- |
| CQRS | `ICommand<T>` / `IQuery<T>`, `ErrorOr<T>` responses, `internal sealed` handlers, public validators |
| Pipeline | Logging → Validation → Transaction (auto-commit successful commands, commit errors returned) |
| Domain events | Raised by aggregates, distributed during `SaveChanges` (successive rounds), explicit ordering (`[DomainEventHandlerOrder]`) |
| Integration events | `Contract/IntegrationEvents`, primitive types only, fixed URN and exchange for external consumers |
| Outbox | MassTransit EF outbox in same transaction as data; consumers behind EF inbox (idempotence) + retry |
| Archive | Each outbox message copied to `OutboxMessageArchive` by trigger (migration); app refuses to start without it; health check; replay via `/outbox-archive/{id}/replay` (admin role) |
| Persistence | EF Core SQL Server, 2 contexts (`AppDbContext`, `MassTransitDbContext`) on shared connection, retry, audit, soft delete, optimistic concurrency (`Version`) |
| Jobs | Hangfire (SQL storage, `hangfire` schema), correlation propagated, dashboard protected by Keycloak OIDC, recurring job `purge-deleted-items` |
| Security | Keycloak JWT; default policy `Reader` (role `read`), write `User` (`write`), admin `Admin` (`admin`); CORS limited to configured origins |
| External services | Item catalog follows mandatory `UseFake`; the GitHub Refit demo uses OAuth2 client credentials, correlation, tracing and metrics |
| Startup | `ValidateOnBuild` + `ValidateScopes` in all environments: missing dependency fails startup |
| Errors | `IExceptionHandler` → ProblemDetails; exception details only in Development/Localhost |
| Observability | Serilog (JSON, Elasticsearch, Seq), OpenTelemetry (OTLP, Prometheus, Zipkin), correlation ID HTTP → messages → jobs |
| Multi-tenant | `Tenant`, `ICurrentTenantService`, `ITenantManagementService` (foundation, no business logic) |
| API | Versioned Minimal APIs (`/v1/api`), Swagger OAuth2 (PKCE) in Development/Localhost, compression, health check `/q/health/ready` |

Common presentation services and pipeline are configured via `Egma.Technical.Http` (`AddApiHost`, `AddPresentation`, `UsePresentation`): each API provides its CORS policy, OpenAPI metadata, Swagger name, and welcome page options. The provided assembly allows `AddPresentation` to find XML documentation and `AddEndpoints` to discover `IEndpoint` implementations.

### GitHub observation before item creation

`CreateItemCommandHandler` awaits `IGitHubService.TryGetRepositoryAsync` before
creating the item. The infrastructure implementation uses `IGitHubApi`, a Refit
interface implementing `IExternalService`, registered with
`AddExternalService<IGitHubApi>(...)`.

- The public request is `GET https://api.github.com/repos/dotnet/runtime`.
- `AuthTokenRepository` acquires an OAuth2 `client_credentials` token from the
  configured token URL, caches it until expiration minus 10 seconds, and the
  authorization handler sends it as `Authorization: Bearer <token>`.
- No item name/description or other item data is sent. The client supplies
  GitHub's required User-Agent and JSON Accept headers.
- The request has a 3-second timeout including token acquisition, with no retry;
  creation may wait for this bounded observation.
- `AddExternalService` automatically registers the technical package's shared
  `ExternalServiceErrorHandler`, which owns timeout handling and failure logging.
  `AddGitHubService` selects a three-second timeout. Transport/token errors become explicit HTTP 502
  responses and timeouts become HTTP 504 responses, never synthetic successes.
  `GitHubService` only sends the request and disposes its response.
- HTTP errors (including rate limiting), transport errors and timeouts are
  logged and ignored. The response is disposed and does not change the item,
  its domain events, persistence, outbox or response.
- Caller-requested cancellation is still propagated; database/commit errors are
  not suppressed.
- GitHub is always real, even when `UseFake=true`. That flag only selects the
  item catalog implementation.
- GitHub is not registered as a readiness dependency, so its availability
  does not gate the application.

Configure `ExternalServices:GitHub:BaseUrl` and `ExternalServices:GitHub:OAuth2`
in `appsettings.{Environment}.json`. Localhost uses the local Keycloak realm
configured by `Auth:Authority`, with the confidential service-account client
`egma-external-services-demo` and the named token HTTP client `githubApi`.
The client uses `client_credentials`, with no additional scope required.
Put only the matching secret under
`ExternalServices:GitHub:OAuth2:clientSecret` in
`appsettings.Localhost.secrets.json`. Only the `client_credentials` grant is supported.
If recreating the Keycloak realm, create this client with client authentication
and service accounts enabled; leave browser flows and direct access grants disabled.
Development, Uat and Prod still require their own provider settings and secrets.

This is a demonstration of `AuthTokenRepository`, **not GitHub's OAuth flow**:
GitHub does not support `client_credentials` and will reject a token from an
unrecognized issuer. Set the API `BaseUrl` to an API that trusts that issuer for
a successful authenticated business request. Token acquisition or GitHub
rejection does not block item creation. Empty/missing token credentials produce
a logged failure rather than an anonymous fallback.

The reference `appsettings.json` contains only empty configuration fields. Tests
stub both the token endpoint and GitHub transport; they verify the real
repository/authorization pipeline without contacting either external system.

## Running locally

Prerequisites: .NET SDK 10, Docker, and locally SQL Server, RabbitMQ, and Keycloak (ports in `appsettings.Localhost.json` match EGMA environment: SQL `1435`, RabbitMQ `5673`, Keycloak `8084`).

1. Configure public Localhost values in `src/Egma.Template.Api/appsettings.Localhost.json` and credentials/connection strings in `appsettings.Localhost.secrets.json` (git-ignored).
2. Run the API (profile `Localhost`, http://localhost:5520): migrations apply automatically in `Development` and `Localhost`.
3. Swagger: http://localhost:5520/swagger. In Keycloak, add `http://localhost:5520/*` and `https://localhost:7020/*` to client redirects and origins.

### VS Code

`.vscode` provides launch configurations for `Localhost` (profile `http localhost`, Swagger opens automatically), `Development`, and `Uat`, tasks for `build` / `publish` and `test with full coverage report` (HTML report in `coverage/report`, via `dotnet tool restore`). EF tools point to `src/Egma.Template.Infrastructure`.

### Migrations

```bash
# ASPNETCORE_ENVIRONMENT selects the configuration used by EF tools (Localhost by default)
dotnet ef migrations add <Name> --context AppDbContext \
  --project src/Egma.Template.Infrastructure --startup-project src/Egma.Template.Infrastructure \
  --output-dir Database/Migrations/App
```

In UAT/Prod, migrations (including `MassTransitDbContext`, which create the archive trigger) must be deployed before the application.

### Tests

```bash
dotnet test Egma.Template.slnx   # integration tests start SQL Server via Testcontainers (Docker required)
dotnet test tests/Egma.Technical.Tests --collect:"XPlat Code Coverage"   # technical tests and Cobertura report, no containers
```

## Adding a Feature

1. **Domain**: aggregate (`Entity<TId>`, `IAggregateRoot`), methods returning `ErrorOr`, domain events.
2. **Application**: commands/queries in `Features/<Name>`, validators, repository as abstraction; handlers don't commit (pipeline does).
3. **Outgoing events**: contract in `Contract/IntegrationEvents`, translation in `PublishIntegrationEventsOnDomainEvents`, type added to replay registry (`OutboxReplayMessageRegistry`).
4. **Infrastructure**: EF configuration, repository, migration.
5. **Api**: `IV1Endpoint` class in `Features/<Name>` with appropriate policy.
6. **Tests**: domain, handlers, and integration test if persistence is involved.

## Configuration

Configuration is split into three layers:

1. `appsettings.json` is a **structural reference only**. Strings are empty,
   booleans are `false`, and numbers are `0`; these placeholders are not runtime
   defaults. Array entries retain their structure with empty values.
2. `appsettings.{Environment}.json` contains the environment's public values,
   including URLs, application metadata, feature flags, logging and telemetry.
   Local development uses the `Localhost` environment.
3. `appsettings.{Environment}.secrets.json` contains credentials, tokens and
   **all connection strings**, even when a connection string has no password.
   Keep the same section/key paths as the reference. These files are ignored by
   Git for every environment, including `Localhost`, `Development`, `Uat` and
   `Prod`; provision them separately on the target environment.

Existing secret values take precedence over public environment settings. The
application loads reference settings, environment settings, environment secrets,
then environment variables (which take final precedence). The existing
`.secrets.json` naming convention is retained.

| Key | Role |
| --- | --- |
| `UseFake` | **Mandatory.** Selects fake/real item catalog only; GitHub always uses its real public API client |
| `ExternalServices:GitHub:BaseUrl` | Public GitHub API URL (`https://api.github.com`), observed before item creation with a 3-second timeout |
| `ExternalServices:GitHub:OAuth2` | Demonstration token endpoint/client/scope for `AuthTokenRepository`, using `client_credentials`; `clientSecret` belongs in the environment secrets file |
| `ConnectionStrings:Default` | SQL Server (data, outbox, Hangfire) |
| `Options:AppSchema` / `Options:MassTransitSchema` | SQL schemas (must match migrations) |
| `Messaging:RabbitMq` | Host, port, vhost, credentials |
| `Messaging:ForceGcAfterConsume` | Diagnostic only, `false` by default: forces full blocking GC after each consume, even on failure. Does not affect SQL outbox polling and doesn't guarantee resident memory reduction. Can suspend the entire process and degrade throughput; leave disabled in production. |
| `Auth` | Keycloak: authority, audience, client, roles per policy |
| `Cors:AllowedOrigins` | Allowed origins (none by default) |
| `OpenApi` | Version, title, description, license, and document name in Swagger UI |
| `WelcomePage` | Title, service name, and welcome page links |
| `OpenTelemetry`, `Zipkin`, `Elasticsearch`, `Serilog` | Observability |

The two EF contexts share one SQL connection per scope. The container disposes it at scope end; with SQL pooling enabled, the physical connection may be reused. Managed memory is recovered by GC and not necessarily returned immediately to the OS.

The Elasticsearch channel of the Serilog sink remains active during application lifetime. On shutdown, Serilog closes the sink and attempts to flush its buffers; their memory becomes recoverable by GC when no longer referenced. This doesn't guarantee log delivery on failure or immediate resident memory reduction.

**Memory release**: .NET offers no guarantee of immediate release to the OS. `Log.CloseAndFlushAsync()` releases unmanaged resources (connections, channels); remaining managed memory is returned to GC, which decides when to release it. Forcing `GC.Collect()` on shutdown is counterproductive and masks real issues. Instead, verify no leaks with a profiler (no leaks detected in this project over 5 hours).

`OpenApi:Version` changes the displayed version in the document; its path remains `/swagger/v1/swagger.json`.

## Intentionally deferred improvement areas

- Retry/circuit-breaker policies for external clients (`Microsoft.Extensions.Http.Resilience`).
- CI pipeline (build, tests, vulnerable package analysis).
- MassTransit Saga: not included; see `QuoteToBookStateMachine` in Egma.Trading for the pattern.
